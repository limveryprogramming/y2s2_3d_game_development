using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class FoodScript : MonoBehaviour
{
    public FoodData foodData;

    [Tooltip("Untick on reusable containers (like Flour) so dropping them doesn't softlock the level.")]
    public bool canRuinOnFloor = true;

    [Header("Floor Despawn")]
    [Tooltip("Seconds the food sits on the floor before starting to fade out.")]
    public float despawnDelay = 3f;

    [Tooltip("Seconds it takes to fade out completely.")]
    public float disappearDuration = 1.5f;

    // Fires once when a food item touches anything tagged "Floor". KeyKey listens to it.
    public static event Action<FoodData> DroppedOnFloor;

    public bool IsRuined { get; private set; }

    private void OnCollisionEnter(Collision collision)
    {
        if (IsRuined || !canRuinOnFloor) return;
        if (CheatMode.NoFoodDespawn) return;   // cheat: food on the floor stays usable and never disappears
        if (!collision.gameObject.CompareTag("Floor")) return;

        IsRuined = true;

        int defaultLayer = LayerMask.NameToLayer("Default");
        gameObject.tag = "Untagged";
        gameObject.layer = defaultLayer;
        foreach (Collider col in GetComponentsInChildren<Collider>(true))
        {
            col.gameObject.layer = defaultLayer;
            if (col.gameObject.CompareTag("Food")) col.gameObject.tag = "Untagged";
        }

        Outline outline = GetComponentInChildren<Outline>();
        if (outline != null) outline.enabled = false;

        Debug.Log($"[Food] {(foodData != null ? foodData.foodName : name)} fell on the floor!");
        DroppedOnFloor?.Invoke(foodData);

        StartCoroutine(FadeOutRoutine());
    }

    private IEnumerator FadeOutRoutine()
    {
        if (despawnDelay > 0f)
        {
            yield return new WaitForSeconds(despawnDelay);
        }

        // Freeze physics and disable colliders so the fading food doesn't block or bounce other items
        if (TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
        foreach (Collider col in GetComponentsInChildren<Collider>(true)) col.enabled = false;

        if (disappearDuration > 0f)
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            List<Material> mats = new List<Material>();
            List<Color> startColors = new List<Color>();

            foreach (Renderer r in renderers)
            {
                // Turn off shadows so a solid shadow doesn't linger while the mesh fades
                r.shadowCastingMode = ShadowCastingMode.Off;

                // r.materials creates unique instances for this food object only
                foreach (Material mat in r.materials)
                {
                    SetMaterialTransparent(mat);
                    mats.Add(mat);
                    startColors.Add(mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat.color);
                }
            }

            float elapsed = 0f;
            while (elapsed < disappearDuration)
            {
                elapsed += Time.deltaTime;
                float alpha = 1f - Mathf.Clamp01(elapsed / disappearDuration);

                for (int i = 0; i < mats.Count; i++)
                {
                    Color c = startColors[i];
                    c.a *= alpha;
                    if (mats[i].HasProperty("_BaseColor")) mats[i].SetColor("_BaseColor", c);
                    else mats[i].color = c;
                }

                yield return null;
            }

            // Clean up instanced materials before destroying
            foreach (Material mat in mats) Destroy(mat);
        }

        Destroy(gameObject);
    }

    private static void SetMaterialTransparent(Material mat)
    {
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
        mat.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
    }
}