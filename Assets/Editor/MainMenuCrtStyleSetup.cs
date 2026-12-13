using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// summary
// Tools > Main Menu > Apply CRT Menu Style   (safe to run again)
//
// Turns the MainMenu scene into an old green security-monitor screen:
//   1. CrtOverlayCanvas: scanlines, green tint, vignette, rolling band and glitch streaks over every menu panel
//      (CrtScreenOverlay builds them when the scene plays).
//   2. Every text-only button (New Game, Continue, Settings, Back, Yes / No...) loses its white box and becomes
//      glowing pale green text with a square next to the selected one (CrtMenuButton). The texts are not changed.
//      The main buttons stand bottom-left, like a menu list.
//   3. Panels (save slots, quit, recipe, settings) become dark green boxes with a thin green border.
//   4. KeyKey (idle monke model, idle animation) stands on the right of the screen, lit by a flickering spotlight.
//   5. Settings: the two sliders get a label on their left ("Background Sound" / "Sound Effects") and a percent
//      on their right (SettingsMenu updates it).
//   6. AudioManager: menu music = Sound/Background/backgroundMusic, click = Sound/action/clickUI.
// KeyKey's place is set by the constants below: change them and run the tool again.
public static class MainMenuCrtStyleSetup
{
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string IdleModelPath = "Assets/3DModels/Animatronic/monke/idle monke.fbx";
    private const string MonkeMaterialPath = "Assets/3DModels/Animatronic/monke/monke.mat";
    private const string MenuIdleControllerPath = "Assets/Animation/KeyKey/KeyKeyMenuIdle.controller";
    private const string GlowMaterialPath = "Assets/Text/grinched/Grinched SDF - CRT Glow.mat";
    private const string ShadeSpritePath = "Assets/Materials/UI/MenuLeftShade.png";
    private const string MenuMusicPath = "Assets/Sound/Background/backgroundMusic.mp3";
    private const string ClickPath = "Assets/Sound/action/clickUI.mp3";

    // KeyKey on screen
    private const float KeyKeyDistance = 3.2f;                // metres in front of the camera
    private const float KeyKeyHeight = 2.3f;                  // model height in metres
    private const float KeyKeyScreenX = 0.72f;                // 0 = left edge, 1 = right edge
    private const float KeyKeyTopScreenY = 0.93f;             // where the top of the head sits (0 bottom, 1 top)
    private const float KeyKeyLookScreenX = 0.3f;             // KeyKey turns a little toward this side of the screen

    // colours
    private static readonly Color TextColor = new Color(0.72f, 0.82f, 0.48f, 1f);
    private static readonly Color GlowColor = new Color(0.62f, 0.85f, 0.18f, 0.55f);
    private static readonly Color ScreenColor = new Color(0.012f, 0.02f, 0.006f, 1f);
    private static readonly Color PanelColor = new Color(0.02f, 0.035f, 0.01f, 0.9f);
    private static readonly Color SlotColor = new Color(0.05f, 0.08f, 0.025f, 0.92f);
    private static readonly Color BorderColor = new Color(0.55f, 0.72f, 0.2f, 0.55f);
    private static readonly Color SliderTrackColor = new Color(0.1f, 0.15f, 0.04f, 1f);
    private static readonly Color SliderFillColor = new Color(0.62f, 0.78f, 0.3f, 1f);
    private static readonly Color SliderHandleColor = new Color(0.94f, 1f, 0.72f, 1f);
    private static readonly Color SpotColor = new Color(0.9f, 1f, 0.78f, 1f);

    [MenuItem("Tools/Main Menu/Apply CRT Menu Style")]
    private static void Apply()
    {
        const string title = "Apply CRT Menu Style";
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(title, "Stop Play mode first.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != MenuScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
        }

        var report = new List<string>();
        GameObject menuCanvas = FindRoot(scene, "MainMenuCanvas");
        GameObject settingsCanvas = FindRoot(scene, "SettingsMenuCanvas");
        if (menuCanvas == null)
        {
            EditorUtility.DisplayDialog(title, "No MainMenuCanvas in the MainMenu scene.", "OK");
            return;
        }

        Material glow = GlowMaterial(report);
        Sprite shade = ShadeSprite();

        StyleScreenBackground(menuCanvas, shade);
        StyleMainPanel(menuCanvas, report);
        foreach (GameObject canvas in new[] { menuCanvas, settingsCanvas })
        {
            if (canvas == null) continue;
            StylePanels(canvas);
            StyleButtons(canvas, glow, report);
            StyleTexts(canvas, glow);
        }
        if (settingsCanvas != null) StyleSettings(settingsCanvas, glow, report);
        else report.Add("WARNING: no SettingsMenuCanvas, settings not styled");

        BuildOverlayCanvas(scene);
        Camera cam = SetupCameraAndLighting(scene);
        if (cam != null) PlaceKeyKey(scene, cam, report);
        SetupAudio(scene, report);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("CRT menu style applied to MainMenu:\n- " + string.Join("\n- ", report));
    }

    // ---------------------------------------------------------------- screen

    private static void StyleScreenBackground(GameObject canvas, Sprite shade)
    {
        Transform bg = canvas.transform.Find("Background");
        if (bg == null) return;
        var rt = (RectTransform)bg;
        Stretch(rt);
        var img = bg.GetComponent<Image>();
        if (img == null) return;
        // dark on the left (behind the buttons), see-through on the right (KeyKey)
        img.sprite = shade;
        img.type = Image.Type.Simple;
        img.color = ScreenColor;
        img.raycastTarget = true;
    }

    private static void BuildOverlayCanvas(Scene scene)
    {
        GameObject old = FindRoot(scene, "CrtOverlayCanvas");
        if (old != null) Object.DestroyImmediate(old);

        var go = new GameObject("CrtOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.layer = LayerMask.NameToLayer("UI");
        SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;                       // over the menu and the settings canvas
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var overlay = new GameObject("CrtOverlay", typeof(RectTransform), typeof(CrtScreenOverlay));
        overlay.layer = go.layer;
        var rt = (RectTransform)overlay.transform;
        rt.SetParent(go.transform, false);
        Stretch(rt);
    }

    private static Camera SetupCameraAndLighting(Scene scene)
    {
        GameObject camGo = FindRoot(scene, "Main Camera");
        Camera cam = camGo != null ? camGo.GetComponent<Camera>() : null;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ScreenColor;
        }

        GameObject sun = FindRoot(scene, "Directional Light");
        if (sun != null && sun.TryGetComponent(out Light l)) l.intensity = 0.05f;   // only the spotlight shows KeyKey

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.035f, 0.045f, 0.025f);
        RenderSettings.fog = false;
        return cam;
    }

    // ---------------------------------------------------------------- main panel

    private static void StyleMainPanel(GameObject canvas, List<string> report)
    {
        Transform panel = canvas.transform.Find("MainPanel");
        if (panel == null)
        {
            report.Add("WARNING: no MainPanel");
            return;
        }

        // a list in the lower-left corner
        var rt = (RectTransform)panel;
        rt.anchorMin = new Vector2(0.06f, 0.07f);
        rt.anchorMax = new Vector2(0.5f, 0.62f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.pivot = new Vector2(0f, 0f);

        var layout = panel.GetComponent<VerticalLayoutGroup>();
        if (layout != null)
        {
            layout.childAlignment = TextAnchor.LowerLeft;
            layout.spacing = 6f;
            layout.padding = new RectOffset(60, 0, 0, 0);   // room for the square
        }

        bool first = true;
        foreach (Transform child in panel)
        {
            if (child.GetComponent<Button>() == null) continue;
            ((RectTransform)child).sizeDelta = new Vector2(620f, 92f);
            TMP_Text label = child.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                Stretch(label.rectTransform);
                label.fontSize = 58f;
                label.horizontalAlignment = HorizontalAlignmentOptions.Left;
                label.verticalAlignment = VerticalAlignmentOptions.Middle;
                label.characterSpacing = 6f;
            }
            var crt = GetOrAdd<CrtMenuButton>(child.gameObject);
            var so = new SerializedObject(crt);
            so.FindProperty("selectOnEnable").boolValue = first;
            so.ApplyModifiedPropertiesWithoutUndo();
            first = false;
        }
        report.Add("MainPanel: buttons are a glowing text list, bottom-left");
    }

    // ---------------------------------------------------------------- panels, buttons, texts

    private static void StylePanels(GameObject canvas)
    {
        foreach (string path in new[] { "SaveSlotPanel", "QuitConfirmPanel", "RecipePanel", "SaveSlotPanel/ConfirmDialog/Box", "Menu" })
        {
            Transform t = canvas.transform.Find(path);
            if (t == null || !t.TryGetComponent(out Image img)) continue;
            img.color = PanelColor;
            if (path.EndsWith("Box") || path == "Menu" || path == "QuitConfirmPanel") Border(t.gameObject);
        }

        Transform dialog = canvas.transform.Find("SaveSlotPanel/ConfirmDialog");
        if (dialog != null && dialog.TryGetComponent(out Image dim)) dim.color = new Color(0f, 0f, 0f, 0.7f);

        // the settings canvas's own full-screen background: let KeyKey show through dimly
        if (canvas.GetComponentInChildren<SettingsMenu>(true) != null)
        {
            Transform bg = canvas.transform.Find("Background");
            if (bg != null && bg.TryGetComponent(out Image bgImg)) bgImg.color = new Color(0f, 0.01f, 0f, 0.6f);
        }

        // save slots: dark boxes with a border (they keep their own layout)
        foreach (SaveSlotUI slot in canvas.GetComponentsInChildren<SaveSlotUI>(true))
        {
            if (slot.TryGetComponent(out Image img)) img.color = SlotColor;
            if (slot.TryGetComponent(out Button b)) b.colors = CrtColors(b.colors);
            Border(slot.gameObject);
        }
    }

    private static void StyleButtons(GameObject canvas, Material glow, List<string> report)
    {
        int count = 0;
        foreach (Button b in canvas.GetComponentsInChildren<Button>(true))
        {
            if (b.GetComponent<SaveSlotUI>() != null || UnderNightTransition(b.transform)) continue;
            TMP_Text[] texts = b.GetComponentsInChildren<TMP_Text>(true);
            if (texts.Length != 1) continue;                      // only plain text buttons
            TMP_Text label = texts[0];

            if (b.TryGetComponent(out Image img))
            {
                img.color = new Color(0f, 0f, 0f, 0f);            // invisible, still catches clicks
                img.raycastTarget = true;
            }
            b.transition = Selectable.Transition.None;

            label.color = TextColor;
            if (glow != null) label.fontSharedMaterial = glow;
            if (label.fontSize < 34f) label.fontSize = 36f;

            // the square, a child of the label so it follows the text
            Transform sq = label.transform.Find("Selector");
            if (sq == null)
            {
                var go = new GameObject("Selector", typeof(RectTransform), typeof(Image));
                go.layer = label.gameObject.layer;
                go.transform.SetParent(label.transform, false);
                sq = go.transform;
            }
            var sqImg = sq.GetComponent<Image>();
            sqImg.color = TextColor;
            sqImg.raycastTarget = false;
            sqImg.enabled = false;

            var crt = GetOrAdd<CrtMenuButton>(b.gameObject);
            var so = new SerializedObject(crt);
            so.FindProperty("label").objectReferenceValue = label;
            so.FindProperty("selector").objectReferenceValue = sqImg;
            so.ApplyModifiedPropertiesWithoutUndo();
            count++;
        }
        report.Add(canvas.name + ": " + count + " buttons restyled");
    }

    private static void StyleTexts(GameObject canvas, Material glow)
    {
        foreach (TMP_Text t in canvas.GetComponentsInChildren<TMP_Text>(true))
        {
            // button labels were done by StyleButtons; the texts inside the save slots are done here
            bool buttonLabel = t.GetComponentInParent<Button>(true) != null && t.GetComponentInParent<SaveSlotUI>(true) == null;
            if (UnderNightTransition(t.transform) || buttonLabel) continue;
            t.color = TextColor;
            if (glow != null) t.fontSharedMaterial = glow;
        }
    }

    // ---------------------------------------------------------------- settings

    private static void StyleSettings(GameObject canvas, Material glow, List<string> report)
    {
        TMP_FontAsset font = null;
        TMP_Text anyText = canvas.GetComponentInChildren<TMP_Text>(true);
        if (anyText != null) font = anyText.font;

        StyleSlider(canvas, "BackGroundMusicSlider", "Background Sound", "BackGroundMusicValue", 80f, font, glow);
        StyleSlider(canvas, "SoundEffectSlider", "Sound Effects", "SoundEffectValue", -60f, font, glow);
        report.Add("Settings: labels \"Background Sound\" / \"Sound Effects\" and percent texts added to the sliders");
    }

    private static void StyleSlider(GameObject canvas, string sliderName, string labelText, string valueName,
                                    float y, TMP_FontAsset font, Material glow)
    {
        Slider slider = canvas.GetComponentsInChildren<Slider>(true).FirstOrDefault(s => s.name == sliderName);
        if (slider == null) return;

        var rt = (RectTransform)slider.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(640f, 26f);
        rt.anchoredPosition = new Vector2(170f, y);
        slider.transition = Selectable.Transition.None;

        Transform track = slider.transform.Find("Background");
        if (track != null && track.TryGetComponent(out Image trackImg)) { trackImg.sprite = null; trackImg.color = SliderTrackColor; Border(track.gameObject); }
        if (slider.fillRect != null && slider.fillRect.TryGetComponent(out Image fill)) { fill.sprite = null; fill.color = SliderFillColor; }
        if (slider.handleRect != null && slider.handleRect.TryGetComponent(out Image handle))
        {
            handle.sprite = null;
            handle.color = SliderHandleColor;
            slider.handleRect.sizeDelta = new Vector2(22f, 18f);   // a block a bit taller than the track
        }

        TMP_Text label = TextChild(slider.transform, sliderName.Replace("Slider", "Label"), font, glow);
        label.text = labelText;
        label.horizontalAlignment = HorizontalAlignmentOptions.Right;
        var lrt = label.rectTransform;
        lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 0.5f);
        lrt.pivot = new Vector2(1f, 0.5f);
        lrt.sizeDelta = new Vector2(560f, 70f);
        lrt.anchoredPosition = new Vector2(-40f, 0f);

        TMP_Text value = TextChild(slider.transform, valueName, font, glow);
        value.text = Mathf.RoundToInt(slider.value * 100f) + "%";
        value.horizontalAlignment = HorizontalAlignmentOptions.Left;
        var vrt = value.rectTransform;
        vrt.anchorMin = vrt.anchorMax = new Vector2(1f, 0.5f);
        vrt.pivot = new Vector2(0f, 0.5f);
        vrt.sizeDelta = new Vector2(180f, 70f);
        vrt.anchoredPosition = new Vector2(30f, 0f);
    }

    private static TMP_Text TextChild(Transform parent, string childName, TMP_FontAsset font, Material glow)
    {
        Transform t = parent.Find(childName);
        if (t == null)
        {
            var go = new GameObject(childName, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            t = go.transform;
        }
        var text = t.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        if (glow != null) text.fontSharedMaterial = glow;
        text.fontSize = 42f;
        text.color = TextColor;
        text.verticalAlignment = VerticalAlignmentOptions.Middle;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    // ---------------------------------------------------------------- KeyKey

    private static void PlaceKeyKey(Scene scene, Camera cam, List<string> report)
    {
        foreach (string n in new[] { "MenuKeyKey", "KeyKeySpotlight" })
        {
            GameObject old = FindRoot(scene, n);
            if (old != null) Object.DestroyImmediate(old);
        }

        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(IdleModelPath);
        if (modelAsset == null)
        {
            report.Add("WARNING: " + IdleModelPath + " not found, KeyKey not placed");
            return;
        }

        var root = new GameObject("MenuKeyKey");
        SceneManager.MoveGameObjectToScene(root, scene);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, scene);
        model.name = "Model";
        model.transform.SetParent(root.transform, false);

        var mat = AssetDatabase.LoadAssetAtPath<Material>(MonkeMaterialPath);
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            if (mat != null) r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
            r.shadowCastingMode = ShadowCastingMode.On;
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }

        // idle animation
        var animator = GetOrAdd<Animator>(model);
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        AnimatorController controller = MenuIdleController();
        if (controller != null) animator.runtimeAnimatorController = controller;

        // face the camera, turned a little toward the menu side
        Vector3 spot = cam.ViewportToWorldPoint(new Vector3(KeyKeyScreenX, 0.5f, KeyKeyDistance));
        Vector3 lookAt = cam.ViewportToWorldPoint(new Vector3(KeyKeyLookScreenX, 0.5f, 0.6f));
        Vector3 dir = lookAt - spot;
        dir.y = 0f;
        root.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(dir.sqrMagnitude > 0.001f ? dir : -cam.transform.forward));

        // size it, then put its centre on the spot and its head at KeyKeyTopScreenY
        Bounds b = WorldBounds(renderers);
        if (b.size.y > 0.001f) model.transform.localScale *= KeyKeyHeight / b.size.y;
        b = WorldBounds(renderers);
        float topY = cam.ViewportToWorldPoint(new Vector3(KeyKeyScreenX, KeyKeyTopScreenY, KeyKeyDistance)).y;
        Vector3 shift = new Vector3(spot.x - b.center.x, topY - b.max.y, spot.z - b.center.z);
        model.transform.position += shift;
        b = WorldBounds(renderers);

        // spotlight from above and in front
        Vector3 chest = new Vector3(b.center.x, b.max.y - b.size.y * 0.3f, b.center.z);
        Vector3 toCam = cam.transform.position - chest;
        toCam.y = 0f;
        var lightGo = new GameObject("KeyKeySpotlight");
        SceneManager.MoveGameObjectToScene(lightGo, scene);
        lightGo.transform.position = chest + Vector3.up * 2.4f + toCam.normalized * 1.4f + Vector3.left * 0.4f;
        lightGo.transform.LookAt(chest);
        var spotLight = lightGo.AddComponent<Light>();
        spotLight.type = LightType.Spot;
        spotLight.color = SpotColor;
        spotLight.intensity = 14f;
        spotLight.range = 9f;
        spotLight.spotAngle = 46f;
        spotLight.innerSpotAngle = 18f;
        spotLight.shadows = LightShadows.Soft;
        lightGo.AddComponent<MenuLightFlicker>();

        report.Add("KeyKey placed on the right (" + (controller != null ? "idle animation" : "no idle clip found") +
                   "), spotlight KeyKeySpotlight with flicker");
    }

    private static AnimatorController MenuIdleController()
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(IdleModelPath).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null) return null;

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(MenuIdleControllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPathWithClip(MenuIdleControllerPath, clip);
        return controller;
    }

    private static Bounds WorldBounds(Renderer[] renderers)
    {
        Bounds b = default;
        bool any = false;
        foreach (Renderer r in renderers)
        {
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // ---------------------------------------------------------------- audio

    private static void SetupAudio(Scene scene, List<string> report)
    {
        GameObject go = FindRoot(scene, "AudioManager");
        AudioManager am = go != null ? go.GetComponent<AudioManager>() : null;
        if (am == null) return;
        var so = new SerializedObject(am);
        var music = AssetDatabase.LoadAssetAtPath<AudioClip>(MenuMusicPath);
        var click = AssetDatabase.LoadAssetAtPath<AudioClip>(ClickPath);
        if (music != null) so.FindProperty("defaultBgm").objectReferenceValue = music;
        if (click != null) so.FindProperty("defaultClick").objectReferenceValue = click;
        so.ApplyModifiedPropertiesWithoutUndo();
        report.Add("AudioManager: menu music " + (music != null ? music.name : "(missing)") + ", click " + (click != null ? click.name : "(missing)"));
    }

    // ---------------------------------------------------------------- assets

    // the button font's material with a green glow (the font's own material uses the Mobile shader, which has no glow)
    private static Material GlowMaterial(List<string> report)
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Text/grinched/Grinched SDF.asset");
        if (font == null || font.material == null)
        {
            report.Add("WARNING: Grinched SDF not found, texts keep their material");
            return null;
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(GlowMaterialPath);
        if (mat == null)
        {
            mat = new Material(font.material);
            AssetDatabase.CreateAsset(mat, GlowMaterialPath);
        }
        mat.CopyPropertiesFromMaterial(font.material);
        Shader full = Shader.Find("TextMeshPro/Distance Field");
        if (full != null)
        {
            mat.shader = full;
            mat.EnableKeyword("GLOW_ON");
            mat.SetColor("_GlowColor", GlowColor);
            mat.SetFloat("_GlowOffset", 0f);
            mat.SetFloat("_GlowInner", 0.05f);
            mat.SetFloat("_GlowOuter", 0.45f);
            mat.SetFloat("_GlowPower", 0.6f);
        }
        else
        {
            // fall back to a soft underlay, which the Mobile shader has
            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor("_UnderlayColor", GlowColor);
            mat.SetFloat("_UnderlaySoftness", 0.8f);
            mat.SetFloat("_UnderlayDilate", 0.4f);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // a horizontal fade: solid on the left 40%, clear on the right
    private static Sprite ShadeSprite()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(ShadeSpritePath);
        if (existing != null) return existing;

        Directory.CreateDirectory(Path.GetDirectoryName(ShadeSpritePath));
        const int w = 256;
        var tex = new Texture2D(w, 4, TextureFormat.RGBA32, false);
        for (int x = 0; x < w; x++)
        {
            float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.78f, (x + 0.5f) / w));
            a = Mathf.Lerp(0.0f, 0.97f, a);
            for (int y = 0; y < 4; y++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        File.WriteAllBytes(ShadeSpritePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(ShadeSpritePath);

        var importer = (TextureImporter)AssetImporter.GetAtPath(ShadeSpritePath);
        importer.textureType = TextureImporterType.Sprite;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(ShadeSpritePath);
    }

    // ---------------------------------------------------------------- helpers

    private static ColorBlock CrtColors(ColorBlock c)
    {
        c.normalColor = Color.white;
        c.highlightedColor = new Color(0.85f, 1f, 0.7f, 1f);
        c.selectedColor = c.highlightedColor;
        c.pressedColor = new Color(0.8f, 0.9f, 0.7f, 1f);
        c.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
        c.colorMultiplier = 1f;
        return c;
    }

    private static void Border(GameObject go)
    {
        var outline = GetOrAdd<UnityEngine.UI.Outline>(go);
        outline.effectColor = BorderColor;
        outline.effectDistance = new Vector2(2f, -2f);
    }

    // (Unity objects must not use ??: a missing component is a "fake null" in the editor)
    private static T GetOrAdd<T>(Component c) where T : Component => GetOrAdd<T>(c.gameObject);

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T found = go.GetComponent<T>();
        return found != null ? found : go.AddComponent<T>();
    }

    private static bool UnderNightTransition(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.GetComponent<NightTransition>() != null) return true;
        return false;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.name == name) return r;
        return null;
    }
}
