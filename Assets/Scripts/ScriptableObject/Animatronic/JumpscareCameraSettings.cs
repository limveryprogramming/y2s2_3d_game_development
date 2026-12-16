using UnityEngine;

// summary
// How the camera shows an animatronic's jumpscare: the player's view is taken over by a Cinemachine camera.
// Drag an asset into an AnimatronicProfile's Jumpscare Camera slot to use it (empty = no camera lock).
//
// Two ways to place the camera:
// 1. Animated Camera Name filled in (e.g. "camera1"): the camera animated in Maya and exported inside the
//    jumpscare FBX. Its keys are in the jumpscare clip, so the shot is exactly the one the animator made.
//    Cinemachine sticks to it (Hard Lock To Target + Rotate With Follow Target).
// 2. Empty: a camera placed in code in front of the face bone, looking at it, zooming in and shaking.
//
// Tuning: select the animatronic in the Scene view - a red sphere shows the face point,
// a yellow sphere + line shows where the camera will be.
[CreateAssetMenu(fileName = "JumpscareCamera", menuName = "Game/Animatronic/Jumpscare Camera Settings")]
public class JumpscareCameraSettings : ScriptableObject
{
    [Header("Animated Camera (from Maya)")]
    [Tooltip("Name of the camera node in the jumpscare FBX (Maya's camera, e.g. \"camera1\").\n" +
             "The jumpscare clip moves it, Cinemachine follows it. Empty = the camera placed in code (settings below).")]
    [SerializeField] private string animatedCameraName = "";

    [Tooltip("Only if the camera was exported in its OWN FBX (e.g. \"sheepy camera.fbx\"): its clip.\n" +
             "It is played on the camera node in step with the jumpscare. Empty = the camera keys are inside the jumpscare clip itself.")]
    [SerializeField] private AnimationClip animatedCameraClip;

    [Tooltip("Ticked = keep the Maya camera's position but always aim at the face bone.\n" +
             "Not ticked = use the Maya camera's rotation too (the exact shot from Maya).")]
    [SerializeField] private bool lookAtFace = false;

    [Tooltip("Ticked = when the jumpscare starts, the animatronic turns to the player and slides so the Maya camera's\n" +
             "first frame is exactly at the player's eyes: the view does not jump anywhere, the animatronic lunges at the player.\n" +
             "(Like the shot in Maya, and the camera never ends up inside a wall.)")]
    [SerializeField] private bool snapToPlayerView = true;

    [Tooltip("Field of view (vertical) of the Maya camera. 35 mm lens, 36 x 24 mm film back, 16:9 frame fitted horizontally = 32.3.")]
    [Range(10f, 120f)]
    [SerializeField] private float animatedFieldOfView = 32.3f;

    [Tooltip("Moves the Maya camera straight back (metres, along where it looks) if the shot from Maya is too close.\n" +
             "0 = exactly the Maya shot. Read at every jumpscare, so it can be tuned in Play mode.")]
    [Min(0f)]
    [SerializeField] private float animatedPullBack = 0f;

    [Header("Face")]
    [Tooltip("Name of the bone the camera looks at (it follows the jumpscare animation). " +
             "Empty or not found = the animatronic's pivot.")]
    [SerializeField] private string faceBoneName = "Character1_Head";

    [Tooltip("Moves the face point from the bone (metres, in the animatronic's own directions: x right, y up, z forward).")]
    [SerializeField] private Vector3 faceOffset = Vector3.zero;

    [Header("Camera Position (only without an Animated Camera)")]
    [Tooltip("How far in front of the face the camera is (metres, along the animatronic's forward).")]
    [Min(0.1f)]
    [SerializeField] private float distance = 1f;

    [Tooltip("Camera height compared to the face (metres). Negative = looking up at it.")]
    [SerializeField] private float heightOffset = -0.1f;

    [Header("Blend")]
    [Tooltip("Seconds to swing from the player's view to the jumpscare camera. 0 = instant cut.")]
    [Min(0f)]
    [SerializeField] private float blendSeconds = 0.12f;

    [Header("Zoom / Shake (only without an Animated Camera)")]
    [Tooltip("Field of view at the start of the jumpscare.")]
    [Range(10f, 120f)]
    [SerializeField] private float startFieldOfView = 60f;

    [Tooltip("Field of view it zooms to (smaller = closer, more tension).")]
    [Range(10f, 120f)]
    [SerializeField] private float zoomFieldOfView = 42f;

    [Min(0.01f)]
    [SerializeField] private float zoomSeconds = 0.6f;

    [Tooltip("Camera shake strength in metres. 0 = no shake.")]
    [Min(0f)]
    [SerializeField] private float shakeAmount = 0.03f;

    [Min(0f)]
    [SerializeField] private float shakeFrequency = 22f;

    [Header("Face Light")]
    [Tooltip("Ticked = a spot light in front of the animatronic keeps its whole body visible while the room lights strobe / go dark.")]
    [SerializeField] private bool faceLight = true;

    [SerializeField] private Color faceLightColor = new Color(0.85f, 0.9f, 1f);

    [Min(0f)]
    [SerializeField] private float faceLightIntensity = 8f;

    [Tooltip("Metres the light reaches.")]
    [Min(0.1f)]
    [SerializeField] private float faceLightRange = 10f;

    [Range(1f, 179f)]
    [SerializeField] private float faceLightSpotAngle = 100f;

    [Tooltip("Where the light sits compared to the middle of the animatronic's body (metres, the animatronic's directions: " +
             "x right, y up, z forward = towards the player). It always aims at the middle of the body.")]
    [SerializeField] private Vector3 faceLightOffset = new Vector3(0f, 1.5f, 2.5f);

    public bool FaceLight { get { return faceLight; } }
    public Color FaceLightColor { get { return faceLightColor; } }
    public float FaceLightIntensity { get { return faceLightIntensity; } }
    public float FaceLightRange { get { return faceLightRange; } }
    public float FaceLightSpotAngle { get { return faceLightSpotAngle; } }
    public Vector3 FaceLightOffset { get { return faceLightOffset; } }

    public string AnimatedCameraName { get { return animatedCameraName; } }
    public bool UsesAnimatedCamera { get { return !string.IsNullOrEmpty(animatedCameraName); } }
    public AnimationClip AnimatedCameraClip { get { return animatedCameraClip; } }
    public bool LookAtFace { get { return lookAtFace; } }
    public bool SnapToPlayerView { get { return snapToPlayerView; } }
    public float AnimatedFieldOfView { get { return animatedFieldOfView; } }
    public float AnimatedPullBack { get { return animatedPullBack; } }
    public string FaceBoneName { get { return faceBoneName; } }
    public Vector3 FaceOffset { get { return faceOffset; } }
    public float Distance { get { return distance; } }
    public float HeightOffset { get { return heightOffset; } }
    public float BlendSeconds { get { return blendSeconds; } }
    public float StartFieldOfView { get { return startFieldOfView; } }
    public float ZoomFieldOfView { get { return zoomFieldOfView; } }
    public float ZoomSeconds { get { return zoomSeconds; } }
    public float ShakeAmount { get { return shakeAmount; } }
    public float ShakeFrequency { get { return shakeFrequency; } }

    // Where the camera looks: the face bone (or the pivot) + the offset, in the animatronic's directions
    public Vector3 GetFacePoint(Transform animatronic, Transform faceBone)
    {
        Vector3 basePoint = faceBone != null ? faceBone.position : animatronic.position;
        return basePoint + animatronic.rotation * faceOffset;
    }

    // Where the camera stands: in front of the face
    public Vector3 GetCameraPoint(Transform animatronic, Vector3 facePoint)
    {
        Vector3 forward = animatronic.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        return facePoint + forward.normalized * distance + Vector3.up * heightOffset;
    }

    // The face bone under the animatronic (searched by name, any depth); null if not found
    public Transform FindFaceBone(Transform animatronic)
    {
        return FindChild(animatronic, faceBoneName);
    }

    // The Maya camera node under the animatronic; null if not found (or not used)
    public Transform FindAnimatedCamera(Transform animatronic)
    {
        return FindChild(animatronic, animatedCameraName);
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (string.IsNullOrEmpty(childName)) return null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == childName) return t;
        }
        return null;
    }
}
