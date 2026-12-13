using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

// summary
// Editor tool: Tools > Optimization > Light Modes (Baked / Mixed)
// Picks the Light Mode of every light in the open scene(s), so the level can use baked lighting
// without breaking the flicker / power cut / blackout effects:
//   Realtime - the light MOVES (on the car, the player, an animatronic, a cutscene...). Baked data would be wrong.
//   Mixed    - the light stays in place but a script changes it at runtime (flicker, power, blackout, neon...).
//              Direct light stays realtime so it can flicker / switch off.
//              Indirect Multiplier = 0: the bounced light is baked and can NOT change, so it is removed,
//              otherwise the room would keep glowing during a blackout.
//   Mixed    - a Directional light nobody controls (the sun / moon): keeps realtime shadows on moving objects.
//   Baked    - every other light: costs nothing at runtime.
// How it knows a light is controlled:
//   - any of our scripts points to the Light in the Inspector (LightFixture, PowerLights, NeonSign, ...)
//   - PowerLights / JumpscareLights with an EMPTY Lights list control every Point / Spot light in the scene
//     (PowerLights with Include Directional also the Directional lights)
//   - an animatronic in the scene can call RoomBlackout, which switches every Point / Spot light off
// Area lights (Rectangle / Disc) are bake-only in URP, they are left alone.
// The scene also needs a Lighting Settings asset with Lighting Mode = Shadowmask (Subtractive bakes the direct
// light of Mixed lights into the lightmap, so the flicker would not show on walls). The window can create one.
// Everything goes through Undo. Save the scene, then Generate Lighting.
public class LightModeTool : EditorWindow
{
    private const int ShadowmaskChannels = 4;   // Shadowmask: at most 4 Mixed lights can overlap one spot

    private class Row
    {
        public Light light;
        public LightmapBakeType mode;
        public float bounce;
        public string reason;
        public bool changes;
    }

    [SerializeField] private bool zeroIndirect = true;
    [SerializeField] private bool showUnchanged = false;

    private readonly List<Row> rows = new List<Row>();
    private readonly List<string> overlapWarnings = new List<string>();
    private bool hasPreview;
    private Vector2 scroll;

    [MenuItem("Tools/Optimization/Light Modes (Baked or Mixed)")]
    private static void Open()
    {
        LightModeTool w = GetWindow<LightModeTool>("Light Modes");
        w.minSize = new Vector2(460f, 480f);
        w.Preview();
    }

    private void OnEnable() => EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
    private void OnDisable() => EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
    private void OnSceneChanged(Scene a, Scene b) { hasPreview = false; Repaint(); }

    private void Update()
    {
        if (Lightmapping.isRunning) Repaint();
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("Open scenes: " + string.Join(", ", LoadedScenes().Select(s => s.name)), EditorStyles.miniLabel);
        EditorGUILayout.Space();

        DrawLightingSettings();

        // ---------- step 2 ----------
        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("2. Light modes", EditorStyles.boldLabel);
        zeroIndirect = EditorGUILayout.Toggle(new GUIContent("Indirect 0 On Controlled Lights",
            "Mixed lights that flicker / switch off get Indirect Multiplier 0, so no baked glow is left when they go dark."), zeroIndirect);
        bool show = EditorGUILayout.Toggle("Show Unchanged Lights", showUnchanged);
        if (show != showUnchanged) showUnchanged = show;

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Preview")) Preview();
            using (new EditorGUI.DisabledScope(!hasPreview || !rows.Any(r => r.changes)))
            {
                if (GUILayout.Button("Apply")) Apply();
            }
        }

        if (hasPreview) DrawRows();

        // ---------- step 3 ----------
        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("3. Bake", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (Lightmapping.isRunning)
            {
                if (GUILayout.Button("Cancel Bake")) Lightmapping.Cancel();
            }
            else if (GUILayout.Button("Generate Lighting"))
            {
                EditorSceneManager.SaveOpenScenes();
                Lightmapping.BakeAsync();
            }
            if (GUILayout.Button("Open Lighting Window")) EditorApplication.ExecuteMenuItem("Window/Rendering/Lighting");
        }
        if (Lightmapping.isRunning) EditorGUILayout.HelpBox("Baking lighting...", MessageType.Info);

        EditorGUILayout.Space(8f);
        EditorGUILayout.HelpBox(
            "Order: run Static Environment & Occlusion first (only Static objects get lightmaps), then Apply here, save, Generate Lighting. " +
            "Models need 'Generate Lightmap UVs' in their import settings for clean lightmaps.",
            MessageType.None);

        EditorGUILayout.EndScrollView();
    }

    // ---------------- step 1: Lighting Settings ----------------

    private void DrawLightingSettings()
    {
        EditorGUILayout.LabelField("1. Lighting Settings (active scene)", EditorStyles.boldLabel);

        if (!Lightmapping.TryGetLightingSettings(out LightingSettings settings) || settings == null)
        {
            EditorGUILayout.HelpBox("This scene has no Lighting Settings asset, so baking options are greyed out.", MessageType.Warning);
            if (GUILayout.Button("Create Lighting Settings (Shadowmask)")) CreateLightingSettings();
            return;
        }

        EditorGUILayout.LabelField("Asset", settings.name);
        EditorGUILayout.LabelField("Baked GI", settings.bakedGI ? "On" : "Off");
        EditorGUILayout.LabelField("Lighting Mode", settings.mixedBakeMode.ToString());

        if (!settings.bakedGI || settings.mixedBakeMode == MixedLightingMode.Subtractive)
        {
            EditorGUILayout.HelpBox(
                settings.bakedGI
                    ? "Subtractive bakes the direct light of Mixed lights: flicker / blackout would not show on walls."
                    : "Baked Global Illumination is off: Mixed / Baked lights will not bake.",
                MessageType.Warning);
            if (GUILayout.Button("Fix: Baked GI On + Shadowmask"))
            {
                Undo.RecordObject(settings, "Lighting Settings");
                settings.bakedGI = true;
                settings.mixedBakeMode = MixedLightingMode.Shadowmask;
                EditorUtility.SetDirty(settings);
            }
        }
    }

    private static void CreateLightingSettings()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("Lighting Settings", "Save the scene first.", "OK");
            return;
        }

        LightingSettings s = new LightingSettings
        {
            bakedGI = true,
            realtimeGI = false,
            mixedBakeMode = MixedLightingMode.Shadowmask,
            lightmapper = LightingSettings.Lightmapper.ProgressiveGPU,
            lightmapResolution = 15f,   // texels per unit: enough for a first bake, raise it for the final one
        };

        string path = AssetDatabase.GenerateUniqueAssetPath(
            Path.Combine(Path.GetDirectoryName(scene.path), scene.name + "_Lighting.lighting").Replace('\\', '/'));
        AssetDatabase.CreateAsset(s, path);
        Lightmapping.lightingSettings = s;
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[LightModes] Created " + path + " (Shadowmask) for scene " + scene.name + ". Save the scene.", s);
    }

    // ---------------- step 2: preview ----------------

    private void DrawRows()
    {
        int change = rows.Count(r => r.changes);
        EditorGUILayout.HelpBox(
            rows.Count + " light(s): " +
            rows.Count(r => r.mode == LightmapBakeType.Baked) + " Baked, " +
            rows.Count(r => r.mode == LightmapBakeType.Mixed) + " Mixed, " +
            rows.Count(r => r.mode == LightmapBakeType.Realtime) + " Realtime.  " + change + " will change.",
            MessageType.Info);

        foreach (string w in overlapWarnings) EditorGUILayout.HelpBox(w, MessageType.Warning);

        foreach (Row r in rows)
        {
            if (r.light == null || (!r.changes && !showUnchanged)) continue;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(r.light.name, EditorStyles.linkLabel, GUILayout.Width(130f)))
                {
                    Selection.activeGameObject = r.light.gameObject;
                    EditorGUIUtility.PingObject(r.light.gameObject);
                }
                string from = r.light.lightmapBakeType.ToString();
                string to = r.mode + (r.mode == LightmapBakeType.Mixed && r.bounce == 0f ? " (indirect 0)" : "");
                GUILayout.Label(r.changes ? from + " -> " + to : to, EditorStyles.miniBoldLabel, GUILayout.Width(150f));
                GUILayout.Label(r.reason, EditorStyles.miniLabel);
            }
        }
    }

    private void Preview()
    {
        rows.Clear();
        overlapWarnings.Clear();

        Dictionary<Light, string> controlled = new Dictionary<Light, string>();
        string allPointSpot = null;     // reason when every Point / Spot light is controlled
        string allDirectional = null;   // reason when every Directional light is controlled

        foreach (Scene scene in LoadedScenes())
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null || !mb.GetType().Assembly.GetName().Name.StartsWith("Assembly-CSharp")) continue;

            if (mb is AnimatronicBase && allPointSpot == null)
                allPointSpot = "RoomBlackout (" + mb.GetType().Name + " in scene)";

            SerializedObject so = new SerializedObject(mb);
            if (mb is PowerLights || mb is JumpscareLights)
            {
                SerializedProperty list = so.FindProperty("lights");
                bool empty = list == null || !list.isArray || Enumerable.Range(0, list.arraySize)
                    .All(i => list.GetArrayElementAtIndex(i).objectReferenceValue == null);
                if (empty)
                {
                    allPointSpot = mb.GetType().Name + " (empty list = all lights)";
                    SerializedProperty dir = so.FindProperty("includeDirectional");
                    if (dir != null && dir.boolValue) allDirectional = allPointSpot;
                }
            }

            SerializedProperty p = so.GetIterator();
            while (p.Next(true))
            {
                if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue is Light l
                    && !controlled.ContainsKey(l))
                    controlled.Add(l, mb.GetType().Name + "." + p.propertyPath.Split('.')[0]);   // "lights.Array.data[0]" -> "lights"
            }
        }

        foreach (Scene scene in LoadedScenes())
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (Light light in root.GetComponentsInChildren<Light>(true))
        {
            Row row = Decide(light, controlled, allPointSpot, allDirectional);
            if (row == null) continue;
            row.changes = light.lightmapBakeType != row.mode || !Mathf.Approximately(light.bounceIntensity, row.bounce);
            rows.Add(row);
        }

        rows.Sort((a, b) => b.changes.CompareTo(a.changes));
        CheckShadowmaskOverlap();
        hasPreview = true;
        Repaint();
    }

    private Row Decide(Light light, Dictionary<Light, string> controlled, string allPointSpot, string allDirectional)
    {
        if (light.type != LightType.Point && light.type != LightType.Spot && light.type != LightType.Directional)
            return null;   // area lights: bake-only, leave them

        string moving = MovingReason(light.transform);
        if (moving != null)
            return new Row { light = light, mode = LightmapBakeType.Realtime, bounce = light.bounceIntensity, reason = "moves: " + moving };

        float off = zeroIndirect ? 0f : light.bounceIntensity;

        if (controlled.TryGetValue(light, out string by))
            return new Row { light = light, mode = LightmapBakeType.Mixed, bounce = off, reason = "controlled by " + by };

        if (light.type == LightType.Directional)
        {
            return allDirectional != null
                ? new Row { light = light, mode = LightmapBakeType.Mixed, bounce = off, reason = "controlled by " + allDirectional }
                : new Row { light = light, mode = LightmapBakeType.Mixed, bounce = light.bounceIntensity,
                            reason = "sun / moon: realtime shadows on moving objects" };
        }

        if (allPointSpot != null)
            return new Row { light = light, mode = LightmapBakeType.Mixed, bounce = off, reason = "controlled by " + allPointSpot };

        return new Row { light = light, mode = LightmapBakeType.Baked, bounce = light.bounceIntensity,
                         reason = "never changes" };
    }

    // A light that moves with something must stay Realtime.
    private static string MovingReason(Transform t)
    {
        for (Transform n = t; n != null; n = n.parent)
        {
            GameObject g = n.gameObject;
            if (g.CompareTag("Player")) return "tag Player";
            if (g.CompareTag("MainCamera")) return "tag MainCamera";
            if (g.GetComponent<Animator>() != null) return "Animator on " + g.name;
            if (g.GetComponent<Animation>() != null) return "Animation on " + g.name;
            if (g.GetComponent<Rigidbody>() != null) return "Rigidbody on " + g.name;
            if (g.GetComponent<NavMeshAgent>() != null) return "NavMeshAgent on " + g.name;
            if (g.GetComponent<CharacterController>() != null) return "CharacterController on " + g.name;
            if (g.GetComponent<PlayableDirector>() != null) return "Timeline on " + g.name;
            if (g.GetComponent<AnimatronicBase>() != null) return "animatronic " + g.name;
            if (g.GetComponent<JumpscareCameraRig>() != null) return "jumpscare rig " + g.name;
        }
        return null;
    }

    // Shadowmask can hold 4 Mixed lights per spot; a 5th overlapping one silently falls back to baked shadows.
    private void CheckShadowmaskOverlap()
    {
        List<Light> mixed = rows.Where(r => r.mode == LightmapBakeType.Mixed && r.light.type != LightType.Directional)
                                .Select(r => r.light).ToList();
        int dirMixed = rows.Count(r => r.mode == LightmapBakeType.Mixed && r.light.type == LightType.Directional);

        foreach (Light a in mixed)
        {
            int overlap = dirMixed + mixed.Count(b => Vector3.Distance(a.transform.position, b.transform.position) < a.range + b.range);
            if (overlap > ShadowmaskChannels)
                overlapWarnings.Add(a.name + ": about " + overlap + " Mixed lights overlap here (Shadowmask max " + ShadowmaskChannels +
                                    "). Turn shadows off on some of them, or lower their Range.");
        }
        if (overlapWarnings.Count > 6)
        {
            int more = overlapWarnings.Count - 6;
            overlapWarnings.RemoveRange(6, more);
            overlapWarnings.Add("... and " + more + " more lights with the same problem.");
        }
    }

    // ---------------- apply ----------------

    private void Apply()
    {
        Undo.SetCurrentGroupName("Set Light Modes");
        int group = Undo.GetCurrentGroup();
        HashSet<Scene> dirty = new HashSet<Scene>();
        int n = 0;

        foreach (Row r in rows)
        {
            if (!r.changes || r.light == null) continue;
            Undo.RecordObject(r.light, "Set Light Mode");
            r.light.lightmapBakeType = r.mode;
            r.light.bounceIntensity = r.bounce;
            dirty.Add(r.light.gameObject.scene);
            n++;
        }

        Undo.CollapseUndoOperations(group);
        foreach (Scene s in dirty) EditorSceneManager.MarkSceneDirty(s);
        Debug.Log("[LightModes] Changed " + n + " light(s). Save the scene, then Generate Lighting.");
        Preview();
    }

    private static IEnumerable<Scene> LoadedScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.isLoaded) yield return s;
        }
    }
}
