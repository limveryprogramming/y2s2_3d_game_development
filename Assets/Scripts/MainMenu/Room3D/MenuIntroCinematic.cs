using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// summary
// Plays the car's camera fly-through when the MainMenu scene opens, then hands the view back to the player.
// Built by Tools > Main Menu > Setup Car Intro Cinematic.
//
// Scene setup (one real Camera only: the Main Camera with a CinemachineBrain):
// - "CarIntroCam": an empty placed exactly like the car. Its child is the camera FBX (one node, the Maya
//   camera, its Camera component switched off). Camera Clip is sampled on that child here, every frame,
//   so the Maya move happens relative to the car (no Animator: an Animator on the animated node itself
//   would overwrite the car's placement with Maya's world position).
// - IntroVcam: a CinemachineCamera, Tracking Target = the camera node,
//   Position Control = Hard Lock to Target, Rotation Control = Hard Look At the car (CarLookTarget),
//   Priority higher than the player's CinemachineCamera.
// - Also Animate: other objects with their own clip from the same Maya scene (the car driving in),
//   sampled at the same time as the camera. Each clip is sampled on the FBX instance root, so the root's
//   scene placement stays and only the nodes inside it move. After the intro they hold their last frame.
// - The brain's Default Blend (e.g. Ease In Out, 1.5s) is the move from the intro back to the player.
//
// Flow: Start -> IntroVcam on (locked on the car), player controls + menu interaction off, crosshair hidden
//       -> every clip has played to its end (or Allow Skip is on and the player skips) -> IntroVcam off -> wait for the brain's blend -> controls back on.
// Runs after MainMenu.Start (which shows the explore panel), so hiding the crosshair sticks.
// Runs before the CinemachineBrain (LateUpdate), so the vcam always follows this frame's pose.
[DefaultExecutionOrder(100)]
public class MenuIntroCinematic : MonoBehaviour
{
    [Header("Intro shot")]
    [SerializeField] private CinemachineCamera introVcam;
    [Tooltip("The camera node the clip moves (the camera FBX instance).")]
    [SerializeField] private Transform cameraNode;
    [Tooltip("The camera move from the FBX. Empty = the intro lasts Fallback Seconds.")]
    [SerializeField] private AnimationClip cameraClip;
    [SerializeField, Min(0f)] private float fallbackSeconds = 5f;
    [Tooltip("Other animated models played in step with the camera (e.g. the car).")]
    [SerializeField] private AnimatedObject[] alsoAnimate;

    [System.Serializable]
    public class AnimatedObject
    {
        public Transform root;        // the FBX instance root: the clip's paths start here
        public AnimationClip clip;
    }

    [Header("Player / menu to pause during the intro")]
    [SerializeField] private PlayerController player;
    [SerializeField] private MenuInteractor menuInteractor;
    [Tooltip("UI hidden while the intro plays (e.g. the crosshair / explore panel).")]
    [SerializeField] private GameObject[] hideDuringIntro;
    [Tooltip("Switched off while the intro plays (e.g. every MenuStation, so the menu words only fade in afterwards).")]
    [SerializeField] private Behaviour[] pauseDuringIntro;
    [Tooltip("Hide the player's own renderers (capsule, held items) so they never show up in the shot.")]
    [SerializeField] private bool hidePlayerBody = true;

    [Header("Options")]
    [Tooltip("Off: the intro always plays to the end before the view goes to the player. " +
             "On: Space / Esc / Enter skips it (not the mouse: clicking into the Game view would skip it).")]
    [SerializeField] private bool allowSkip = false;
    [Tooltip("Only the first time the menu opens in this run; coming back from a night goes straight to the room.")]
    [SerializeField] private bool playOncePerSession = true;
    [Tooltip("Longest wait for the brain's blend back to the player (safety net).")]
    [SerializeField, Min(0f)] private float maxBlendWait = 5f;

    private static bool playedThisSession;

    private bool[] hiddenWasActive;
    private Renderer[] hiddenPlayerParts;
    private bool skipRequested;
    private float clipTime;

    public bool IsPlaying { get; private set; }

    // Enter Play Mode Options has Domain Reload off in this project: statics survive between Play presses,
    // so reset by hand or the intro would only ever play once per editor session
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        playedThisSession = false;
    }

    // the longest clip (camera or any other object)
    private float Duration
    {
        get
        {
            float length = cameraClip != null && cameraNode != null ? cameraClip.length : 0f;
            if (alsoAnimate != null)
            {
                foreach (AnimatedObject o in alsoAnimate)
                {
                    if (o != null && o.root != null && o.clip != null) length = Mathf.Max(length, o.clip.length);
                }
            }
            return length > 0f ? length : fallbackSeconds;
        }
    }

    private void Start()
    {
        if (introVcam == null)
        {
            Debug.LogError(name + ": MenuIntroCinematic has no Intro Vcam assigned, skipping the intro.", this);
            enabled = false;
            return;
        }

        // the save panel opens straight away after winning a night: no intro over it
        bool skip = GameProgress.HasPendingSave || (playOncePerSession && playedThisSession);
        if (skip)
        {
            introVcam.enabled = false;
            clipTime = Duration;   // the car is already parked: last frame
            SampleClip();
            return;
        }

        playedThisSession = true;
        StartCoroutine(PlayIntro());
    }

    private void Update()
    {
        if (!IsPlaying) return;

        if (allowSkip)
        {
            Keyboard k = Keyboard.current;
            bool pressed = k != null && (k.spaceKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame
                                         || k.enterKey.wasPressedThisFrame);
            if (pressed) skipRequested = true;
        }

        // skipping jumps to the end, so the car is where it would have stopped
        clipTime = skipRequested ? Duration : Mathf.Min(clipTime + Time.deltaTime, Duration);
        SampleClip();
    }

    private void SampleClip()
    {
        if (cameraClip != null && cameraNode != null)
            cameraClip.SampleAnimation(cameraNode.gameObject, Mathf.Min(clipTime, cameraClip.length));

        if (alsoAnimate == null) return;
        foreach (AnimatedObject o in alsoAnimate)
        {
            if (o == null || o.root == null || o.clip == null) continue;
            o.clip.SampleAnimation(o.root.gameObject, Mathf.Min(clipTime, o.clip.length));
        }
    }

    private IEnumerator PlayIntro()
    {
        IsPlaying = true;
        skipRequested = false;
        clipTime = 0f;
        LockPlayer(true);

        // pose the node first, then the brain cuts (no blend) to the highest priority camera
        SampleClip();
        introVcam.enabled = true;
        Debug.Log("[MenuIntro] intro playing (" + Duration.ToString("F1") + "s"
            + (cameraClip == null || cameraNode == null ? ", no clip: camera stays still" : "") + ")", this);

        while (!skipRequested && clipTime < Duration)
            yield return null;

        // back to the player's CinemachineCamera, the brain blends using its Default Blend
        introVcam.enabled = false;
        IsPlaying = false;

        CinemachineBrain brain = FindBrain();
        if (brain == null)
        {
            Debug.LogWarning(name + ": no CinemachineBrain on the Main Camera, the view cannot switch.", this);
        }
        else
        {
            yield return null;   // the brain starts the blend on its next update
            float waited = 0f;
            while (brain.IsBlending && waited < maxBlendWait)
            {
                waited += Time.deltaTime;
                yield return null;
            }
        }

        LockPlayer(false);
    }

    private void LockPlayer(bool locked)
    {
        // MenuInteractor turns the PlayerController on/off every frame, so it has to stop first
        if (menuInteractor != null) menuInteractor.enabled = !locked;
        if (player != null && locked) player.enabled = false;
        // when unlocked, MenuInteractor enables the player again (only if no panel is open);
        // without one (the Tutorial lot uses the plain Player prefab) the player is enabled here
        if (player != null && !locked && menuInteractor == null) player.enabled = true;
        if (!locked && menuInteractor == null) CursorManager.MenuCursorLocked = false;

        // MenuInteractor.OnDisable frees the cursor; keep it hidden during the shot
        if (locked) CursorManager.MenuCursorLocked = true;

        if (hidePlayerBody) SetPlayerBodyHidden(locked);

        if (pauseDuringIntro != null)
        {
            foreach (Behaviour b in pauseDuringIntro)
            {
                if (b != null) b.enabled = !locked;
            }
        }

        if (hideDuringIntro == null) return;
        if (locked) hiddenWasActive = new bool[hideDuringIntro.Length];
        for (int i = 0; i < hideDuringIntro.Length; i++)
        {
            GameObject go = hideDuringIntro[i];
            if (go == null) continue;
            if (locked)
            {
                hiddenWasActive[i] = go.activeSelf;
                go.SetActive(false);
            }
            else if (hiddenWasActive != null && hiddenWasActive[i])
            {
                go.SetActive(true);
            }
        }
    }

    private void SetPlayerBodyHidden(bool hidden)
    {
        if (hidden)
        {
            if (player == null) return;
            var parts = new System.Collections.Generic.List<Renderer>();
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                r.enabled = false;
                parts.Add(r);
            }
            hiddenPlayerParts = parts.ToArray();
        }
        else if (hiddenPlayerParts != null)
        {
            foreach (Renderer r in hiddenPlayerParts)
            {
                if (r != null) r.enabled = true;
            }
            hiddenPlayerParts = null;
        }
    }

    private static CinemachineBrain FindBrain()
    {
        Camera main = Camera.main;
        return main != null ? main.GetComponent<CinemachineBrain>() : null;
    }

    private void OnDisable()
    {
        // leaving the scene mid-intro: put things back
        if (!IsPlaying) return;
        IsPlaying = false;
        if (introVcam != null) introVcam.enabled = false;
        LockPlayer(false);
    }
}
