using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Editor tool: Tools > Lighting > Make Selected Glow
// Select a lamp model in the scene (e.g. LEDLight) and run it. It:
// 1. Makes a glowing copy of each material on the model ("<name>_Glow.mat" in Assets/3DModels/Materials/Light):
//    same color / texture, with Emission turned on, so the model itself shines.
// 2. Puts those materials on the model's renderers.
// 3. Adds a child "Glow Light" (Spot light pointing down from under the model) so the room is actually lit.
// 4. Adds LightFixture (on / off / flicker) on the selected object and links the renderers and the light.
// Safe to run again: it reuses the materials, the light and the LightFixture.
public static class LightGlowSetup
{
    private const string Folder = "Assets/3DModels/Materials/Light";
    private const string LightName = "Glow Light";
    private static readonly Color GlowColor = new Color(1f, 0.97f, 0.9f);   // slightly warm white
    private const float GlowIntensity = 3f;   // HDR multiplier on the emission
    private const float RoomBrightness = 0.5f; // how bright the floor gets (about 0.5 = dim, 1 = normal). Lower = darker room.

    [MenuItem("Tools/Lighting/Make Selected Glow")]
    private static void Setup()
    {
        GameObject target = Selection.activeGameObject;
        if (target == null || EditorUtility.IsPersistent(target))
        {
            EditorUtility.DisplayDialog("Make Glow", "Select the lamp model in the Hierarchy first (e.g. LEDLight).", "OK");
            return;
        }

        List<Renderer> renderers = new List<Renderer>();
        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
        {
            if (r is MeshRenderer || r is SkinnedMeshRenderer) renderers.Add(r);
        }
        if (renderers.Count == 0)
        {
            EditorUtility.DisplayDialog("Make Glow", target.name + " has no mesh to make glow.", "OK");
            return;
        }

        EnsureFolder();

        // 1 + 2: glowing copies of the materials
        Dictionary<Material, Material> glowOf = new Dictionary<Material, Material>();
        foreach (Renderer r in renderers)
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                if (!glowOf.TryGetValue(mats[i], out Material glow))
                {
                    glow = GetOrCreateGlow(mats[i]);
                    glowOf[mats[i]] = glow;
                }
                mats[i] = glow;
            }
            Undo.RecordObject(r, "Make Glow");
            r.sharedMaterials = mats;
        }

        // 3: the real light, just under the model, pointing down
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);

        Transform lightT = target.transform.Find(LightName);
        if (lightT == null)
        {
            GameObject lightObj = new GameObject(LightName);
            Undo.RegisterCreatedObjectUndo(lightObj, "Create Glow Light");
            lightT = lightObj.transform;
            lightT.SetParent(target.transform, false);
        }
        Undo.RecordObject(lightT, "Place Glow Light");
        lightT.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.min.y - 0.05f, bounds.center.z),
                                      Quaternion.LookRotation(Vector3.down, target.transform.forward));

        Light light = lightT.GetComponent<Light>();
        if (light == null) light = Undo.AddComponent<Light>(lightT.gameObject);
        Undo.RecordObject(light, "Setup Glow Light");
        // light gets weaker with distance squared, so a lamp high above the floor needs a bigger intensity.
        // intensity = RoomBrightness x height^2 gives the same soft brightness on the floor for any ceiling height.
        float height = FloorDistance(lightT.position);
        light.type = LightType.Spot;
        light.color = GlowColor;
        light.intensity = RoomBrightness * height * height;
        light.range = height * 3f;
        light.spotAngle = 150f;
        light.innerSpotAngle = 80f;
        light.shadows = LightShadows.Soft;

        // 4: on / off / flicker control
        LightFixture fixture = target.GetComponent<LightFixture>();
        if (fixture == null) fixture = Undo.AddComponent<LightFixture>(target);
        SerializedObject so = new SerializedObject(fixture);
        SerializedProperty rProp = so.FindProperty("glowRenderers");
        rProp.arraySize = renderers.Count;
        for (int i = 0; i < renderers.Count; i++) rProp.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
        SerializedProperty lProp = so.FindProperty("lights");
        lProp.arraySize = 1;
        lProp.GetArrayElementAtIndex(0).objectReferenceValue = light;
        so.FindProperty("glowColor").colorValue = GlowColor * GlowIntensity;
        so.ApplyModifiedProperties();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(target.scene);
        Debug.Log("[LightGlowSetup] " + target.name + " now glows: " + glowOf.Count + " glow material(s), a Spot light \"" +
                  LightName + "\" and LightFixture. Save the scene (Ctrl+S).", target);
    }

    private static Material GetOrCreateGlow(Material source)
    {
        // already a glow material (tool run again)
        if (source.name.EndsWith("_Glow") && source.IsKeywordEnabled("_EMISSION")) return source;

        string path = Folder + "/" + Sanitize(source.name) + "_Glow.mat";
        Material glow = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (glow == null)
        {
            glow = new Material(source);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null && glow.shader != lit)
            {
                Texture tex = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : source.mainTexture;
                Color col = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.color;
                glow.shader = lit;
                glow.SetTexture("_BaseMap", tex);
                glow.SetColor("_BaseColor", col);
            }
            AssetDatabase.CreateAsset(glow, path);
        }

        // emission = the base texture, tinted, brighter than 1 so it looks lit
        glow.EnableKeyword("_EMISSION");
        if (glow.HasProperty("_BaseMap") && glow.HasProperty("_EmissionMap"))
            glow.SetTexture("_EmissionMap", glow.GetTexture("_BaseMap"));
        glow.SetColor("_EmissionColor", GlowColor * GlowIntensity);
        glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;   // also lights the room when baking
        EditorUtility.SetDirty(glow);
        return glow;
    }

    // distance from the light down to the floor (3 m if nothing is hit)
    private static float FloorDistance(Vector3 from)
    {
        Physics.SyncTransforms();
        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 100f, ~0, QueryTriggerInteraction.Ignore))
            return Mathf.Max(1f, hit.distance);
        return 3f;
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/3DModels/Materials", "Light");
    }

    private static string Sanitize(string name)
    {
        foreach (char c in System.IO.Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Replace(" (Instance)", "");
    }
}
