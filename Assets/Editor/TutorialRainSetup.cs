using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Editor tool: Tools > Tutorial > Add Rain   (open the Tutorial scene, run it, then save the scene)
// Adds a top-level "Rain" object with:
// - Rain Particle System: drops fall from a flat box above the camera (the box follows the camera at runtime).
//     Color over Lifetime: invisible at birth -> pale blue -> fades at the end (no hard top edge).
//     Collision: World (Low quality, static colliders only), a drop dies the moment it hits something (Lifetime Loss 1).
//     Sub Emitters, both on Collision:
//       "RainSplash" - 2-4 tiny droplets thrown up and falling back (Color over Lifetime: white -> gone).
//       "RainRipple" - one flat ring on the ground that grows and fades (Color over Lifetime + Size over Lifetime).
// - RainController: plays the rain, follows the camera, ramps drizzle -> rain, gusts, SetIntensity().
// Materials / textures go to Assets/Materials/MainMenu3D/Atmosphere (same folder as the exhaust and ground fog).
// Safe to run again: it rebuilds the settings on the existing objects instead of making new ones.
public static class TutorialRainSetup
{
    private const string SceneName = "Tutorial";
    private const string RainName = "Rain";
    private const string SplashName = "RainSplash";
    private const string RippleName = "RainRipple";

    // ---- rain box ----
    // Performance: 24 m is enough around the camera (far drops are hard to see anyway).
    // Smaller area = fewer drops for the same density (see RainController.maxDropsPerSecond).
    private const float AreaSize = 24f;                        // metres, square around the camera
    private const float DropSpeedMin = 14f, DropSpeedMax = 18f;
    private const float DropLifetime = 1.6f;                   // long enough to fall ~25 m
    private const float DropWidthMin = 0.012f, DropWidthMax = 0.02f;
    private const float WindTilt = 6f;                         // degrees the rain leans (along +X)
    private static readonly Color DropColor = new Color(0.75f, 0.82f, 0.95f, 0.45f);

    [MenuItem("Tools/Tutorial/Add Rain")]
    private static void Setup()
    {
        if (EditorSceneManager.GetActiveScene().name != SceneName
            && !EditorUtility.DisplayDialog("Add Rain", "The open scene is not '" + SceneName + "'. Add rain here anyway?", "Add", "Cancel"))
            return;

        Material dropMat = MainMenuAtmosphereSetup.Particle("RainDrop",
            MainMenuAtmosphereSetup.MakeTexture("RainDrop", 32, DropAlpha), Color.white, false, 0.05f);
        Material splashMat = MainMenuAtmosphereSetup.Particle("RainSplash",
            MainMenuAtmosphereSetup.MakeTexture("RainSplashDot", 32, DotAlpha), Color.white, false, 0.02f);
        Material rippleMat = MainMenuAtmosphereSetup.Particle("RainRipple",
            MainMenuAtmosphereSetup.MakeTexture("RainRipple", 128, RingAlpha), Color.white, false, 0.02f);
        NoSoftParticles(rippleMat);   // the ring lies on the ground: soft particles would fade it to nothing

        // ---------- main rain ----------
        GameObject rainGo = GameObject.Find(RainName);
        bool created = rainGo == null;
        if (created)
        {
            rainGo = new GameObject(RainName);
            Undo.RegisterCreatedObjectUndo(rainGo, "Add Rain");
            Camera cam = Camera.main;
            rainGo.transform.position = (cam != null ? cam.transform.position : Vector3.zero) + Vector3.up * 12f;
        }
        rainGo.transform.rotation = Quaternion.identity;

        ParticleSystem rain = GetOrAdd<ParticleSystem>(rainGo);
        Undo.RecordObject(rain, "Setup Rain");
        SetupRain(rain, dropMat);

        ParticleSystem splash = GetOrAddChild(rainGo.transform, SplashName);
        Undo.RecordObject(splash, "Setup Rain Splash");
        SetupSplash(splash, splashMat);

        ParticleSystem ripple = GetOrAddChild(rainGo.transform, RippleName);
        Undo.RecordObject(ripple, "Setup Rain Ripple");
        SetupRipple(ripple, rippleMat);

        ParticleSystem.SubEmittersModule subs = rain.subEmitters;
        subs.enabled = true;
        for (int i = subs.subEmittersCount - 1; i >= 0; i--) subs.RemoveSubEmitter(i);
        // Performance: only some hits spawn a splash / ripple (still looks busy, far fewer particles)
        subs.AddSubEmitter(splash, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.15f);
        subs.AddSubEmitter(ripple, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.1f);

        GetOrAdd<RainController>(rainGo);

        EditorUtility.SetDirty(rain);
        EditorUtility.SetDirty(splash);
        EditorUtility.SetDirty(ripple);
        EditorSceneManager.MarkSceneDirty(rainGo.scene);
        Selection.activeGameObject = rainGo;

        Debug.Log("[Rain] " + (created ? "added" : "updated") + ". Press Play to see it (it follows the camera). Save the scene.", rainGo);
    }

    private static void SetupRain(ParticleSystem ps, Material mat)
    {
        ParticleSystem.MainModule main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.prewarm = false;
        main.playOnAwake = false;                 // RainController.Start plays it
        main.startLifetime = DropLifetime;
        main.startSpeed = new ParticleSystem.MinMaxCurve(DropSpeedMin, DropSpeedMax);
        main.startSize3D = false;
        main.startSize = new ParticleSystem.MinMaxCurve(DropWidthMin, DropWidthMax);   // width; the length comes from the speed
        main.startColor = DropColor;
        main.gravityModifier = 0.3f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // drops stay put while the box follows the camera
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 2500;                 // ~800/s * 1.6 s lifetime alive at once, with headroom

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;               // RainController sets it every frame
        emission.SetBursts(new ParticleSystem.Burst[0]);

        // flat box; the shape's +Z (emit direction) is turned to point down, leaning WindTilt degrees towards +X
        // (Euler (90 - tilt, 90, 0) * forward = (sin tilt, -cos tilt, 0))
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.position = Vector3.zero;
        shape.rotation = new Vector3(90f - WindTilt, 90f, 0f);
        shape.scale = new Vector3(AreaSize, AreaSize, 0.5f);
        shape.randomDirectionAmount = 0f;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, new Color(0.8f, 0.88f, 1f), 0.08f, 0.85f, 1f));

        ParticleSystem.CollisionModule collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        // Performance: Low quality uses a cached voxel grid instead of raycasting every drop.
        // Medium / Low only hit static colliders anyway, so dynamic colliders are off.
        collision.quality = ParticleSystemCollisionQuality.Low;
        collision.voxelSize = 0.5f;
        collision.maxCollisionShapes = 32;
        collision.enableDynamicColliders = false;
        collision.bounce = 0f;
        collision.dampen = 1f;
        collision.lifetimeLoss = 1f;              // a drop that hits something is gone (the sub emitters take over)
        collision.radiusScale = 0.1f;
        collision.collidesWith = Physics.AllLayers & ~LayerMask.GetMask("Ignore Raycast", "UI", "TransparentFX");
        collision.sendCollisionMessages = false;

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.045f;                 // ~0.7 m long streaks at full speed
        r.lengthScale = 1f;
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sortingFudge = 0f;
    }

    private static void SetupSplash(ParticleSystem ps, Material mat)
    {
        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.4f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.025f);
        main.startColor = new Color(0.85f, 0.9f, 1f, 0.7f);
        main.gravityModifier = 1.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1, 3) });

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 35f;
        shape.radius = 0.01f;
        shape.rotation = new Vector3(-90f, 0f, 0f);   // thrown upwards off the ground

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, new Color(0.7f, 0.8f, 0.95f), 0f, 0.4f, 1f));

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.04f;
        r.lengthScale = 1.5f;
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private static void SetupRipple(ParticleSystem ps, Material mat)
    {
        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.6f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.8f, 0.86f, 0.95f, 0.5f);
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

        // a tiny lift so the ring does not z-fight with the ground
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.0001f;
        shape.radiusThickness = 0f;
        shape.position = new Vector3(0f, 0.02f, 0f);
        shape.rotation = Vector3.zero;

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.15f, 0f, 2.5f), new Keyframe(1f, 1f, 0.3f, 0f)));   // grows fast, then slows

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, Color.white, 0f, 0.2f, 1f));

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;   // lies flat on the ground
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // alpha: 0 at birth -> 1 at fadeInEnd -> 1 until fadeOutStart -> 0 at end; colour from -> to
    private static Gradient Fade(Color from, Color to, float fadeInEnd, float fadeOutStart, float end)
    {
        Gradient g = new Gradient();
        GradientAlphaKey[] alpha = fadeInEnd > 0f
            ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeInEnd), new GradientAlphaKey(1f, fadeOutStart), new GradientAlphaKey(0f, end) }
            : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, fadeOutStart), new GradientAlphaKey(0f, end) };
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) }, alpha);
        return g;
    }

    // ---- textures (white, alpha only) ----

    // thin vertical streak: soft sides, brighter in the middle, fading at both ends
    private static float DropAlpha(float u, float v)
    {
        float across = 1f - Mathf.Abs(u - 0.5f) * 2f;
        float along = Mathf.Sin(v * Mathf.PI);
        return Mathf.Pow(across, 2f) * Mathf.Pow(along, 0.7f);
    }

    // soft round dot
    private static float DotAlpha(float u, float v)
    {
        float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
        return Mathf.Pow(Mathf.Clamp01(1f - d), 1.5f);
    }

    // thin ring
    private static float RingAlpha(float u, float v)
    {
        float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
        float ring = Mathf.Exp(-Mathf.Pow((d - 0.8f) / 0.07f, 2f));
        float inner = Mathf.Exp(-Mathf.Pow((d - 0.55f) / 0.05f, 2f)) * 0.35f;   // faint second ring
        return ring + inner;
    }

    private static void NoSoftParticles(Material mat)
    {
        if (mat.HasProperty("_SoftParticlesEnabled")) mat.SetFloat("_SoftParticlesEnabled", 0f);
        mat.DisableKeyword("_SOFTPARTICLES_ON");
        EditorUtility.SetDirty(mat);
    }

    private static ParticleSystem GetOrAddChild(Transform parent, string childName)
    {
        Transform t = parent.Find(childName);
        if (t == null)
        {
            GameObject go = new GameObject(childName);
            Undo.RegisterCreatedObjectUndo(go, "Add " + childName);
            t = go.transform;
            t.SetParent(parent, false);
        }
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        return GetOrAdd<ParticleSystem>(t.gameObject);
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : Undo.AddComponent<T>(go);
    }
}
