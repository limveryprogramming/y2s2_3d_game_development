using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// summary
// Old security-monitor look for the menu: green tint, dark scanlines that slowly scroll, a dark vignette,
// a faint bright band rolling down the screen and short horizontal glitch streaks.
// Put it on a stretched RectTransform drawn over the menu (Tools > Main Menu > Apply CRT Menu Style does that).
// Everything is built in code when the scene starts (no textures to import) and nothing blocks clicks.
[RequireComponent(typeof(RectTransform))]
public class CrtScreenOverlay : MonoBehaviour
{
    [Header("Colours")]
    [SerializeField] private Color tint = new Color(0.45f, 0.6f, 0.1f, 0.10f);
    [SerializeField] private Color scanlineColor = new Color(0f, 0f, 0f, 0.5f);
    [SerializeField] private Color vignetteColor = new Color(0f, 0.01f, 0f, 0.85f);
    [SerializeField] private Color streakColor = new Color(0.75f, 0.9f, 0.3f, 0.35f);

    [Header("Scanlines")]
    [Tooltip("Screen pixels per scanline (half dark, half clear).")]
    [SerializeField, Min(2)] private int linePixels = 4;
    [Tooltip("Screen pixels per second the lines move down.")]
    [SerializeField] private float scrollSpeed = 8f;

    [Header("Rolling band")]
    [Tooltip("Screens per second.")]
    [SerializeField] private float bandSpeed = 0.07f;
    [SerializeField, Range(0f, 1f)] private float bandAlpha = 0.06f;

    [Header("Glitch streaks")]
    [SerializeField, Min(0)] private int streakCount = 12;
    [Tooltip("Seconds one streak stays (min, max).")]
    [SerializeField] private Vector2 streakLife = new Vector2(0.08f, 0.7f);
    [Tooltip("Streak height in canvas pixels (min, max).")]
    [SerializeField] private Vector2 streakHeight = new Vector2(1f, 5f);

    private class Streak
    {
        public RectTransform rect;
        public Image image;
        public float life;
        public float timeLeft;
        public float alpha;
    }

    private RectTransform root;
    private RawImage scanlines;
    private RectTransform band;
    private readonly List<Streak> streaks = new List<Streak>();
    private readonly List<Object> generated = new List<Object>();
    private float scroll;
    private float bandPos;

    private void Awake()
    {
        root = (RectTransform)transform;
        Build();
    }

    private void OnDestroy()
    {
        foreach (Object o in generated)
        {
            if (o != null) Destroy(o);
        }
    }

    private void Build()
    {
        // tint
        Image tintImage = Child("Tint").gameObject.AddComponent<Image>();
        tintImage.color = tint;
        tintImage.raycastTarget = false;

        // scanlines: a 1 x linePixels texture repeated down the screen
        Texture2D lines = NewTexture(1, linePixels, TextureWrapMode.Repeat, FilterMode.Point);
        for (int y = 0; y < linePixels; y++)
            lines.SetPixel(0, y, y < linePixels / 2 ? scanlineColor : Color.clear);
        lines.Apply();
        scanlines = Child("Scanlines").gameObject.AddComponent<RawImage>();
        scanlines.texture = lines;
        scanlines.raycastTarget = false;

        // vignette: dark corners
        const int v = 64;
        Texture2D vignette = NewTexture(v, v, TextureWrapMode.Clamp, FilterMode.Bilinear);
        for (int y = 0; y < v; y++)
        {
            for (int x = 0; x < v; x++)
            {
                float dx = (x + 0.5f) / v * 2f - 1f;
                float dy = (y + 0.5f) / v * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
                Color c = vignetteColor;
                c.a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1.45f, d));
                vignette.SetPixel(x, y, c);
            }
        }
        vignette.Apply();
        RawImage vignetteImage = Child("Vignette").gameObject.AddComponent<RawImage>();
        vignetteImage.texture = vignette;
        vignetteImage.raycastTarget = false;

        // rolling band: a soft vertical bell, full width
        Texture2D bandTex = NewTexture(1, 32, TextureWrapMode.Clamp, FilterMode.Bilinear);
        for (int y = 0; y < 32; y++)
        {
            float t = Mathf.Sin((y + 0.5f) / 32f * Mathf.PI);
            bandTex.SetPixel(0, y, new Color(streakColor.r, streakColor.g, streakColor.b, t * t));
        }
        bandTex.Apply();
        band = Child("Band");
        band.anchorMin = new Vector2(0f, 0f);
        band.anchorMax = new Vector2(1f, 0f);
        band.pivot = new Vector2(0.5f, 0.5f);
        RawImage bandImage = band.gameObject.AddComponent<RawImage>();
        bandImage.texture = bandTex;
        bandImage.color = new Color(1f, 1f, 1f, bandAlpha);
        bandImage.raycastTarget = false;
        bandPos = Random.value;

        // glitch streaks: a thin line that fades out at both ends
        Texture2D streakTex = NewTexture(64, 1, TextureWrapMode.Clamp, FilterMode.Bilinear);
        for (int x = 0; x < 64; x++)
        {
            float t = (x + 0.5f) / 64f;
            float a = Mathf.Min(Mathf.InverseLerp(0f, 0.25f, t), Mathf.InverseLerp(1f, 0.6f, t));
            streakTex.SetPixel(x, 0, new Color(1f, 1f, 1f, a));
        }
        streakTex.Apply();
        Sprite streakSprite = Sprite.Create(streakTex, new Rect(0, 0, 64, 1), new Vector2(0.5f, 0.5f));
        generated.Add(streakSprite);
        for (int i = 0; i < streakCount; i++)
        {
            RectTransform r = Child("Streak" + i);
            r.anchorMin = r.anchorMax = Vector2.zero;
            r.pivot = new Vector2(0f, 0.5f);
            Image img = r.gameObject.AddComponent<Image>();
            img.sprite = streakSprite;
            img.raycastTarget = false;
            var s = new Streak { rect = r, image = img };
            Respawn(s, true);
            streaks.Add(s);
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        Rect area = root.rect;
        Canvas canvas = GetComponentInParent<Canvas>();
        float scale = canvas != null ? canvas.scaleFactor : 1f;

        // one texture repeat per linePixels screen pixels
        float repeats = Mathf.Max(1f, area.height * scale / linePixels);
        scroll = Mathf.Repeat(scroll + scrollSpeed * dt / linePixels, 1f);
        scanlines.uvRect = new Rect(0f, scroll, 1f, repeats);

        bandPos = Mathf.Repeat(bandPos - bandSpeed * dt, 1.3f);
        band.sizeDelta = new Vector2(0f, area.height * 0.18f);
        band.anchoredPosition = new Vector2(0f, (bandPos - 0.15f) * area.height);

        foreach (Streak s in streaks)
        {
            s.timeLeft -= dt;
            if (s.timeLeft <= 0f) Respawn(s, false);
            float k = s.timeLeft / s.life;                       // 1 -> 0
            float flicker = 0.6f + 0.4f * Mathf.PerlinNoise(s.timeLeft * 30f, s.alpha * 10f);
            Color c = streakColor;
            c.a *= s.alpha * Mathf.Sin(k * Mathf.PI) * flicker;
            s.image.color = c;
        }
    }

    private void Respawn(Streak s, bool randomAge)
    {
        Rect area = root.rect;
        float w = area.width > 0f ? area.width : 1920f;
        float h = area.height > 0f ? area.height : 1080f;
        s.life = Random.Range(streakLife.x, streakLife.y);
        s.timeLeft = randomAge ? Random.Range(0f, s.life) : s.life;
        s.alpha = Random.value < 0.25f ? 1f : Random.Range(0.15f, 0.6f);
        float width = w * Random.Range(0.08f, 0.55f);
        s.rect.sizeDelta = new Vector2(width, Random.Range(streakHeight.x, streakHeight.y));
        s.rect.anchoredPosition = new Vector2(Random.Range(-0.1f * w, w - width * 0.5f), Random.Range(0f, h));
    }

    private RectTransform Child(string childName)
    {
        var go = new GameObject(childName, typeof(RectTransform));
        go.layer = gameObject.layer;
        var r = (RectTransform)go.transform;
        r.SetParent(transform, false);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        return r;
    }

    private Texture2D NewTexture(int w, int h, TextureWrapMode wrap, FilterMode filter)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = wrap, filterMode = filter };
        generated.Add(t);
        return t;
    }
}
