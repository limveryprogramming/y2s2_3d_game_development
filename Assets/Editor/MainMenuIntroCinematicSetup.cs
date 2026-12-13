using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// summary
// Editor tool: Tools > Main Menu > Setup Car Intro Cinematic
// Run it with the MainMenu scene open. It turns the car's Maya camera ("car cenematic cam.fbx") into a
// Cinemachine intro shot that plays when the menu opens, then blends back to the player:
//
//   - "CarIntroCam": an empty placed exactly like the car model (both FBX come from the same Maya scene,
//     so they line up), with the camera FBX under it. MenuIntroCinematic samples the FBX's clip on it.
//     The imported Camera component and Animator are switched off: only the Main Camera renders.
//   - "IntroVcam": a CinemachineCamera that moves along Maya's camera path (Hard Lock To Target) and
//     always aims at the car ("CarLookTarget" riding on the moving car body, Hard Look At), so the car
//     stays in the middle of the shot until the intro ends. Maya's field of view, priority above every
//     other CinemachineCamera in the scene.
//   - CinemachineBrain on the Main Camera (added if missing), Default Blend = Ease In Out 1.5s.
//   - "MenuIntro": MenuIntroCinematic with every reference filled in (player, MenuInteractor, explore panel).
//
//   - "Car (placeholder)" is replaced by the real car: its SETTINGS / QUIT words, collider and Car FX
//     move onto the car's moving body ("CarMenu"); the words fade in only after the intro.
//
// Safe to run again: it deletes what it built before and builds it again.
// Undo: Ctrl+Z right after running it, or just don't save the scene.
public static class MainMenuIntroCinematicSetup
{
    private const string SceneName = "Tutorial";   // the 3D parking lot menu (was MainMenu)
    private const string CameraFbxPath = "Assets/3DModels/Car/car cenematic cam.fbx";
    private const string CarFbxPath = "Assets/3DModels/Car/car cenematic.fbx";

    private const string CamRootName = "CarIntroCam";
    private const string VcamName = "IntroVcam";
    private const string IntroName = "MenuIntro";

    private const float BlendSeconds = 1.5f;

    [MenuItem("Tools/Main Menu/Setup Car Intro Cinematic")]
    private static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Car Intro", "Stop Play mode first.", "OK");
            return;
        }
        if (EditorSceneManager.GetActiveScene().name != SceneName)
        {
            EditorUtility.DisplayDialog("Car Intro", "Open the Tutorial scene (the 3D lot) first.", "OK");
            return;
        }

        var camModel = AssetDatabase.LoadAssetAtPath<GameObject>(CameraFbxPath);
        AnimationClip clip = LoadClip(CameraFbxPath);
        if (camModel == null || clip == null)
        {
            EditorUtility.DisplayDialog("Car Intro", "No model or animation clip found in " + CameraFbxPath, "OK");
            return;
        }
        if (camModel.GetComponentInChildren<Camera>(true) == null)
        {
            EditorUtility.DisplayDialog("Car Intro",
                "The camera FBX has no Camera. Turn ON Import Cameras in its Model import settings, Apply, and run this again.", "OK");
            return;
        }

        Camera mainCam = FindMainCamera();
        if (mainCam == null)
        {
            EditorUtility.DisplayDialog("Car Intro", "No Main Camera (tag MainCamera) in this scene.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Setup Car Intro Cinematic");
        int undoGroup = Undo.GetCurrentGroup();

        RemoveOldBuild();

        // ---- animated camera, placed like the car ----
        // an empty placed like the car, the FBX under it at zero: the clip then moves the camera relative to the car
        var camRoot = new GameObject(CamRootName);
        Undo.RegisterCreatedObjectUndo(camRoot, "Create intro camera");
        var camFbx = (GameObject)PrefabUtility.InstantiatePrefab(camModel, EditorSceneManager.GetActiveScene());
        Undo.RegisterCreatedObjectUndo(camFbx, "Create intro camera FBX");
        camFbx.transform.SetParent(camRoot.transform, false);

        Transform car = FindCar();
        if (car != null)
        {
            camRoot.transform.SetParent(car.parent, false);
            camRoot.transform.SetLocalPositionAndRotation(car.localPosition, car.localRotation);
            camRoot.transform.localScale = car.localScale;
        }
        else
        {
            Debug.LogWarning("Car Intro: no \"car cenematic\" model in the scene, the camera is placed at the origin. " +
                             "Move CarIntroCam to where the car is (same position / rotation / scale).");
        }

        Camera mayaCam = camFbx.GetComponentInChildren<Camera>(true);
        Transform camNode = mayaCam.transform;
        float fov = mayaCam.fieldOfView;
        float far = mayaCam.farClipPlane;
        Undo.RecordObject(mayaCam, "Disable Maya camera");
        mayaCam.enabled = false;   // only the Main Camera renders
        foreach (AudioListener listener in camFbx.GetComponentsInChildren<AudioListener>(true))
        {
            Undo.RecordObject(listener, "Disable listener");
            listener.enabled = false;
        }

        PrefabUtility.RecordPrefabInstancePropertyModifications(mayaCam);

        // MenuIntroCinematic samples the clip itself; an Animator on the animated node would overwrite
        // the car placement with Maya's world position
        foreach (Animator animator in camFbx.GetComponentsInChildren<Animator>(true))
        {
            Undo.RecordObject(animator, "Disable FBX animator");
            animator.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        }

        // first frame of the move, so the scene view shows where the shot starts
        clip.SampleAnimation(camFbx, 0f);

        // ---- Cinemachine camera that sticks to the animated node ----
        int topPriority = Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include)
            .Select(c => c.Priority.Value).DefaultIfEmpty(0).Max();

        var vcamGo = new GameObject(VcamName);
        Undo.RegisterCreatedObjectUndo(vcamGo, "Create intro vcam");
        vcamGo.transform.SetPositionAndRotation(camNode.position, camNode.rotation);
        var vcam = vcamGo.AddComponent<CinemachineCamera>();
        vcam.Follow = camNode;
        vcam.Priority = topPriority + 10;
        LensSettings lens = vcam.Lens;
        lens.FieldOfView = fov;
        lens.NearClipPlane = 0.05f;
        lens.FarClipPlane = Mathf.Max(far, mainCam.farClipPlane);
        vcam.Lens = lens;
        vcamGo.AddComponent<CinemachineHardLockToTarget>();   // position: Maya's camera path
        // rotation is set below: locked on the car when there is one, else Maya's rotation
        vcam.enabled = false;   // MenuIntroCinematic turns it on when the intro plays

        // ---- brain on the Main Camera ----
        var brain = mainCam.GetComponent<CinemachineBrain>();
        if (brain == null) brain = Undo.AddComponent<CinemachineBrain>(mainCam.gameObject);
        Undo.RecordObject(brain, "Set brain blend");
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, BlendSeconds);

        // ---- the intro script ----
        var introGo = new GameObject(IntroName);
        Undo.RegisterCreatedObjectUndo(introGo, "Create menu intro");
        var intro = introGo.AddComponent<MenuIntroCinematic>();

        MainMenu menu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
        MenuInteractor interactor = Object.FindAnyObjectByType<MenuInteractor>(FindObjectsInactive.Include);
        PlayerController player = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
        GameObject explorePanel = null;
        if (menu != null)
            explorePanel = new SerializedObject(menu).FindProperty("explorePanel").objectReferenceValue as GameObject;

        var so = new SerializedObject(intro);
        so.FindProperty("introVcam").objectReferenceValue = vcam;
        so.FindProperty("cameraNode").objectReferenceValue = camFbx.transform;   // the clip's paths start here
        so.FindProperty("cameraClip").objectReferenceValue = clip;
        so.FindProperty("fallbackSeconds").floatValue = clip.length;
        so.FindProperty("allowSkip").boolValue = false;   // the shot always plays to the end

        // the car drives with its own clip, in step with the camera
        SerializedProperty also = so.FindProperty("alsoAnimate");
        also.arraySize = 0;
        AnimationClip carClip = LoadClip(CarFbxPath);
        string carReport = "car: not found";
        if (car != null && carClip != null)
        {
            carClip = PrepareForSampling(car.gameObject, carClip);   // may be a copy using the scene's node names
            also.arraySize = 1;
            SerializedProperty item = also.GetArrayElementAtIndex(0);
            item.FindPropertyRelative("root").objectReferenceValue = car;
            item.FindPropertyRelative("clip").objectReferenceValue = carClip;
            carReport = "car clip \"" + carClip.name + "\" (" + carClip.length.ToString("F1") + "s) on \"" + car.name + "\""
                + ", " + MoveCarMenuToModel(car, carClip, player);
        }
        else if (car != null)
        {
            carReport = "car: no animation clip in " + CarFbxPath;
        }

        // the shot stays locked on the car the whole intro: aim at a point riding on the moving car body
        if (car != null)
        {
            Transform body = carClip != null ? FindMovingBody(car, carClip) : car;
            Transform oldTarget = FindChildRecursive(car, LookTargetName);
            if (oldTarget != null) Undo.DestroyObjectImmediate(oldTarget.gameObject);

            var look = new GameObject(LookTargetName);
            Undo.RegisterCreatedObjectUndo(look, "Create car look target");
            look.transform.SetParent(body, false);
            look.transform.position = SolidBoundsWorldCenter(body);
            vcam.LookAt = look.transform;
            vcamGo.AddComponent<CinemachineHardLookAt>();
            carReport += ", camera locked on \"" + body.name + "\"";
        }
        else
        {
            vcamGo.AddComponent<CinemachineRotateWithFollowTarget>();
        }
        so.FindProperty("player").objectReferenceValue = player;
        so.FindProperty("menuInteractor").objectReferenceValue = interactor;
        // menu words fade in only after the intro (the fly-through passes close to them)
        MenuStation[] stations = Object.FindObjectsByType<MenuStation>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        SerializedProperty pause = so.FindProperty("pauseDuringIntro");
        pause.arraySize = stations.Length;
        for (int i = 0; i < stations.Length; i++) pause.GetArrayElementAtIndex(i).objectReferenceValue = stations[i];

        SerializedProperty hide = so.FindProperty("hideDuringIntro");
        hide.arraySize = explorePanel != null ? 1 : 0;
        if (explorePanel != null) hide.GetArrayElementAtIndex(0).objectReferenceValue = explorePanel;
        so.ApplyModifiedPropertiesWithoutUndo();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = introGo;

        Debug.Log("Car Intro set up: \"" + clip.name + "\" (" + clip.length.ToString("F1") + "s) on node \"" + camNode.name
            + "\", FOV " + fov.ToString("F1") + ", " + carReport + ", IntroVcam priority " + vcam.Priority.Value
            + (player == null ? " | WARNING: no PlayerController found" : "")
            + (interactor == null ? " | WARNING: no MenuInteractor found" : "")
            + (explorePanel == null ? " | WARNING: MainMenu has no Explore Panel, the crosshair stays on" : "")
            + ". Press Play to watch it, then save the scene.", introGo);
    }

    private static void RemoveOldBuild()
    {
        foreach (string name in new[] { CamRootName, VcamName, IntroName })
        {
            GameObject old;
            while ((old = GameObject.Find(name)) != null) Undo.DestroyObjectImmediate(old);
        }

        // a copy of the camera FBX dragged in by hand would render as a second camera
        Transform manual;
        while ((manual = FindModelInstance(CameraFbxPath)) != null)
        {
            Debug.Log("Car Intro: removed \"" + manual.name + "\" (the camera FBX dragged in by hand), CarIntroCam replaces it.");
            Undo.DestroyObjectImmediate(manual.gameObject);
        }
    }

    // ---------- the placeholder's job goes to the real car ----------

    private const string PlaceholderName = "Car (placeholder)";
    private const string CarMenuName = "CarMenu";
    private const string LookTargetName = "CarLookTarget";
    private const string FxMountName = "Car FX Mount";

    // the car's front in world space (flat): the way it drives in, else its longest side
    private static Vector3 CarForward(Transform body, Vector3 travel)
    {
        travel.y = 0f;
        if (travel.magnitude > 0.5f) return travel.normalized;

        Bounds wb = new Bounds(body.position, Vector3.zero);
        foreach (Renderer r in body.GetComponentsInChildren<Renderer>()) wb.Encapsulate(r.bounds);
        return wb.size.x > wb.size.z ? Vector3.right : Vector3.forward;
    }

    // centre of the car (without the flat shadow plane), in world space
    private static Vector3 SolidBoundsWorldCenter(Transform frame)
    {
        Bounds b = SolidBoundsMetres(frame);
        Vector3 s = frame.lossyScale;
        return frame.TransformPoint(new Vector3(b.center.x / s.x, b.center.y / s.y, b.center.z / s.z));
    }

    // "Car (placeholder)" carried the SETTINGS / QUIT words (MenuStation), a collider and "Car FX"
    // (headlights, tail lights, exhaust). They move to the real car, measured where it parks (last frame):
    //   - "CarMenu" under the car's moving body: MenuStation + BoxCollider round the car + the words on the
    //     side facing the player. It rides along with the body, so it is always on the car.
    //   - "Car FX" rebuilt on the moving body (Tools > Main Menu > Atmosphere > Car Exhaust + Lights).
    //   - the placeholder is deleted.
    private static string MoveCarMenuToModel(Transform car, AnimationClip carClip, PlayerController player)
    {
        // where the body starts and where it parks (the same pose the intro ends on)
        Transform body = FindMovingBody(car, carClip);
        carClip.SampleAnimation(car.gameObject, 0f);
        Vector3 startPos = body.position;
        carClip.SampleAnimation(car.gameObject, carClip.length);
        Vector3 travel = body.position - startPos;
        GameObject placeholder = FindByName(PlaceholderName);
        Transform oldMenu = FindChildRecursive(car, CarMenuName);

        MenuStation source = placeholder != null ? placeholder.GetComponent<MenuStation>() : null;
        if (source == null && oldMenu != null) source = oldMenu.GetComponent<MenuStation>();
        MenuOption[] options = new MenuOption[0];
        if (source != null)
        {
            SerializedProperty list = new SerializedObject(source).FindProperty("options");
            options = Enumerable.Range(0, list.arraySize)
                .Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue as MenuOption)
                .Where(o => o != null).ToArray();
        }

        // measure in the car root's axes (upright, placed in the scene), in metres
        Bounds b = SolidBoundsMetres(car);
        var menu = new GameObject(CarMenuName);
        Undo.RegisterCreatedObjectUndo(menu, "Create car menu");
        menu.transform.SetParent(car, false);
        Vector3 ls = car.lossyScale;
        menu.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);   // children work in metres
        menu.transform.localPosition = Vector3.Scale(b.center, new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z));

        var col = menu.AddComponent<BoxCollider>();   // the player bumps into the car, like the box before
        col.size = b.size;

        // the words on the long side (or the end) that faces the player
        Vector3 half = b.extents;
        Vector3 toPlayer = player != null ? menu.transform.InverseTransformPoint(player.transform.position) : Vector3.right;
        bool sideX = Mathf.Abs(toPlayer.x) / Mathf.Max(half.x, 0.01f) >= Mathf.Abs(toPlayer.z) / Mathf.Max(half.z, 0.01f);
        Vector3 normal = sideX ? new Vector3(Mathf.Sign(toPlayer.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(toPlayer.z));
        float faceLength = sideX ? b.size.z : b.size.x;
        float spacing = Mathf.Min(1f, faceLength * 0.25f);
        float faceDist = (sideX ? half.x : half.z) + 0.03f;
        float wordY = -half.y + Mathf.Min(1f, b.size.y * 0.65f);

        for (int i = 0; i < options.Length; i++)
        {
            Transform word = options[i].transform;
            Undo.SetTransformParent(word, menu.transform, "Move menu word");
            float offset = options.Length == 1 ? 0f : Mathf.Lerp(spacing, -spacing, i / (float)(options.Length - 1));
            // reading order: the first word on the reader's left (the reader looks along -normal)
            Vector3 readerLeft = Vector3.Cross(Vector3.up, -normal) * -1f;
            word.localPosition = normal * faceDist + Vector3.up * wordY + readerLeft * offset;
            word.localRotation = Quaternion.LookRotation(-normal, Vector3.up);   // TMP is read looking along its +Z
            word.localScale = Vector3.one;
        }

        var station = menu.AddComponent<MenuStation>();
        var so = new SerializedObject(station);
        SerializedProperty opts = so.FindProperty("options");
        opts.arraySize = options.Length;
        for (int i = 0; i < options.Length; i++) opts.GetArrayElementAtIndex(i).objectReferenceValue = options[i];
        so.FindProperty("showDistance").floatValue = Mathf.Max(4f, Mathf.Max(half.x, half.z) + 2.5f);
        so.ApplyModifiedPropertiesWithoutUndo();

        // ride along with the moving body (world pose kept)
        Undo.SetTransformParent(menu.transform, body, "Attach car menu");

        if (oldMenu != null) Undo.DestroyObjectImmediate(oldMenu.gameObject);
        if (placeholder != null) Undo.DestroyObjectImmediate(placeholder);

        // headlights / tail lights / exhaust on the moving body. The body's own axes come from Maya (Z-up,
        // e.g. rotated -90 on X), so the lights are built on an upright mount whose +Z is the car's front
        // (the way it drives in), then the mount rides on the body.
        Transform oldFx = FindChildRecursive(car, "Car FX");
        if (oldFx != null) Undo.DestroyObjectImmediate(oldFx.gameObject);
        Transform oldMount = FindChildRecursive(car, FxMountName);
        if (oldMount != null) Undo.DestroyObjectImmediate(oldMount.gameObject);

        var mount = new GameObject(FxMountName);
        Undo.RegisterCreatedObjectUndo(mount, "Create car FX mount");
        mount.transform.SetPositionAndRotation(SolidBoundsWorldCenter(body), Quaternion.LookRotation(CarForward(body, travel), Vector3.up));
        MainMenuAtmosphereSetup.BuildCarFx(mount, body);
        Undo.SetTransformParent(mount.transform, body, "Attach car FX");

        return options.Length + " menu word(s) + Car FX moved onto \"" + body.name + "\""
            + (placeholder != null ? ", placeholder deleted" : "");
    }

    // the car body: the node tagged "Car" (e.g. Object006 renamed "Car"), otherwise the animated node
    // that carries most of the car
    private static Transform FindMovingBody(Transform car, AnimationClip clip)
    {
        foreach (Transform t in car.GetComponentsInChildren<Transform>(true))
        {
            if (t != car && t.CompareTag("Car")) return t;
        }

        Transform best = car;
        float bestVolume = -1f;
        foreach (string path in AnimationUtility.GetCurveBindings(clip).Select(x => x.path).Distinct())
        {
            Transform t = path.Length == 0 ? car : car.Find(path);
            if (t == null) continue;
            Bounds bb = SolidBoundsMetres(t);
            float volume = bb.size.x * bb.size.y * bb.size.z;
            if (volume > bestVolume) { bestVolume = volume; best = t; }
        }
        return best;
    }

    // like MainMenuAtmosphereSetup.LocalBoundsMetres, in the axes of "frame", but flat meshes
    // (the shadow plane under the car) and the car's own lights / words do not count
    private static Bounds SolidBoundsMetres(Transform frame)
    {
        Vector3 s = frame.lossyScale;
        bool any = false;
        var b = new Bounds();
        foreach (Renderer r in frame.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r.GetComponentInParent<MenuOption>() != null) continue;
            if (r.transform.name == "Lens" || r.transform.name == "Beam") continue;
            Bounds wb = r.bounds;
            if (Mathf.Min(wb.size.x, wb.size.y, wb.size.z) < 0.02f) continue;   // a flat plane
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? wb.min.x : wb.max.x,
                                             (i & 2) == 0 ? wb.min.y : wb.max.y,
                                             (i & 4) == 0 ? wb.min.z : wb.max.z);
                Vector3 p = Vector3.Scale(frame.InverseTransformPoint(corner), s);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        if (!any) b = new Bounds(Vector3.zero, new Vector3(2f, 1.5f, 4.4f));
        return b;
    }

    private static GameObject FindByName(string name)
    {
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name == name && t.gameObject.scene.IsValid()) return t.gameObject;
        }
        return null;
    }

    private static Transform FindChildRecursive(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t != root && t.name == name) return t;
        }
        return null;
    }

    private static AnimationClip LoadClip(string fbxPath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(fbxPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    private const string RemappedCarClipPath = "Assets/3DModels/Car/CarIntro_Car.anim";

    // MenuIntroCinematic samples the clip on this instance, so switch its Animator off (it would fight the
    // sampling). The clip finds its nodes by their Maya names (e.g. "Object006"); nodes renamed in the scene
    // (e.g. Object006 -> "Car") would not move. Instead of undoing the rename, a copy of the clip is saved
    // with the scene's names (CarIntro_Car.anim) and that copy is used. Rename again = run this tool again.
    private static AnimationClip PrepareForSampling(GameObject root, AnimationClip clip)
    {
        foreach (Animator animator in root.GetComponentsInChildren<Animator>(true))
        {
            Undo.RecordObject(animator, "Disable FBX animator");
            animator.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        }

        Transform[] nodes = root.GetComponentsInChildren<Transform>(true);
        var remap = new System.Collections.Generic.Dictionary<string, string>();
        foreach (string path in AnimationUtility.GetCurveBindings(clip).Select(b => b.path).Distinct())
        {
            if (path.Length == 0 || root.transform.Find(path) != null) continue;

            // the node is still there under another name: its source object in the FBX has the clip's path
            Transform node = nodes.FirstOrDefault(t =>
            {
                if (t == root.transform) return false;
                Transform source = PrefabUtility.GetCorrespondingObjectFromSource(t);
                return source != null && AnimationUtility.CalculateTransformPath(source, source.root) == path;
            });
            // unpacked (no link to the FBX any more): same place in the hierarchy as in the FBX
            if (node == null) node = FindBySiblingPath(root.transform, CarFbxPath, path);
            if (node != null) remap[path] = AnimationUtility.CalculateTransformPath(node, root.transform);
            else Debug.LogWarning("Car Intro: the clip \"" + clip.name + "\" animates \"" + path + "\", which is not under \"" + root.name + "\".", root);
        }

        AssetDatabase.DeleteAsset(RemappedCarClipPath);
        if (remap.Count == 0) return clip;

        var copy = new AnimationClip { name = "CarIntro_Car", frameRate = clip.frameRate };
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            EditorCurveBinding nb = b;
            if (remap.TryGetValue(b.path, out string newPath)) nb.path = newPath;
            AnimationUtility.SetEditorCurve(copy, nb, AnimationUtility.GetEditorCurve(clip, b));
        }
        foreach (EditorCurveBinding b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
        {
            EditorCurveBinding nb = b;
            if (remap.TryGetValue(b.path, out string newPath)) nb.path = newPath;
            AnimationUtility.SetObjectReferenceCurve(copy, nb, AnimationUtility.GetObjectReferenceCurve(clip, b));
        }
        AssetDatabase.CreateAsset(copy, RemappedCarClipPath);
        AssetDatabase.SaveAssets();

        Debug.Log("Car Intro: renamed node(s) " + string.Join(", ", remap.Select(kv => "\"" + kv.Key + "\" -> \"" + kv.Value + "\""))
            + ", the car clip is copied to " + RemappedCarClipPath + " with these names.", root);
        return copy;
    }

    // the car model in the scene: an instance of the car FBX, or (unpacked) an object called like it,
    // or the parent of the object tagged "Car"
    private static Transform FindCar()
    {
        Transform car = FindModelInstance(CarFbxPath);
        if (car != null) return car;

        string modelName = System.IO.Path.GetFileNameWithoutExtension(CarFbxPath);
        GameObject byName = FindByName(modelName);
        if (byName != null) return byName.transform;

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.CompareTag("Car") && t.parent != null && t.gameObject.scene.IsValid()) return t.parent;
        }
        return null;
    }

    // the node at "path" in the FBX, found in an unpacked copy by child index (names may differ)
    private static Transform FindBySiblingPath(Transform root, string fbxPath, string path)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        Transform node = model != null ? model.transform.Find(path) : null;
        if (node == null) return null;

        var indices = new System.Collections.Generic.List<int>();
        for (Transform t = node; t != model.transform; t = t.parent) indices.Insert(0, t.GetSiblingIndex());

        Transform current = root;
        foreach (int i in indices)
        {
            if (i >= current.childCount) return null;
            current = current.GetChild(i);
        }
        return current;
    }

    // the root of the first scene instance of the given model asset
    private static Transform FindModelInstance(string assetPath)
    {
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == assetPath) return t;
        }
        return null;
    }

    private static Camera FindMainCamera()
    {
        if (Camera.main != null) return Camera.main;
        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.CompareTag("MainCamera")) return c;
        }
        return null;
    }
}
