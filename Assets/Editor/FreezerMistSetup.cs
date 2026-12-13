using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// summary
// Editor tool: Tools > FreezerRoom > Cold Mist
// Run it with the FreezerRoom scene open, then save the scene. It builds "Cold Mist" with three Particle Systems:
//   Floor Mist  - big, slow, pale-blue fog puffs creeping over the whole floor (cold air sits low).
//   Rack Vapor  - one per rack: cold vapor rolling off the top of the rack and sinking to the floor.
//   Frost Motes - tiny glittering ice crystals floating in the air.
// The room size comes from the "Map" object's renderers (fallback: around the Player).
// The racks are every FoodRack in the scene plus every "rack textured" model instance.
// Safe to run again: it deletes the old "Cold Mist" first. Every number to tweak is a const below.
// Materials go to Assets/Materials/FreezerRoom (they reuse the SmokePuff texture of the main menu).
public static class FreezerMistSetup
{
    private const string SceneName = "FreezerRoom";
    private const string RootName = "Cold Mist";
    private const string MapName = "Map";
    private const string RackModelPath = "Assets/3DModels/FreezerRoom/rack textured.fbx";
    private const string MaterialFolder = "Assets/Materials/FreezerRoom";

    // ---- floor mist ----
    private const float FloorMistHeight = 0.25f;          // emitter centre above the floor
    private const float FloorMistDensity = 0.12f;         // puffs per second per square metre
    private const int FloorMistMaxRate = 40;
    private const float FloorMistSizeMin = 1.8f, FloorMistSizeMax = 3.5f;
    private static readonly Color FloorMistColor = new Color(0.78f, 0.88f, 1f, 0.22f);

    // ---- rack vapor ----
    private const float VaporRate = 8f;                   // per rack
    private const float VaporFallSpeed = 0.28f;           // m/s, cold air sinks
    private const float VaporSizeMin = 0.35f, VaporSizeMax = 0.7f;
    private static readonly Color VaporColor = new Color(0.85f, 0.93f, 1f, 0.16f);

    // ---- frost motes ----
    private const float MoteDensity = 0.25f;              // per second per square metre
    private const int MoteMaxRate = 50;
    private const float MoteSizeMin = 0.012f, MoteSizeMax = 0.03f;
    private static readonly Color MoteColor = new Color(0.75f, 0.9f, 1f, 0.8f);

    private const float MaxRoomSide = 40f;                // ignore silly bounds (terrain etc.)
    private const float RoomMargin = 0.5f;                // keep the fog emitter this far inside the walls

    [MenuItem("Tools/FreezerRoom/Cold Mist")]
    private static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Cold Mist", "Stop Play mode first.", "OK");
            return;
        }
        if (EditorSceneManager.GetActiveScene().name != SceneName)
        {
            EditorUtility.DisplayDialog("Cold Mist", "Open the FreezerRoom scene first.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Freezer Cold Mist");
        int group = Undo.GetCurrentGroup();

        GameObject old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        Bounds room = RoomBounds();
        float floorY = room.min.y;

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create Cold Mist");
        root.transform.position = new Vector3(room.center.x, floorY, room.center.z);

        Material mist = MistMaterial("ColdMist", false, 1.2f);
        Material vapor = MistMaterial("ColdVapor", false, 0.4f);
        Material frost = MistMaterial("FrostMote", true, 0.1f);

        Vector2 floorSize = new Vector2(Mathf.Max(1f, room.size.x - RoomMargin * 2f), Mathf.Max(1f, room.size.z - RoomMargin * 2f));
        BuildFloorMist(Child(root, "Floor Mist", new Vector3(0f, FloorMistHeight, 0f)), mist, floorSize);
        BuildFrostMotes(Child(root, "Frost Motes", new Vector3(0f, Mathf.Min(room.size.y, 3f) * 0.5f, 0f)), frost,
                        new Vector3(floorSize.x, Mathf.Min(room.size.y, 3f), floorSize.y));

        int racks = 0;
        foreach (GameObject rack in FindRacks())
        {
            Bounds b = RendererBounds(rack);
            if (b.size.magnitude < 0.1f || b.size.x > 6f || b.size.z > 6f) continue;
            GameObject go = Child(root, "Rack Vapor (" + rack.name + ")", Vector3.zero);
            go.transform.position = new Vector3(b.center.x, b.max.y, b.center.z);
            BuildRackVapor(go, vapor, b.size, b.max.y - floorY);
            racks++;
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("Cold Mist built: floor " + floorSize.x.ToString("0.0") + " x " + floorSize.y.ToString("0.0") +
                  " m at y " + floorY.ToString("0.00") + ", vapor on " + racks + " rack(s). " +
                  "If the fog is in the wrong place, move/resize the children of \"" + RootName + "\". Save the scene to keep it.", root);
    }

    // ---------------------------------------------------------------- particle systems

    private static void BuildFloorMist(GameObject go, Material mat, Vector2 floorSize)
    {
        ParticleSystem ps = NewSystem(go);

        var main = ps.main;
        main.duration = 20f;
        main.loop = true;
        main.prewarm = true;                              // room is already foggy when the player walks in
        main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(FloorMistSizeMin, FloorMistSizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = FloorMistColor;
        main.maxParticles = 300;

        var emission = ps.emission;
        emission.rateOverTime = Mathf.Clamp(floorSize.x * floorSize.y * FloorMistDensity, 4f, FloorMistMaxRate);

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(floorSize.x, 0.2f, floorSize.y);
        shape.randomDirectionAmount = 1f;

        var vel = ps.velocityOverLifetime;               // keep it hugging the floor
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.01f, 0.01f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.2f));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeInOut(0.3f, 0.7f);

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.08f;
        noise.frequency = 0.2f;
        noise.scrollSpeed = 0.05f;

        SetRenderer(go, mat, 1.5f);
        ps.Play();
    }

    private static void BuildRackVapor(GameObject go, Material mat, Vector3 rackSize, float height)
    {
        ParticleSystem ps = NewSystem(go);
        float fallTime = Mathf.Clamp(height / VaporFallSpeed, 2f, 10f);

        var main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(fallTime * 0.8f, fallTime * 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.05f);
        main.startSize = new ParticleSystem.MinMaxCurve(VaporSizeMin, VaporSizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = VaporColor;
        main.maxParticles = 120;

        var emission = ps.emission;
        emission.rateOverTime = VaporRate;

        var shape = ps.shape;                             // the top of the rack
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(rackSize.x * 0.9f, 0.05f, rackSize.z * 0.9f);
        shape.randomDirectionAmount = 1f;

        // sink and spread a little (all three axes must use the same curve mode: two constants)
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
        vel.y = new ParticleSystem.MinMaxCurve(-VaporFallSpeed * 1.1f, -VaporFallSpeed * 0.8f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);

        var size = ps.sizeOverLifetime;                  // grows as it falls and thins out
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 2.5f));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeInOut(0.15f, 0.6f);

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.12f;
        noise.frequency = 0.5f;
        noise.scrollSpeed = 0.2f;

        SetRenderer(go, mat, 1f);
        ps.Play();
    }

    private static void BuildFrostMotes(GameObject go, Material mat, Vector3 area)
    {
        ParticleSystem ps = NewSystem(go);

        var main = ps.main;
        main.duration = 10f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.03f);
        main.startSize = new ParticleSystem.MinMaxCurve(MoteSizeMin, MoteSizeMax);
        main.startColor = MoteColor;
        main.gravityModifier = 0.002f;                    // drift down very slowly, like snow dust
        main.maxParticles = 400;

        var emission = ps.emission;
        emission.rateOverTime = Mathf.Clamp(area.x * area.z * MoteDensity, 5f, MoteMaxRate);

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = area;
        shape.randomDirectionAmount = 1f;

        var col = ps.colorOverLifetime;                   // twinkle: fade in and out a few times
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.3f, 0.35f),
                    new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0.4f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.05f;
        noise.frequency = 0.6f;
        noise.scrollSpeed = 0.1f;

        SetRenderer(go, mat, 0.05f);
        ps.Play();
    }

    private static ParticleSystem NewSystem(GameObject go)
    {
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = true;
        return ps;
    }

    private static void SetRenderer(GameObject go, Material mat, float maxScreenSize)
    {
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.maxParticleSize = maxScreenSize;               // big puffs may fill the screen when the player walks through
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sortMode = ParticleSystemSortMode.Distance;
    }

    private static Gradient FadeInOut(float fadeIn, float fadeOutStart)
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn),
                    new GradientAlphaKey(1f, fadeOutStart), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    // ---------------------------------------------------------------- scene lookup

    private static Bounds RoomBounds()
    {
        GameObject map = GameObject.Find(MapName);
        if (map != null)
        {
            Bounds b = RendererBounds(map);
            if (b.size.x > 1f && b.size.z > 1f && b.size.x < MaxRoomSide && b.size.z < MaxRoomSide) return b;
            Debug.LogWarning("Cold Mist: \"" + MapName + "\" bounds look wrong (" + b.size + "), using the area around the Player instead.");
        }

        Vector3 c = Vector3.zero;
        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            c = player.transform.position;
            if (Physics.Raycast(c + Vector3.up, Vector3.down, out RaycastHit hit, 10f)) c.y = hit.point.y;
        }
        return new Bounds(c + Vector3.up * 1.5f, new Vector3(10f, 3f, 10f));
    }

    private static List<GameObject> FindRacks()
    {
        var found = new List<GameObject>();
        foreach (FoodRack fr in Object.FindObjectsByType<FoodRack>(FindObjectsSortMode.None))
            found.Add(fr.gameObject);

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(RackModelPath);
        if (model != null)
            foreach (GameObject go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                {
                    if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                    if (PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) != model) continue;
                    if (found.Exists(f => t.IsChildOf(f.transform) || f.transform.IsChildOf(t))) continue;
                    found.Add(t.gameObject);
                }
        return found;
    }

    private static Bounds RendererBounds(GameObject go)
    {
        bool first = true;
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    private static GameObject Child(GameObject parent, string name, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        return go;
    }

    // ---------------------------------------------------------------- materials

    // URP Particles/Unlit, transparent, soft particles. additive = glowing (frost motes), otherwise alpha (mist)
    private static Material MistMaterial(string name, bool additive, float softFar)
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Materials", "FreezerRoom");

        string path = MaterialFolder + "/" + name + ".mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null) mat.shader = shader;

        SetF(mat, "_Surface", 1f);
        SetF(mat, "_Blend", additive ? 2f : 0f);
        SetF(mat, "_SrcBlend", (float)BlendMode.SrcAlpha);
        SetF(mat, "_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        SetF(mat, "_SrcBlendAlpha", (float)BlendMode.One);
        SetF(mat, "_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        SetF(mat, "_ZWrite", 0f);
        SetF(mat, "_Cull", (float)CullMode.Off);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;

        SetF(mat, "_SoftParticlesEnabled", 1f);           // fade where the mist touches floor / racks
        SetF(mat, "_SoftParticlesNearFadeDistance", 0f);
        SetF(mat, "_SoftParticlesFarFadeDistance", softFar);
        if (mat.HasProperty("_SoftParticleFadeParams")) mat.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / softFar, 0f, 0f));
        mat.EnableKeyword("_SOFTPARTICLES_ON");

        // same soft noisy puff as the main menu smoke (created there if missing)
        Texture2D puff = MainMenuAtmosphereSetup.MakeTexture("SmokePuff", 128, (u, v) =>
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            float soft = Mathf.Clamp01(1f - d);
            soft = soft * soft * (3f - 2f * soft);
            return soft * Mathf.Lerp(0.6f, 1f, Mathf.PerlinNoise(u * 6f + 13.1f, v * 6f + 7.7f));
        });
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", puff);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);   // tint comes from the particles
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    private static void SetF(Material mat, string prop, float v)
    {
        if (mat.HasProperty(prop)) mat.SetFloat(prop, v);
    }
}
