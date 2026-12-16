using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// summary
// The camera that takes over the player's view during a jumpscare.
// Created at runtime by AnimatronicBase (as a child "JumpscareCamera") when the animatronic's profile has
// Jumpscare Camera settings, so no prefab needs a camera set up by hand.
//
// Play(): enables a high-priority CinemachineCamera -> the CinemachineBrain on the Main Camera swaps to it
//         (a quick blend). (AnimatronicBase locks the player's controls.)
//         The player's own body is hidden while it plays, so it never blocks the shot.
//
// Animated camera (settings.AnimatedCameraName, e.g. Maya's "camera1"):
//   The jumpscare clip has keys for a node with that name, but the character's model FBX has no such node,
//   so the keys would move nothing. Init adds an empty child with that name under the Animator and rebinds,
//   then the clip moves it exactly like the camera in Maya. If the camera came in its own FBX
//   (settings.AnimatedCameraClip), that clip is played on the node here, in step with the jumpscare.
//   It is played through a manually evaluated PlayableGraph on an Animator added to the node, NOT with
//   AnimationClip.SampleAnimation: SampleAnimation only moves Generic (non-legacy) clips in the Editor,
//   in a build the node stayed at the model's pivot, so the jumpscare camera looked broken there.
//   Cinemachine does the rest:
//   Hard Lock To Target (position) + Rotate With Follow Target (Maya's rotation) or Hard Look At (the face),
//   then Camera Offset moves it straight back by settings.AnimatedPullBack if the Maya shot is too close.
// Without one: every frame it stands in front of the face bone, looks straight at it, zooms and shakes.
// Stop(): back to the player's camera and body (used when the animatronic is reset).
// Face light (settings.FaceLight): a spot light from the camera that keeps the face visible while the room is dark.
public class JumpscareCameraRig : MonoBehaviour
{
    private const int TakeOverPriority = 1000;   // higher than any gameplay camera

    private JumpscareCameraSettings settings;
    private Transform animatronic;
    private Transform faceBone;
    private Transform animatedCamera;     // Maya's camera node, moved by the jumpscare clip (null = placed in code)
    private CinemachineCamera vcam;
    private CinemachineCameraOffset pullBack;     // moves the animated camera back along its view (settings.AnimatedPullBack)

    private CinemachineBrain brain;
    private CinemachineBlendDefinition savedBlend;
    private Renderer[] hiddenPlayerParts;     // the player's renderers we switched off
    private JumpscareFaceLight faceLight;     // keeps the face visible in the dark (null = settings.FaceLight off)

    private float playTime;
    private float cameraClipTime;     // time in the separate camera clip (scaled, like the Animator)
    private float noiseSeed;

    // plays settings.AnimatedCameraClip on the animated camera (Editor and build alike)
    private PlayableGraph cameraGraph;
    private AnimationClipPlayable cameraClipPlayable;

    public bool IsPlaying { get; private set; }

    // Maya's camera node (moved by the jumpscare clip); null when the camera is placed in code
    public Transform AnimatedCamera { get { return animatedCamera; } }

    // Where the view really is: the animated camera moved back by Animated Pull Back
    public Vector3 AnimatedViewPosition
    {
        get
        {
            if (animatedCamera == null) return transform.position;
            Vector3 back = -animatedCamera.forward;
            if (settings.LookAtFace)
            {
                Vector3 fromFace = animatedCamera.position - settings.GetFacePoint(animatronic, faceBone);
                if (fromFace.sqrMagnitude > 0.0001f) back = fromFace.normalized;
            }
            return animatedCamera.position + back * settings.AnimatedPullBack;
        }
    }

    // Called once by AnimatronicBase (animator can be null)
    public void Init(JumpscareCameraSettings newSettings, Transform owner, Animator animator)
    {
        settings = newSettings;
        animatronic = owner;
        faceBone = settings.FindFaceBone(owner);
        if (faceBone == null && !string.IsNullOrEmpty(settings.FaceBoneName))
            Debug.LogWarning(owner.name + ": no bone called \"" + settings.FaceBoneName + "\", the jumpscare camera looks at the pivot instead.", owner);

        vcam = GetOrAdd<CinemachineCamera>();
        vcam.Priority = TakeOverPriority;
        vcam.enabled = false;    // a disabled camera is ignored by the brain until Play()
        noiseSeed = Random.value * 100f;

        if (settings.UsesAnimatedCamera) SetUpAnimatedCamera(animator);
        // a light placed by hand anywhere under the animatronic wins; otherwise one is made and placed automatically
        faceLight = owner.GetComponentInChildren<JumpscareFaceLight>(true);
        if (faceLight != null) faceLight.InitPlacedByHand();
        else if (settings.FaceLight) faceLight = JumpscareFaceLight.Create(transform, settings, owner, faceBone);
    }

    // the JumpscareCamera can be placed in the Hierarchy by hand, maybe with its Cinemachine parts already on it
    private T GetOrAdd<T>() where T : Component
    {
        T c = GetComponent<T>();
        return c != null ? c : gameObject.AddComponent<T>();
    }

    // Pose the animated camera at this time of its own clip (only when the camera came in its own FBX).
    // AnimatronicBase calls it with 0 before snapping to the player's view.
    public void SampleCameraClip(float time)
    {
        AnimationClip clip = settings.AnimatedCameraClip;
        if (clip == null || animatedCamera == null || !cameraGraph.IsValid()) return;
        cameraClipTime = Mathf.Clamp(time, 0f, clip.length);
        cameraClipPlayable.SetTime(cameraClipTime);
        cameraGraph.Evaluate(0f);   // writes the pose to the camera node right now
    }

    // Update runs before the Animator and the CinemachineBrain, so camera and body stay in step
    private void Update()
    {
        if (!IsPlaying || animatedCamera == null || settings.AnimatedCameraClip == null) return;
        SampleCameraClip(cameraClipTime + Time.deltaTime);
    }

    // Let the jumpscare clip move a node called AnimatedCameraName, and make Cinemachine stick to it
    private void SetUpAnimatedCamera(Animator animator)
    {
        if (animator == null)
        {
            Debug.LogWarning(animatronic.name + ": Animated Camera \"" + settings.AnimatedCameraName
                + "\" needs an Animator, using the camera placed in code instead.", animatronic);
            return;
        }

        // the clip's keys use the path from the Animator's object ("camera1" = a direct child)
        animatedCamera = animator.transform.Find(settings.AnimatedCameraName);
        if (animatedCamera == null)
        {
            animatedCamera = new GameObject(settings.AnimatedCameraName).transform;
            animatedCamera.SetParent(animator.transform, false);
            animator.Rebind();   // so the Animator finds the new node
        }

        if (settings.AnimatedCameraClip != null) CreateCameraGraph();

        vcam.Follow = animatedCamera;
        vcam.Lens.FieldOfView = settings.AnimatedFieldOfView;
        GetOrAdd<CinemachineHardLockToTarget>();
        if (settings.LookAtFace)
        {
            vcam.LookAt = faceBone != null ? faceBone : animatronic;
            GetOrAdd<CinemachineHardLookAt>();
        }
        else
        {
            GetOrAdd<CinemachineRotateWithFollowTarget>();
        }

        // after the camera is aimed, so "back" is along the direction it looks
        pullBack = GetOrAdd<CinemachineCameraOffset>();
        pullBack.ApplyAfter = CinemachineCore.Stage.Aim;
    }

    // An Animator on the camera node, driven by hand (time mode Manual): SampleCameraClip sets the time and evaluates.
    // The clip's curves are relative to the camera node (it is the only node in its FBX), so it is the Animator's root.
    private void CreateCameraGraph()
    {
        Animator cameraAnimator = animatedCamera.GetComponent<Animator>();
        if (cameraAnimator == null) cameraAnimator = animatedCamera.gameObject.AddComponent<Animator>();
        cameraAnimator.applyRootMotion = false;
        cameraAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        cameraGraph = PlayableGraph.Create(animatronic.name + " JumpscareCamera");
        cameraGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        cameraClipPlayable = AnimationClipPlayable.Create(cameraGraph, settings.AnimatedCameraClip);
        cameraClipPlayable.SetApplyFootIK(false);
        AnimationPlayableOutput output = AnimationPlayableOutput.Create(cameraGraph, "Camera", cameraAnimator);
        output.SetSourcePlayable(cameraClipPlayable);
    }

    private void OnDestroy()
    {
        if (cameraGraph.IsValid()) cameraGraph.Destroy();
    }

    public void Play()
    {
        if (IsPlaying || vcam == null) return;
        IsPlaying = true;
        playTime = 0f;

        // a fast swing instead of the brain's normal (slow) blend
        Camera main = Camera.main;
        brain = main != null ? main.GetComponent<CinemachineBrain>() : null;
        if (brain != null)
        {
            savedBlend = brain.DefaultBlend;
            brain.DefaultBlend = settings.BlendSeconds > 0f
                ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseIn, settings.BlendSeconds)
                : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        }

        HidePlayerBody();
        if (pullBack != null) pullBack.Offset = new Vector3(0f, 0f, -settings.AnimatedPullBack);
        if (animatedCamera == null) UpdateShot();   // in place before the brain sees it, so it does not blend from an old spot
        vcam.enabled = true;
        if (faceLight != null) faceLight.TurnOn();

        string shot = animatedCamera != null
            ? "the animated camera \"" + animatedCamera.name + "\"" + (settings.LookAtFace ? " aimed at the face" : "")
            : "a camera in front of " + (faceBone != null ? faceBone.name : "the pivot");
        Debug.Log("[" + animatronic.name + "] jumpscare camera ON, using " + shot
            + (brain == null ? " (WARNING: no CinemachineBrain on the Main Camera, the view cannot switch)" : ""), animatronic);
    }

    public void Stop()
    {
        if (!IsPlaying) return;
        IsPlaying = false;

        if (vcam != null) vcam.enabled = false;
        if (faceLight != null) faceLight.TurnOff();
        if (brain != null) brain.DefaultBlend = savedBlend;
        brain = null;
        ShowPlayerBody();
    }

    // the player's capsule (and anything it holds) would sit between the camera and the face
    private void HidePlayerBody()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        Renderer[] all = player.GetComponentsInChildren<Renderer>();
        var hidden = new System.Collections.Generic.List<Renderer>(all.Length);
        foreach (Renderer r in all)
        {
            if (!r.enabled) continue;
            r.enabled = false;
            hidden.Add(r);
        }
        hiddenPlayerParts = hidden.ToArray();
    }

    private void ShowPlayerBody()
    {
        if (hiddenPlayerParts == null) return;
        foreach (Renderer r in hiddenPlayerParts)
        {
            if (r != null) r.enabled = true;
        }
        hiddenPlayerParts = null;
    }

    private void OnDisable()
    {
        Stop();
    }

    private void LateUpdate()
    {
        if (!IsPlaying || animatedCamera != null) return;   // the animated camera is moved by the clip + Cinemachine
        playTime += Time.unscaledDeltaTime;
        UpdateShot();
    }

    private void UpdateShot()
    {
        Vector3 face = settings.GetFacePoint(animatronic, faceBone);
        Vector3 position = settings.GetCameraPoint(animatronic, face);

        if (settings.ShakeAmount > 0f)
        {
            float t = playTime * settings.ShakeFrequency;
            Vector3 shake = new Vector3(
                Mathf.PerlinNoise(noiseSeed, t) - 0.5f,
                Mathf.PerlinNoise(noiseSeed + 10f, t) - 0.5f,
                Mathf.PerlinNoise(noiseSeed + 20f, t) - 0.5f) * (2f * settings.ShakeAmount);
            position += shake;
        }

        transform.SetPositionAndRotation(position, Quaternion.LookRotation(face - position, Vector3.up));

        // zoom in, fast at first then easing out
        float k = Mathf.Clamp01(playTime / settings.ZoomSeconds);
        k = 1f - (1f - k) * (1f - k);
        vcam.Lens.FieldOfView = Mathf.Lerp(settings.StartFieldOfView, settings.ZoomFieldOfView, k);
    }
}
