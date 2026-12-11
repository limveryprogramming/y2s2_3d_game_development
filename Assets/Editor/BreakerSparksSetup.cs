using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Editor tool: Tools > Store Room > Add Breaker Sparks
// Select the power switch (the object with ElectricDevice) and run it. Nothing selected = the first ElectricDevice
// in the open scene. It adds a child "BreakerSparks" with:
// - A spark Particle System (stretched, gravity, no looping, emitted only by script):
//     Color over Lifetime: white-hot -> yellow -> orange -> faded out.
//     Collision: World, sparks bounce on the floor / walls and lose speed.
//     Sub Emitters: on Collision, the child "SparkSplash" throws 2-4 tiny sparks (inherits the spark's color).
// - BreakerSparks (the script that fires bursts from the device's events).
// - An additive spark material in Assets/3DModels/Materials/Particles/BreakerSpark.mat (URP Particles/Unlit).
// The sparks start at the middle-front of the switch pointing along its forward axis: move / rotate the
// BreakerSparks object afterwards to put it exactly where the sparks should come out.
// Safe to run again: it rebuilds the settings on the existing objects instead of making new ones.
public static class BreakerSparksSetup
{
    private const string Folder = "Assets/3DModels/Materials/Particles";
    private const string MaterialPath = Folder + "/BreakerSpark.mat";
    private const string SparksName = "BreakerSparks";
    private const string SplashName = "SparkSplash";

    [MenuItem("Tools/Store Room/Add Breaker Sparks")]
    private static void Setup()
    {
        ElectricDevice device = null;
        if (Selection.activeGameObject != null) device = Selection.activeGameObject.GetComponentInParent<ElectricDevice>();
        if (device == null) device = Object.FindAnyObjectByType<ElectricDevice>(FindObjectsInactive.Include);
        if (device == null)
        {
            EditorUtility.DisplayDialog("Add Breaker Sparks", "No ElectricDevice found. Open the StoreRoom scene and select the power switch.", "OK");
            return;
        }

        Material mat = GetOrCreateMaterial();

        // ---------- main sparks ----------
        Transform sparksT = device.transform.Find(SparksName);
        bool created = sparksT == null;
        if (created)
        {
            GameObject go = new GameObject(SparksName);
            Undo.RegisterCreatedObjectUndo(go, "Add Breaker Sparks");
            sparksT = go.transform;
            sparksT.SetParent(device.transform, false);
            PlaceAtFront(sparksT, device);
        }

        ParticleSystem sparks = GetOrAdd<ParticleSystem>(sparksT.gameObject);
        Undo.RecordObject(sparks, "Setup Breaker Sparks");
        SetupSparks(sparks, mat);

        // ---------- sub emitter: tiny sparks where a spark hits something ----------
        Transform splashT = sparksT.Find(SplashName);
        if (splashT == null)
        {
            GameObject go = new GameObject(SplashName);
            Undo.RegisterCreatedObjectUndo(go, "Add Spark Splash");
            splashT = go.transform;
            splashT.SetParent(sparksT, false);
        }
        ParticleSystem splash = GetOrAdd<ParticleSystem>(splashT.gameObject);
        Undo.RecordObject(splash, "Setup Spark Splash");
        SetupSplash(splash, mat);

        ParticleSystem.SubEmittersModule subs = sparks.subEmitters;
        subs.enabled = true;
        for (int i = subs.subEmittersCount - 1; i >= 0; i--) subs.RemoveSubEmitter(i);
        subs.AddSubEmitter(splash, ParticleSystemSubEmitterType.Collision,
                           ParticleSystemSubEmitterProperties.InheritColor, 0.7f);

        // ---------- script ----------
        GetOrAdd<BreakerSparks>(sparksT.gameObject);

        EditorUtility.SetDirty(sparks);
        EditorUtility.SetDirty(splash);
        EditorSceneManager.MarkSceneDirty(device.gameObject.scene);
        Selection.activeGameObject = sparksT.gameObject;

        Debug.Log("[BreakerSparks] " + (created ? "added to " : "updated on ") + device.name
            + ". Move / rotate '" + SparksName + "' to where the sparks should come out (blue Z arrow = spark direction).", sparksT);
    }

    private static void SetupSparks(ParticleSystem ps, Material mat)
    {
        ParticleSystem.MainModule main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.75f), new Color(1f, 0.75f, 0.3f));
        main.gravityModifier = 1.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;     // every spark comes from BreakerSparks.Emit
        emission.SetBursts(new ParticleSystem.Burst[0]);

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 40f;
        shape.radius = 0.03f;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(SparkGradient());

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

        ParticleSystem.CollisionModule collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.quality = ParticleSystemCollisionQuality.Medium;
        collision.bounce = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        collision.dampen = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
        collision.lifetimeLoss = 0.25f;
        collision.radiusScale = 0.5f;
        collision.collidesWith = Physics.AllLayers & ~(1 << LayerMask.NameToLayer("Ignore Raycast"));
        collision.sendCollisionMessages = false;

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.06f;
        r.lengthScale = 1.5f;
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private static void SetupSplash(ParticleSystem ps, Material mat)
    {
        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.3f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 2, 4) });

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.01f;
        shape.rotation = new Vector3(-90f, 0f, 0f);   // splash upwards off the floor

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(SparkGradient());

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.05f;
        r.lengthScale = 1.2f;
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // white-hot -> yellow -> orange -> faded out
    private static Gradient SparkGradient()
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 1f, 0.95f), 0f),
                new GradientColorKey(new Color(1f, 0.85f, 0.35f), 0.25f),
                new GradientColorKey(new Color(1f, 0.45f, 0.08f), 0.65f),
                new GradientColorKey(new Color(0.6f, 0.12f, 0.02f), 1f),
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 0.6f),
                new GradientAlphaKey(0f, 1f),
            });
        return g;
    }

    // middle of the switch, a little in front of it, pointing along its forward axis
    private static void PlaceAtFront(Transform t, ElectricDevice device)
    {
        Renderer[] renderers = device.GetComponentsInChildren<Renderer>();
        Vector3 center = device.transform.position;
        float depth = 0.1f;
        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            foreach (Renderer rr in renderers) b.Encapsulate(rr.bounds);
            center = b.center;
            depth = Vector3.Scale(b.extents, AbsDir(device.transform.forward)).magnitude;
        }

        t.position = center + device.transform.forward * depth;
        t.rotation = Quaternion.LookRotation(device.transform.forward, Vector3.up);
    }

    private static Vector3 AbsDir(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : Undo.AddComponent<T>(go);
    }

    // URP Particles/Unlit, transparent + additive, soft round texture
    private static Material GetOrCreateMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat != null) return mat;

        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/3DModels/Materials", "Particles");

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        mat = new Material(shader) { name = "BreakerSpark" };

        Texture2D tex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
        if (tex != null) mat.SetTexture("_BaseMap", tex);

        mat.SetColor("_BaseColor", new Color(2f, 1.6f, 1f, 1f));   // HDR: a bit brighter than white
        mat.SetFloat("_Surface", 1f);      // Transparent
        mat.SetFloat("_Blend", 2f);        // Additive
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        AssetDatabase.CreateAsset(mat, MaterialPath);
        AssetDatabase.SaveAssets();
        return mat;
    }
}
