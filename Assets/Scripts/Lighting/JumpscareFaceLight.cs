using UnityEngine;

// summary
// A spot light that keeps the whole animatronic visible during its jumpscare, while the room lights strobe / go dark.
// Created at runtime by JumpscareCameraRig (child "JumpscareFaceLight") when the Jumpscare Camera settings have
// Face Light ticked, so no prefab needs a light set up by hand.
// - Off until the jumpscare camera plays, then every frame it stands in front of / above the animatronic's body
//   (Face Light Offset, in the animatronic's directions) and aims at the middle of the body.
// - It casts no shadows, so a wall between it and the animatronic does not block it.
// - Placed by hand (Tools > Animatronic > Add Jumpscare Camera + Light, or any Light with this component under it):
//   it is NOT moved, and its own Light settings (colour, intensity, range, angle) are used as they are.
// - The room light scripts (PowerLights, JumpscareLights, RoomBlackout) skip any light with this component,
//   so the strobe never turns it off.
[RequireComponent(typeof(Light))]
public class JumpscareFaceLight : MonoBehaviour
{
    private JumpscareCameraSettings settings;
    private Transform animatronic;
    private Transform faceBone;
    private Light faceLight;
    private Renderer[] renderers;     // the animatronic's meshes, used to find the middle of its body
    private bool placedByHand;        // true = in the Hierarchy from the start: keep its position and Light settings

    private void Awake()
    {
        faceLight = GetComponent<Light>();
        if (Application.isPlaying) faceLight.enabled = false;    // only on during the jumpscare
    }

    // called by JumpscareCameraRig for a light that was already in the Hierarchy
    public void InitPlacedByHand()
    {
        placedByHand = true;
        if (faceLight == null) faceLight = GetComponent<Light>();
        faceLight.enabled = false;
    }

    // true = this light belongs to a jumpscare and must not be driven by the room light scripts
    public static bool IsFaceLight(Light light)
    {
        return light != null && light.GetComponent<JumpscareFaceLight>() != null;
    }

    public static JumpscareFaceLight Create(Transform parent, JumpscareCameraSettings newSettings, Transform owner, Transform face)
    {
        GameObject go = new GameObject("JumpscareFaceLight");
        go.transform.SetParent(parent, false);

        Light light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.shadows = LightShadows.None;
        light.enabled = false;

        JumpscareFaceLight result = go.AddComponent<JumpscareFaceLight>();
        result.settings = newSettings;
        result.animatronic = owner;
        result.faceBone = face;
        result.faceLight = light;
        return result;
    }

    public void TurnOn()
    {
        if (placedByHand)
        {
            faceLight.enabled = true;
            return;
        }

        // read every time, so the values can be tuned in Play mode
        faceLight.color = settings.FaceLightColor;
        faceLight.intensity = settings.FaceLightIntensity;
        faceLight.range = settings.FaceLightRange;
        faceLight.spotAngle = settings.FaceLightSpotAngle;
        faceLight.innerSpotAngle = settings.FaceLightSpotAngle * 0.6f;
        Place();
        faceLight.enabled = true;
    }

    public void TurnOff()
    {
        if (faceLight != null) faceLight.enabled = false;
    }

    // after the Animator has posed the body this frame
    private void LateUpdate()
    {
        if (!placedByHand && faceLight != null && faceLight.enabled) Place();
    }

#if UNITY_EDITOR
    // Edit mode: a light under the animatronic, placed and set up like the automatic one (settings can be null)
    public static JumpscareFaceLight CreateInEditor(Transform owner, JumpscareCameraSettings newSettings)
    {
        GameObject go = new GameObject("JumpscareLight");
        go.transform.SetParent(owner, false);

        Light light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.shadows = LightShadows.None;

        JumpscareFaceLight result = go.AddComponent<JumpscareFaceLight>();
        result.animatronic = owner;
        result.faceLight = light;
        if (newSettings != null)
        {
            result.settings = newSettings;
            result.faceBone = newSettings.FindFaceBone(owner);
            light.color = newSettings.FaceLightColor;
            light.intensity = newSettings.FaceLightIntensity;
            light.range = newSettings.FaceLightRange;
            light.spotAngle = newSettings.FaceLightSpotAngle;
            light.innerSpotAngle = newSettings.FaceLightSpotAngle * 0.6f;
            result.Place();
        }
        return result;
    }
#endif

    private void Place()
    {
        Vector3 body = BodyCenter();
        Vector3 position = body + FlatRotation() * settings.FaceLightOffset;
        Vector3 toBody = body - position;
        if (toBody.sqrMagnitude < 0.0001f) return;
        transform.SetPositionAndRotation(position, Quaternion.LookRotation(toBody, Vector3.up));
    }

    // the middle of everything the animatronic draws (follows the jumpscare animation); the face if it draws nothing
    private Vector3 BodyCenter()
    {
        if (renderers == null) renderers = animatronic.GetComponentsInChildren<Renderer>(true);

        bool found = false;
        Bounds bounds = new Bounds();
        foreach (Renderer r in renderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found ? bounds.center : settings.GetFacePoint(animatronic, faceBone);
    }

    // the animatronic's facing, ignoring any tilt, so "up" in the offset is always straight up
    private Quaternion FlatRotation()
    {
        Vector3 forward = animatronic.forward;
        forward.y = 0f;
        return forward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.identity;
    }
}
