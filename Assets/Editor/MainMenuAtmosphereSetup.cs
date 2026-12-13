using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// summary
// Editor tool for the MainMenu scene (run it with MainMenu open, then save the scene):
//
//   Tools > Main Menu > Atmosphere > Car Exhaust + Lights
//     Puts "Car FX" under the car: exhaust smoke (Particle System), two headlights (Spot Lights)
//     with glowing lenses and soft light beams, two red tail lights.
//     The car is the selected object, or "Car (placeholder)". Its local +Z is the front:
//     if the lights end up at the back, rotate "Car FX" 180 degrees on Y (or swap the car model).
//
//   Tools > Main Menu > Atmosphere > Fog
//     Scene fog (Lighting > Environment) in the camera's background colour, so the horizon blends,
//     plus "Ground Fog": big slow particles drifting low over the parking lot.
//
//   Tools > Main Menu > Atmosphere > All
//
// Safe to run again: it removes what it built before. Materials / textures / meshes go to
// Assets/Materials/MainMenu3D/Atmosphere. Every number to tweak is a const just below.
// The glow of the lenses needs Bloom: the scene's Volume has it, but the camera's
// "Post Processing" checkbox must be on to see it.
public static class MainMenuAtmosphereSetup
{
    private const string SceneName = "Tutorial";   // the 3D parking lot menu (was MainMenu)
    internal const string CarName = "Car (placeholder)";
    private const string CarFxName = "Car FX";
    private const string GroundFogName = "Ground Fog";
    private const string LotRootName = "ParkingLot3D";
    internal const string AssetFolder = "Assets/Materials/MainMenu3D/Atmosphere";

    // ---- exhaust ----
    private const float ExhaustRate = 20f;              // puffs per second
    private const float ExhaustLifetimeMin = 1.5f, ExhaustLifetimeMax = 2.5f;
    private const float ExhaustSpeedMin = 0.3f, ExhaustSpeedMax = 0.8f;
    private const float ExhaustSizeMin = 0.15f, ExhaustSizeMax = 0.25f;
    private const float ExhaustGrow = 5f;               // size at the end = start size x this
    private const float ExhaustRise = 0.25f;            // m/s upwards
    private static readonly Color ExhaustColor = new Color(0.75f, 0.75f, 0.75f, 0.35f);

    // ---- lights ----
    private static readonly Color HeadlightColor = new Color(1f, 0.95f, 0.85f);
    private const float HeadlightIntensity = 12f;
    private const float HeadlightRange = 22f;
    private const float HeadlightAngle = 55f, HeadlightInnerAngle = 30f;
    private const float HeadlightTiltDown = 5f;          // degrees
    private const float LensGlow = 4f;                   // HDR emission strength
    private const float BeamLength = 7f, BeamRadius = 1.6f;
    private const float BeamAlpha = 0.12f;               // 0 = no visible beam
    private static readonly Color TailColor = new Color(1f, 0.05f, 0.03f);
    private const float TailIntensity = 1.5f, TailRange = 2.5f;

    // ---- fog ----
    private const float FogDensity = 0.045f;            // Exponential Squared
    private static readonly Color FallbackFogColor = new Color(0.16f, 0.16f, 0.18f);   // menu sky
    private const float GroundFogRate = 6f;
    private const float GroundFogHeight = 0.4f;
    private const float GroundFogSizeMin = 4f, GroundFogSizeMax = 7f;
    private static readonly Color GroundFogColor = new Color(0.55f, 0.57f, 0.6f, 0.12f);
    private static readonly Vector3 FallbackLotCenter = new Vector3(-4.75f, 0f, 0f);
    private static readonly Vector3 FallbackLotSize = new Vector3(26f, 0f, 22f);

    // ---------------------------------------------------------------- menu items

    [MenuItem("Tools/Main Menu/Atmosphere/Car Exhaust + Lights")]
    private static void CarMenu()
    {
        if (CheckScene()) Run("Car Exhaust + Lights", () => BuildCarFx());
    }

    [MenuItem("Tools/Main Menu/Atmosphere/Fog")]
    private static void FogMenu()
    {
        if (CheckScene()) Run("Menu Fog", () => BuildFog());
    }

    [MenuItem("Tools/Main Menu/Atmosphere/All")]
    private static void AllMenu()
    {
        if (CheckScene()) Run("Menu Atmosphere", () => { BuildCarFx(); BuildFog(); });
    }

    private static bool CheckScene()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Atmosphere", "Stop Play mode first.", "OK");
            return false;
        }
        if (EditorSceneManager.GetActiveScene().name != SceneName)
        {
            EditorUtility.DisplayDialog("Atmosphere", "Open the Tutorial scene (the 3D lot) first.", "OK");
            return false;
        }
        return true;
    }

    private static void Run(string undoName, System.Action action)
    {
        Undo.SetCurrentGroupName(undoName);
        int group = Undo.GetCurrentGroup();
        action();
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    // ---------------------------------------------------------------- car

    private static void BuildCarFx()
    {
        // a selected object with "car" in its name (e.g. a real car model), otherwise the placeholder
        GameObject car = Selection.activeGameObject;
        if (car != null && car.name == CarFxName && car.transform.parent != null) car = car.transform.parent.gameObject;
        if (car == null || car.name.ToLowerInvariant().IndexOf("car") < 0 || car.name == CarFxName ||
            car.GetComponentInChildren<Renderer>() == null)
            car = GameObject.Find(CarName);
        if (car == null)
        {
            EditorUtility.DisplayDialog("Car Exhaust + Lights", "Select the car, or keep an object named \"" + CarName + "\".", "OK");
            return;
        }

        BuildCarFx(car);
    }

    // Build "Car FX" under this object (used directly by MainMenuIntroCinematicSetup).
    // measureFrom: whose renderers give the car's size (default: the car itself), e.g. when "car" is an
    // upright mount next to a model whose own axes are not upright (Maya Z-up).
    internal static void BuildCarFx(GameObject car, Transform measureFrom = null)
    {
        Transform old = car.transform.Find(CarFxName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        // size of the car in its own axes, in metres (works for the box and for a real model)
        Bounds local = LocalBoundsMetres(car.transform, measureFrom);
        Vector3 min = local.min, max = local.max;

        // root under the car with the car's scale undone, so lights and particles are not stretched
        var root = new GameObject(CarFxName);
        Undo.RegisterCreatedObjectUndo(root, "Create Car FX");
        root.transform.SetParent(car.transform, false);
        Vector3 ls = car.transform.lossyScale;
        root.transform.localScale = new Vector3(1f / NonZero(ls.x), 1f / NonZero(ls.y), 1f / NonZero(ls.z));

        float lightY = min.y + Mathf.Min(0.65f, (max.y - min.y) * 0.45f);
        float sideX = Mathf.Max(0.2f, (max.x - min.x) * 0.5f - 0.3f);
        float cx = local.center.x;
        var mats = new FxMaterials();

        // headlights (front = +Z)
        Quaternion forward = Quaternion.Euler(HeadlightTiltDown, 0f, 0f);
        for (int side = -1; side <= 1; side += 2)
        {
            var p = new Vector3(cx + side * sideX, lightY, max.z + 0.02f);
            GameObject head = Child(root, side < 0 ? "Headlight L" : "Headlight R", p, forward);
            var light = head.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = HeadlightColor;
            light.intensity = HeadlightIntensity;
            light.range = HeadlightRange;
            light.spotAngle = HeadlightAngle;
            light.innerSpotAngle = HeadlightInnerAngle;
            light.shadows = side < 0 ? LightShadows.Soft : LightShadows.None;   // one shadow is enough

            Lens(head, "Lens", new Vector3(0.35f, 0.15f, 0.04f), mats.headLens);

            if (BeamAlpha > 0f)
            {
                var beam = new GameObject("Beam");
                beam.transform.SetParent(head.transform, false);
                beam.AddComponent<MeshFilter>().sharedMesh = mats.beamMesh;
                var mr = beam.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mats.beam;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        // tail lights (back = -Z)
        for (int side = -1; side <= 1; side += 2)
        {
            var p = new Vector3(cx + side * sideX, lightY, min.z - 0.02f);
            GameObject tail = Child(root, side < 0 ? "Tail Light L" : "Tail Light R", p, Quaternion.Euler(0f, 180f, 0f));
            var light = tail.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = TailColor;
            light.intensity = TailIntensity;
            light.range = TailRange;
            light.shadows = LightShadows.None;
            Lens(tail, "Lens", new Vector3(0.3f, 0.12f, 0.04f), mats.tailLens);
        }

        // exhaust: low on the back, left side, blowing backwards and a little up
        var exhaustPos = new Vector3(cx - sideX + 0.1f, min.y + 0.25f, min.z - 0.05f);
        GameObject exhaust = Child(root, "Exhaust", exhaustPos, Quaternion.Euler(-10f, 180f, 0f));
        BuildExhaust(exhaust, mats.smoke);

        Selection.activeGameObject = root;
        Debug.Log("Car FX built on " + car.name + ". If the headlights are at the back, rotate \"" + CarFxName +
                  "\" 180 on Y. Save the scene to keep it.", root);
    }

    private static void BuildExhaust(GameObject go, Material mat)
    {
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.prewarm = true;                          // already smoking when the menu opens
        main.startLifetime = new ParticleSystem.MinMaxCurve(ExhaustLifetimeMin, ExhaustLifetimeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(ExhaustSpeedMin, ExhaustSpeedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(ExhaustSizeMin, ExhaustSizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = ExhaustColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // smoke stays behind when the car moves
        main.maxParticles = 120;
        main.playOnAwake = true;

        var emission = ps.emission;
        emission.rateOverTime = ExhaustRate;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 0.03f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0f);
        vel.y = new ParticleSystem.MinMaxCurve(ExhaustRise);
        vel.z = new ParticleSystem.MinMaxCurve(0f);

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(ExhaustGrow, AnimationCurve.EaseInOut(0f, 1f / ExhaustGrow, 1f, 1f));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeInOut(Color.white, new Color(0.6f, 0.6f, 0.6f), 0.1f);

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.25f;
        noise.frequency = 0.6f;
        noise.scrollSpeed = 0.3f;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;

        ps.Play();
    }

    // ---------------------------------------------------------------- fog

    private static void BuildFog()
    {
        Color fogColor = FallbackFogColor;
        Camera cam = Camera.main;
        if (cam != null && cam.clearFlags == CameraClearFlags.SolidColor) fogColor = cam.backgroundColor;
        fogColor.a = 1f;

        // scene fog (Lighting > Environment). Not undone by Ctrl+Z: switch it off there.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = FogDensity;
        RenderSettings.fogColor = fogColor;

        // ground fog over the lot
        GameObject old = GameObject.Find(GroundFogName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        Vector3 center = FallbackLotCenter, size = FallbackLotSize;
        GameObject lot = GameObject.Find(LotRootName);
        if (lot != null)
            foreach (Renderer r in lot.GetComponentsInChildren<Renderer>(true))
                if (r.name == "pCube1") { center = r.bounds.center; size = r.bounds.size; break; }

        var go = new GameObject(GroundFogName);
        Undo.RegisterCreatedObjectUndo(go, "Create Ground Fog");
        if (lot != null) go.transform.SetParent(lot.transform, false);
        go.transform.position = new Vector3(center.x, GroundFogHeight, center.z);

        var mats = new FxMaterials();
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 20f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(12f, 18f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(GroundFogSizeMin, GroundFogSizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = GroundFogColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 150;
        main.playOnAwake = true;

        var emission = ps.emission;
        emission.rateOverTime = GroundFogRate;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(size.x + 6f, 0.3f, size.z + 6f);
        shape.randomDirectionAmount = 1f;                 // drift every way, not only up

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeInOut(Color.white, Color.white, 0.25f);

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.1f;
        noise.frequency = 0.15f;
        noise.scrollSpeed = 0.05f;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mats.groundFog;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.maxParticleSize = 2f;                    // allow big sprites up close
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        ps.Play();
        Debug.Log("Fog on (Exponential Squared, density " + FogDensity + ") + Ground Fog over the lot. Save the scene to keep it.", go);
    }

    // ---------------------------------------------------------------- helpers

    private static GameObject Child(GameObject parent, string name, Vector3 localPos, Quaternion localRot)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        return go;
    }

    // a thin glowing block, without a collider (it must not catch the menu look ray)
    private static void Lens(GameObject parent, string name, Vector3 size, Material mat)
    {
        GameObject lens = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(lens.GetComponent<Collider>());
        lens.name = name;
        lens.transform.SetParent(parent.transform, false);
        lens.transform.localScale = size;
        var mr = lens.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
    }

    internal static Bounds LocalBoundsMetres(Transform car, Transform measureFrom = null)
    {
        Vector3 s = car.lossyScale;
        bool any = false;
        var b = new Bounds();
        foreach (Renderer r in (measureFrom != null ? measureFrom : car).GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r.transform.name == "Lens" || r.transform.name == "Beam") continue;
            if (r.GetComponentInParent<MenuOption>() != null) continue;   // menu words on the car
            Bounds wb = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? wb.min.x : wb.max.x,
                                             (i & 2) == 0 ? wb.min.y : wb.max.y,
                                             (i & 4) == 0 ? wb.min.z : wb.max.z);
                Vector3 p = Vector3.Scale(car.InverseTransformPoint(corner), s);   // car axes, metres
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        if (!any) b = new Bounds(Vector3.zero, new Vector3(2f, 1.5f, 4.4f));
        return b;
    }

    private static float NonZero(float v) => Mathf.Abs(v) < 0.0001f ? 1f : v;

    private static Gradient FadeInOut(Color start, Color end, float fadeIn)
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    // ---------------------------------------------------------------- assets

    private class FxMaterials
    {
        public readonly Material smoke;
        public readonly Material groundFog;
        public readonly Material beam;
        public readonly Material headLens;
        public readonly Material tailLens;
        public readonly Mesh beamMesh;

        public FxMaterials()
        {
            EnsureFolder(AssetFolder);
            Texture2D puff = MakeTexture("SmokePuff", 128, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;   // 0 centre, 1 edge
                float soft = Mathf.Clamp01(1f - d);
                soft = soft * soft * (3f - 2f * soft);
                float n = Mathf.PerlinNoise(u * 6f + 13.1f, v * 6f + 7.7f);
                return soft * Mathf.Lerp(0.6f, 1f, n);
            });
            Texture2D fade = MakeTexture("BeamFade", 64, (u, v) =>
            {
                float along = 1f - v;                          // bright at the lamp, gone at the end
                return along * along;
            });

            smoke = Particle("ExhaustSmoke", puff, Color.white, false, 0.3f);
            groundFog = Particle("GroundFog", puff, Color.white, false, 1.5f);
            beam = Particle("HeadlightBeam", fade, new Color(HeadlightColor.r, HeadlightColor.g, HeadlightColor.b, BeamAlpha), true, 0.5f);
            headLens = Emissive("HeadlightLens", HeadlightColor, LensGlow);
            tailLens = Emissive("TailLightLens", TailColor, LensGlow * 0.6f);
            beamMesh = Cone("HeadlightBeamCone", BeamLength, BeamRadius, 24);
        }
    }

    // URP Particles/Unlit, transparent. additive = light (beams), otherwise alpha blended (smoke)
    internal static Material Particle(string name, Texture tex, Color color, bool additive, float softFar)
    {
        string path = AssetFolder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null) mat.shader = shader;

        SetF(mat, "_Surface", 1f);                         // transparent
        SetF(mat, "_Blend", additive ? 2f : 0f);           // 2 = additive, 0 = alpha
        SetF(mat, "_SrcBlend", (float)BlendMode.SrcAlpha);
        SetF(mat, "_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        SetF(mat, "_SrcBlendAlpha", (float)BlendMode.One);
        SetF(mat, "_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        SetF(mat, "_ZWrite", 0f);
        SetF(mat, "_Cull", (float)CullMode.Off);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;

        // soft particles: fade where they touch the ground / walls (URP asset has the depth texture on)
        SetF(mat, "_SoftParticlesEnabled", 1f);
        SetF(mat, "_SoftParticlesNearFadeDistance", 0f);
        SetF(mat, "_SoftParticlesFarFadeDistance", softFar);
        if (mat.HasProperty("_SoftParticleFadeParams")) mat.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / softFar, 0f, 0f));
        mat.EnableKeyword("_SOFTPARTICLES_ON");

        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    internal static Material Emissive(string name, Color color, float glow)
    {
        string path = AssetFolder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null && GraphicsSettings.currentRenderPipeline != null)
                shader = GraphicsSettings.currentRenderPipeline.defaultMaterial.shader;
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        mat.color = color;
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * glow);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void SetF(Material mat, string prop, float v)
    {
        if (mat.HasProperty(prop)) mat.SetFloat(prop, v);
    }

    // white texture, alpha from alphaAt(u, v), saved as a PNG next to the materials
    internal static Texture2D MakeTexture(string name, int size, System.Func<float, float, float> alphaAt)
    {
        string path = AssetFolder + "/" + name + ".png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = Mathf.Clamp01(alphaAt((x + 0.5f) / size, (y + 0.5f) / size));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.alphaIsTransparency = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // open cone along +Z: apex at the lamp, ring of radius r at length; v = 0 at the lamp, 1 at the end
    private static Mesh Cone(string name, float length, float radius, int segments)
    {
        string path = AssetFolder + "/" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();

        var verts = new Vector3[(segments + 1) * 2];
        var uvs = new Vector2[verts.Length];
        var tris = new int[segments * 6];
        const float lampRadius = 0.08f;
        for (int i = 0; i <= segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            verts[i * 2] = dir * lampRadius;
            verts[i * 2 + 1] = dir * radius + Vector3.forward * length;
            uvs[i * 2] = new Vector2(i / (float)segments, 0f);
            uvs[i * 2 + 1] = new Vector2(i / (float)segments, 1f);
        }
        for (int i = 0; i < segments; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            int t = i * 6;
            tris[t] = a; tris[t + 1] = c; tris[t + 2] = b;
            tris[t + 3] = b; tris[t + 4] = c; tris[t + 5] = d;
        }
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }
}
