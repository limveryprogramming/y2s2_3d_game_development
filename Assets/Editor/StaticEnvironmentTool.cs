using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// summary
// Editor tool: Tools > Optimization > Static Environment & Occlusion
// Marks the parts of the level that never move (walls, floors, counters, props) as Static, so Unity can:
//   - Occlusion Culling : skip drawing objects hidden behind walls (OccluderStatic / OccludeeStatic)
//   - Static Batching   : merge static meshes into fewer draw calls (BatchingStatic)
//   - Baked lighting    : bake lightmaps / GI from these objects (ContributeGI)
//   - Reflection probes : include them in baked reflections (ReflectionProbeStatic)
// How it decides "never moves": a MeshRenderer is skipped when it, or any parent, has something that moves it:
//   Rigidbody, Animator, Animation, NavMeshAgent, CharacterController, PlayableDirector, ParticleSystem, Cloth, Camera,
//   one of our own scripts (Assembly-CSharp: doors, animatronics, food, player...), tag Player / MainCamera,
//   or layer Interactables / UI.
// The window lists every "blocker" so you can check it: Allow = treat it as static anyway, Dynamic = never static.
// Occluder (hides other objects) is only given to big opaque objects (walls, floors, big counters).
// Objects without lightmap UVs (UV2) or very small objects get Receive GI = Light Probes instead of lightmaps.
// Animatronics (AnimatronicBase, JumpscareCameraRig, NavMeshAgent) are never static: their whole prefab instance and
// every object their scripts point to in the Inspector are skipped too, even if the model is not a child of the script.
// Food is never static either: any instance of a FoodData prefab (raw / cut / fried ... and their variants)
// or of a prefab in the food folders is skipped, because it is picked up, cooked and destroyed at runtime.
// Moving objects that were wrongly marked static get their static flags removed (they would not move otherwise).
// Works on all scenes that are open. Everything goes through Undo. Save the scene afterwards.
// Then: Bake Occlusion here, and bake lighting in Window > Rendering > Lighting.
public class StaticEnvironmentTool : EditorWindow
{
    private const StaticEditorFlags StaticFlags =
        StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic |
        StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.ContributeGI;

    private const StaticEditorFlags AllUsedFlags = StaticFlags | StaticEditorFlags.OccluderStatic;

    private static readonly System.Type[] MovingComponents =
    {
        typeof(Rigidbody), typeof(Animator), typeof(Animation), typeof(NavMeshAgent), typeof(CharacterController),
        typeof(PlayableDirector), typeof(ParticleSystem), typeof(Cloth), typeof(Camera),
    };

    private static readonly string[] DynamicLayers = { "Interactables", "UI" };
    private static readonly string[] DynamicTags = { "Player", "MainCamera" };

    // ---- settings ----
    [SerializeField] private float occluderMinSize = 1.5f;     // metres: bigger than this (largest side) = can hide other objects
    [SerializeField] private float lightmapMinSize = 0.5f;     // metres: smaller than this = light probes instead of lightmap
    [SerializeField] private bool includeInactive = false;
    [SerializeField] private float smallestOccluder = 1.5f;
    [SerializeField] private float smallestHole = 0.25f;
    [SerializeField] private float backfaceThreshold = 100f;
    [SerializeField] private List<GameObject> allowAnyway = new List<GameObject>();
    [SerializeField] private List<GameObject> alwaysDynamic = new List<GameObject>();

    // ---- preview result ----
    private class Blocker
    {
        public GameObject go;
        public string reason;
        public int renderers;
    }

    private readonly List<MeshRenderer> toStatic = new List<MeshRenderer>();
    private readonly List<MeshRenderer> toClear = new List<MeshRenderer>();   // moving but currently static
    private readonly List<Blocker> blockers = new List<Blocker>();
    private int occluderCount, probeCount, alreadyOk, cameraNoOcclusion;
    private bool hasPreview;
    private Vector2 scroll;

    [MenuItem("Tools/Optimization/Static Environment & Occlusion")]
    private static void Open()
    {
        StaticEnvironmentTool w = GetWindow<StaticEnvironmentTool>("Static & Occlusion");
        w.minSize = new Vector2(420f, 500f);
        w.Preview();
    }

    private void OnEnable() => EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
    private void OnDisable() => EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
    private void OnSceneChanged(Scene a, Scene b) { hasPreview = false; Repaint(); }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.LabelField("Open scenes: " + string.Join(", ", LoadedScenes().Select(s => s.name)), EditorStyles.miniLabel);
        EditorGUILayout.Space();

        // ---------- step 1 ----------
        EditorGUILayout.LabelField("1. Mark static environment", EditorStyles.boldLabel);
        occluderMinSize = EditorGUILayout.FloatField(new GUIContent("Occluder Min Size (m)", "Largest side above this = the object can hide others (walls, floors)."), occluderMinSize);
        lightmapMinSize = EditorGUILayout.FloatField(new GUIContent("Lightmap Min Size (m)", "Smaller objects use Light Probes instead of lightmap space."), lightmapMinSize);
        includeInactive = EditorGUILayout.Toggle(new GUIContent("Include Inactive", "Also mark objects that are switched off right now."), includeInactive);

        SerializedObject so = new SerializedObject(this);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(allowAnyway)), new GUIContent("Allow Anyway (static)"), true);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(alwaysDynamic)), new GUIContent("Always Dynamic"), true);
        if (so.ApplyModifiedProperties()) hasPreview = false;

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Preview")) Preview();
            using (new EditorGUI.DisabledScope(!hasPreview || (toStatic.Count == 0 && toClear.Count == 0)))
            {
                if (GUILayout.Button("Apply")) Apply();
            }
        }

        if (hasPreview) DrawPreview();

        // ---------- step 2 ----------
        EditorGUILayout.Space(12f);
        EditorGUILayout.LabelField("2. Occlusion Culling", EditorStyles.boldLabel);
        smallestOccluder = EditorGUILayout.FloatField(new GUIContent("Smallest Occluder", "Smaller = more accurate culling, bigger data. Indoor rooms: 1-2."), smallestOccluder);
        smallestHole = EditorGUILayout.FloatField(new GUIContent("Smallest Hole", "Gaps smaller than this are treated as solid (e.g. door cracks)."), smallestHole);
        backfaceThreshold = EditorGUILayout.Slider("Backface Threshold", backfaceThreshold, 5f, 100f);

        if (cameraNoOcclusion > 0)
        {
            EditorGUILayout.HelpBox(cameraNoOcclusion + " camera(s) in the open scenes have Occlusion Culling turned off.", MessageType.Warning);
            if (GUILayout.Button("Turn On Occlusion Culling On Cameras")) EnableCameraOcclusion();
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (StaticOcclusionCulling.isRunning)
            {
                if (GUILayout.Button("Cancel Bake")) StaticOcclusionCulling.Cancel();
            }
            else if (GUILayout.Button("Bake Occlusion"))
            {
                BakeOcclusion();
            }
            if (GUILayout.Button("Clear Occlusion")) StaticOcclusionCulling.Clear();
            if (GUILayout.Button("Open Occlusion Window")) EditorApplication.ExecuteMenuItem("Window/Rendering/Occlusion Culling");
        }
        if (StaticOcclusionCulling.isRunning) EditorGUILayout.HelpBox("Baking occlusion...", MessageType.Info);

        EditorGUILayout.Space(12f);
        EditorGUILayout.HelpBox(
            "After Apply: save the scene, Bake Occlusion, then bake lighting in Window > Rendering > Lighting " +
            "(lights must be Baked or Mixed to end up in lightmaps). Check the result with the Occlusion window's Visualize tab.",
            MessageType.None);

        EditorGUILayout.EndScrollView();
    }

    private void Update()
    {
        if (StaticOcclusionCulling.isRunning) Repaint();
    }

    private void DrawPreview()
    {
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "Will mark static: " + toStatic.Count + " renderers  (" + occluderCount + " occluders, " + probeCount + " on light probes)\n" +
            "Already correct: " + alreadyOk + "\n" +
            "Moving but marked static (flags will be removed): " + toClear.Count + "\n" +
            "Skipped because of " + blockers.Count + " moving / scripted objects (below)",
            MessageType.Info);

        if (blockers.Count == 0) return;

        EditorGUILayout.LabelField("Skipped (object that blocks it  -  reason  -  renderers under it)", EditorStyles.miniBoldLabel);
        foreach (Blocker b in blockers.OrderByDescending(x => x.renderers).Take(80))
        {
            if (b.go == null) continue;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(b.go.name, EditorStyles.linkLabel, GUILayout.MaxWidth(150f)))
                {
                    Selection.activeGameObject = b.go;
                    EditorGUIUtility.PingObject(b.go);
                }
                GUILayout.Label(b.reason + "  (" + b.renderers + ")", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (!alwaysDynamic.Contains(b.go) && !animatronicCore.ContainsKey(b.go.transform) && FoodReason(b.go) == null
                    && GUILayout.Button(new GUIContent("Allow", "Treat it as static anyway (it never moves)."), GUILayout.Width(50f)))
                {
                    allowAnyway.Add(b.go);
                    Preview();
                    GUIUtility.ExitGUI();
                }
            }
        }
    }

    // ---------------- preview ----------------

    private void Preview()
    {
        toStatic.Clear();
        toClear.Clear();
        blockers.Clear();
        occluderCount = probeCount = alreadyOk = cameraNoOcclusion = 0;

        Dictionary<GameObject, Blocker> byGo = new Dictionary<GameObject, Blocker>();
        allowAnyway.RemoveAll(g => g == null);
        alwaysDynamic.RemoveAll(g => g == null);
        CollectAnimatronics();
        CollectFoodPrefabs();

        foreach (Scene scene in LoadedScenes())
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Camera cam in root.GetComponentsInChildren<Camera>(true))
                    if (!cam.useOcclusionCulling) cameraNoOcclusion++;

                foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(includeInactive))
                {
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;   // TextMeshPro etc.

                    GameObject go = r.gameObject;
                    StaticEditorFlags current = GameObjectUtility.GetStaticEditorFlags(go);

                    if (FindBlocker(go.transform, out GameObject blocker, out string reason))
                    {
                        if (!byGo.TryGetValue(blocker, out Blocker b))
                        {
                            b = new Blocker { go = blocker, reason = reason };
                            byGo.Add(blocker, b);
                            blockers.Add(b);
                        }
                        b.renderers++;
                        if ((current & AllUsedFlags) != 0) toClear.Add(r);
                        continue;
                    }

                    bool occluder = IsOccluder(r);
                    bool probes = UseLightProbes(r, mf.sharedMesh);
                    StaticEditorFlags wanted = StaticFlags | (occluder ? StaticEditorFlags.OccluderStatic : (StaticEditorFlags)0);
                    ReceiveGI wantedGI = probes ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps;

                    if ((current & AllUsedFlags) == wanted && r.receiveGI == wantedGI)
                    {
                        alreadyOk++;
                        continue;
                    }

                    toStatic.Add(r);
                    if (occluder) occluderCount++;
                    if (probes) probeCount++;
                }
            }
        }

        hasPreview = true;
        Repaint();
    }

    // Animatronics are never static. Besides the object that holds the animatronic script, this also covers:
    // - its whole prefab instance (e.g. BearlySetup: model, spawn / attack points), and
    // - every object the script points to in the Inspector (model, head, body parts kept somewhere else),
    // so a model that is not a child of the script object is still treated as moving.
    // Also: anything with a NavMeshAgent, and the jumpscare camera rig.
    private readonly Dictionary<Transform, string> animatronicCore = new Dictionary<Transform, string>();
    private readonly Dictionary<Transform, string> animatronicRefs = new Dictionary<Transform, string>();

    private void CollectAnimatronics()
    {
        animatronicCore.Clear();
        animatronicRefs.Clear();
        foreach (Scene scene in LoadedScenes())
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!(mb is AnimatronicBase) && !(mb is JumpscareCameraRig)) continue;
                    string reason = "animatronic " + mb.GetType().Name;
                    MarkAnimatronic(mb.gameObject, reason, animatronicCore);

                    SerializedProperty p = new SerializedObject(mb).GetIterator();
                    while (p.Next(true))
                    {
                        if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                        Transform target = p.objectReferenceValue is GameObject g ? g.transform
                                         : p.objectReferenceValue is Component c ? c.transform : null;
                        // only things in the scene, and never the scene-wide roots above the animatronic itself
                        if (target == null || !target.gameObject.scene.IsValid() || mb.transform.IsChildOf(target)) continue;
                        MarkAnimatronic(target.gameObject, reason + "." + p.name, animatronicRefs);
                    }
                }

                foreach (NavMeshAgent agent in root.GetComponentsInChildren<NavMeshAgent>(true))
                    MarkAnimatronic(agent.gameObject, "NavMeshAgent", animatronicCore);
            }
        }
    }

    private static void MarkAnimatronic(GameObject go, string reason, Dictionary<Transform, string> into)
    {
        if (!into.ContainsKey(go.transform)) into.Add(go.transform, reason);

        GameObject prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(go);
        if (prefabRoot != null && prefabRoot != go && !into.ContainsKey(prefabRoot.transform))
            into.Add(prefabRoot.transform, reason + " (prefab " + prefabRoot.name + ")");
    }

    // Food prefabs: every FoodData.prefab in the project, plus anything in these folders.
    private static readonly string[] FoodFolders = { "Assets/Prefeb/Food Prefab/", "Assets/3DModels/Food/" };
    private readonly HashSet<string> foodPrefabPaths = new HashSet<string>();

    private void CollectFoodPrefabs()
    {
        foodPrefabPaths.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:FoodData"))
        {
            FoodData data = AssetDatabase.LoadAssetAtPath<FoodData>(AssetDatabase.GUIDToAssetPath(guid));
            if (data != null && data.prefab != null) foodPrefabPaths.Add(AssetDatabase.GetAssetPath(data.prefab));
        }
    }

    // Returns a reason when g is the root of a food prefab instance (checks the whole variant / nesting chain).
    private string FoodReason(GameObject g)
    {
        if (!PrefabUtility.IsAnyPrefabInstanceRoot(g)) return null;
        for (GameObject src = PrefabUtility.GetCorrespondingObjectFromSource(g); src != null;
             src = PrefabUtility.GetCorrespondingObjectFromSource(src))
        {
            string path = AssetDatabase.GetAssetPath(src);
            if (foodPrefabPaths.Contains(path) || FoodFolders.Any(f => path.StartsWith(f)))
                return "food prefab " + Path.GetFileNameWithoutExtension(path);
        }
        return null;
    }

    // Walks up from t to the scene root. Returns the nearest object that makes t move.
    private bool FindBlocker(Transform t, out GameObject blocker, out string reason)
    {
        for (Transform n = t; n != null; n = n.parent)
        {
            GameObject g = n.gameObject;
            if (alwaysDynamic.Contains(g)) { blocker = g; reason = "Always Dynamic list"; return true; }
            // the animatronic itself can never be allowed: it walks, turns and jumpscares
            if (animatronicCore.TryGetValue(n, out reason)) { blocker = g; return true; }
            string food = FoodReason(g);
            if (food != null) { blocker = g; reason = food; return true; }
            if (allowAnyway.Contains(g)) continue;
            // objects an animatronic script points to: dynamic unless you Allow them (e.g. a room it references)
            if (animatronicRefs.TryGetValue(n, out reason)) { blocker = g; return true; }

            reason = WhyDynamic(g);
            if (reason != null) { blocker = g; return true; }
        }
        blocker = null;
        reason = null;
        return false;
    }

    private static string WhyDynamic(GameObject g)
    {
        foreach (string tag in DynamicTags)
            if (g.CompareTag(tag)) return "tag " + tag;

        string layer = LayerMask.LayerToName(g.layer);
        if (DynamicLayers.Contains(layer)) return "layer " + layer;

        foreach (System.Type type in MovingComponents)
            if (g.GetComponent(type) != null) return type.Name;

        // our own scripts (doors, animatronics, food, player, ...) may move / swap / spawn the object
        foreach (MonoBehaviour mb in g.GetComponents<MonoBehaviour>())
        {
            if (mb == null) continue;   // missing script
            if (mb.GetType().Assembly.GetName().Name.StartsWith("Assembly-CSharp")) return "script " + mb.GetType().Name;
        }
        return null;
    }

    private bool IsOccluder(Renderer r)
    {
        Vector3 size = r.bounds.size;
        if (Mathf.Max(size.x, size.y, size.z) < occluderMinSize) return false;

        // see-through things (glass, fences with alpha) must not hide what is behind them
        foreach (Material m in r.sharedMaterials)
            if (m != null && m.renderQueue >= (int)RenderQueue.AlphaTest) return false;
        return true;
    }

    private bool UseLightProbes(Renderer r, Mesh mesh)
    {
        if (!mesh.HasVertexAttribute(VertexAttribute.TexCoord1)) return true;   // no lightmap UVs: a lightmap would look broken
        Vector3 size = r.bounds.size;
        return Mathf.Max(size.x, size.y, size.z) < lightmapMinSize;
    }

    // ---------------- apply ----------------

    private void Apply()
    {
        Undo.SetCurrentGroupName("Mark Static Environment");
        int group = Undo.GetCurrentGroup();
        HashSet<Scene> dirty = new HashSet<Scene>();

        foreach (MeshRenderer r in toStatic)
        {
            if (r == null) continue;
            GameObject go = r.gameObject;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            bool occluder = IsOccluder(r);
            bool probes = mf != null && mf.sharedMesh != null && UseLightProbes(r, mf.sharedMesh);

            Undo.RecordObject(go, "Mark Static");
            Undo.RecordObject(r, "Mark Static");
            StaticEditorFlags flags = (GameObjectUtility.GetStaticEditorFlags(go) & ~AllUsedFlags)
                                      | StaticFlags | (occluder ? StaticEditorFlags.OccluderStatic : (StaticEditorFlags)0);
            GameObjectUtility.SetStaticEditorFlags(go, flags);
            r.receiveGI = probes ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps;
            dirty.Add(go.scene);
        }

        foreach (MeshRenderer r in toClear)
        {
            if (r == null) continue;
            GameObject go = r.gameObject;
            Undo.RecordObject(go, "Clear Static");
            GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) & ~AllUsedFlags);
            dirty.Add(go.scene);
        }

        Undo.CollapseUndoOperations(group);
        foreach (Scene s in dirty) EditorSceneManager.MarkSceneDirty(s);

        Debug.Log("[StaticEnvironment] Marked " + toStatic.Count + " renderer(s) static (" + occluderCount + " occluders), " +
                  "cleared static on " + toClear.Count + " moving renderer(s). Save the scene, then Bake Occlusion.");
        Preview();
    }

    private void EnableCameraOcclusion()
    {
        foreach (Scene scene in LoadedScenes())
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Camera cam in root.GetComponentsInChildren<Camera>(true))
                {
                    if (cam.useOcclusionCulling) continue;
                    Undo.RecordObject(cam, "Enable Occlusion Culling");
                    cam.useOcclusionCulling = true;
                    EditorSceneManager.MarkSceneDirty(scene);
                }
        Preview();
    }

    private void BakeOcclusion()
    {
        if (LoadedScenes().Any(s => s.isDirty)
            && !EditorUtility.DisplayDialog("Bake Occlusion", "Save the open scene(s) first? The occlusion data is stored next to the scene.", "Save and Bake", "Cancel"))
            return;
        EditorSceneManager.SaveOpenScenes();

        StaticOcclusionCulling.smallestOccluder = smallestOccluder;
        StaticOcclusionCulling.smallestHole = smallestHole;
        StaticOcclusionCulling.backfaceThreshold = backfaceThreshold;
        StaticOcclusionCulling.GenerateInBackground();
        Debug.Log("[StaticEnvironment] Occlusion bake started for: " + string.Join(", ", LoadedScenes().Select(s => s.name)));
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
