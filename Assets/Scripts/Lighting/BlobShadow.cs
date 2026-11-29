using UnityEngine;

/// <summary>
/// 在角色脚下放一个圆形的假影子（Blob Shadow）。
/// 适合全 Baked 光照的场景：烘焙光不会给会动的物体投射实时阴影，所以用这个代替。
/// 用法：把这个脚本挂在 Player / Animatronic 的根物体上即可，不需要额外的贴图或材质。
/// </summary>
[DisallowMultipleComponent]
public class BlobShadow : MonoBehaviour
{
    [Header("Shape")]
    [Tooltip("影子直径（米）")]
    public float size = 0.9f;
    [Range(0f, 1f), Tooltip("影子中心的最大不透明度")]
    public float opacity = 0.6f;
    [Range(0.01f, 1f), Tooltip("边缘柔和度，越大越模糊")]
    public float softness = 0.6f;
    public Color shadowColor = Color.black;

    [Header("Ground Detection")]
    [Tooltip("从角色位置往上多少开始往下打射线")]
    public float rayStartHeight = 0.5f;
    [Tooltip("离地面超过这个距离影子就完全消失")]
    public float maxDistance = 3f;
    [Tooltip("哪些 Layer 算地面")]
    public LayerMask groundLayers = ~0;
    [Tooltip("影子离地面一点点，避免和地板 Z-fighting 闪烁")]
    public float surfaceOffset = 0.01f;

    [Header("Optional")]
    [Tooltip("可以自己指定材质；留空会自动用 Sprites/Default 生成")]
    public Material customMaterial;

    Transform shadowTf;
    MeshRenderer shadowRenderer;
    Material runtimeMat;
    readonly RaycastHit[] hits = new RaycastHit[8];

    static Texture2D sharedTexture;
    static float sharedTextureSoftness = -1f;

    void Awake()
    {
        CreateShadowObject();
    }

    void OnEnable()
    {
        if (shadowTf != null) shadowTf.gameObject.SetActive(true);
    }

    void OnDisable()
    {
        if (shadowTf != null) shadowTf.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (shadowTf != null) Destroy(shadowTf.gameObject);
        if (runtimeMat != null) Destroy(runtimeMat);
    }

    void CreateShadowObject()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name + "_BlobShadow";
        Destroy(go.GetComponent<Collider>());

        shadowTf = go.transform;
        shadowRenderer = go.GetComponent<MeshRenderer>();
        shadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        shadowRenderer.receiveShadows = false;
        shadowRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        shadowRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        if (customMaterial != null)
        {
            runtimeMat = new Material(customMaterial);
        }
        else
        {
            runtimeMat = new Material(Shader.Find("Sprites/Default"));
            runtimeMat.mainTexture = GetTexture(softness);
        }
        runtimeMat.renderQueue = 3000; // Transparent
        shadowRenderer.sharedMaterial = runtimeMat;
    }

    void LateUpdate()
    {
        if (shadowTf == null) return;

        Vector3 origin = transform.position + Vector3.up * rayStartHeight;
        float rayLength = rayStartHeight + maxDistance;

        if (!FindGround(origin, rayLength, out RaycastHit hit))
        {
            shadowRenderer.enabled = false;
            return;
        }

        float height = Mathf.Max(0f, hit.distance - rayStartHeight);
        float t = Mathf.Clamp01(height / maxDistance); // 0 = 贴地，1 = 很高

        shadowRenderer.enabled = true;
        shadowTf.position = hit.point + hit.normal * surfaceOffset;
        // Quad 默认面朝 -Z，所以让它的 forward 指向地面里面
        shadowTf.rotation = Quaternion.LookRotation(-hit.normal, transform.forward);

        float s = size * Mathf.Lerp(1f, 0.5f, t);
        shadowTf.localScale = new Vector3(s, s, 1f);

        Color c = shadowColor;
        c.a = opacity * (1f - t);
        runtimeMat.color = c;
    }

    bool FindGround(Vector3 origin, float length, out RaycastHit best)
    {
        best = default;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, length,
                                            groundLayers, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            // 忽略角色自己的 Collider
            if (hits[i].collider.transform.IsChildOf(transform)) continue;
            if (hits[i].distance < bestDist)
            {
                bestDist = hits[i].distance;
                best = hits[i];
                found = true;
            }
        }
        return found;
    }

    static Texture2D GetTexture(float softness)
    {
        if (sharedTexture != null && Mathf.Approximately(sharedTextureSoftness, softness))
            return sharedTexture;

        const int res = 64;
        var tex = new Texture2D(res, res, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "BlobShadowTex"
        };

        float inner = 1f - softness; // 这个半径以内是实心
        var pixels = new Color32[res * res];
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float dx = (x + 0.5f) / res * 2f - 1f;
                float dy = (y + 0.5f) / res * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = 1f - Mathf.SmoothStep(inner, 1f, d);
                pixels[y * res + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();

        sharedTexture = tex;
        sharedTextureSoftness = softness;
        return tex;
    }
}
