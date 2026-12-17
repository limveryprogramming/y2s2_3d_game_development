using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// summary
// Plays the car's camera fly-through when the MainMenu scene opens, then hands the view back to the player.
// Built by Tools > Main Menu > Setup Car Intro Cinematic.
//
// Scene setup (one real Camera only: the Main Camera with a CinemachineBrain):
// - "CarIntroCam": an empty placed exactly like the car. Its child is the camera FBX (one node, the Maya
//   camera, its Camera component switched off). Camera Clip is sampled on that child here, every frame
//   (ClipSampler: an Animator without a controller, driven by hand), so the Maya move happens relative to the car.
// - IntroVcam: a CinemachineCamera, Tracking Target = the camera node,
//   Position Control = Hard Lock to Target, Rotation Control = Hard Look At the car (CarLookTarget),
//   Priority higher than the player's CinemachineCamera.
// - Also Animate: other objects with their own clip from the same Maya scene (the car driving in),
//   sampled at the same time as the camera. Each clip is sampled on the FBX instance root, so the root's
//   scene placement stays and only the nodes inside it move. After the intro they hold their last frame.
// - The brain's Default Blend (e.g. Ease In Out, 1.5s) is the move from the intro back to the player.
//
// Flow: Start -> IntroVcam on (locked on the car), player controls + menu interaction off, crosshair hidden
//       -> every clip has played to its end (or Allow Skip is on and the player skips)
//       -> [optional End Shot: hard cut to e.g. LookSign, its Animators play (zoom in, neon flicker)]
//       -> [Fade To Player: fade to black] -> back to the player (hard cut if Cut To Player or fading,
//          else the brain's blend) -> controls back on -> [fade back in].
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
    [Tooltip("Playback speed of the camera clip and Also Animate clips (0.5 = half speed, twice as long).")]
    [SerializeField, Range(0.05f, 2f)] private float playbackSpeed = 0.5f;
    [Tooltip("The intro starts on a plain black screen for this many seconds: no car, no voice yet.")]
    [SerializeField, Min(0f)] private float openingBlackSeconds = 3f;
    [Tooltip("Then the black fades away over this many seconds while the car starts driving.")]
    [SerializeField, Min(0f)] private float openingFadeSeconds = 2f;
    [Tooltip("Other animated models played in step with the camera (e.g. the car).")]
    [SerializeField] private AnimatedObject[] alsoAnimate;

    [System.Serializable]
    public class AnimatedObject
    {
        public Transform root;        // the FBX instance root: the clip's paths start here
        public AnimationClip clip;
    }

    [Header("End shot (optional): hard cut to a second camera after the clips")]
    [Tooltip("e.g. LookSign. Empty = no end shot, the intro goes straight back to the player.")]
    [SerializeField] private CinemachineCamera endShotVcam;
    [Tooltip("How long the end shot lasts before the cut to the player (the clips' length).")]
    [SerializeField, Min(0f)] private float endShotSeconds = 2f;
    [Tooltip("Stay on the end shot (the sign) until the Boss's call (GameAudioLibrary > Car Intro Line) has finished.")]
    [SerializeField] private bool holdEndShotForVoice = true;
    [Tooltip("Animators played from the start when the end shot begins (e.g. LookSign's zoom in, " +
             "Neon Glow Light's flicker). Keep them switched off in the scene: this turns them on.")]
    [SerializeField] private Animator[] endShotAnimators;

    [Header("Return to the player")]
    [Tooltip("On: the view cuts straight to the player. Off: the brain's Default Blend moves the camera over.")]
    [SerializeField] private bool cutToPlayer = false;
    [Tooltip("Fade to black (ScreenFader, the FadeCanvas prefab) before switching to the player, " +
             "then fade back in on the player's view.")]
    [SerializeField] private bool fadeToPlayer = true;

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
    [Tooltip("Off: the intro always plays to the end (only the Boss's call can be skipped). " +
             "On: \"Press any key to skip\" shows under the subtitle and any key skips the whole intro.")]
    [SerializeField] private bool allowSkip = true;
    [Tooltip("Only the first time the menu opens in this run; coming back from a night goes straight to the room.")]
    [SerializeField] private bool playOncePerSession = true;
    [Tooltip("Longest wait for the brain's blend back to the player (safety net).")]
    [SerializeField, Min(0f)] private float maxBlendWait = 5f;

    private static bool playedThisSession;

    // objects this script switched off for the intro (switched back on after it)
    private readonly List<GameObject> hiddenByIntro = new List<GameObject>();
    private Renderer[] hiddenPlayerParts;
    private bool skipRequested;
    private bool waitingOpening;   // the opening black screen: the car does not move yet
    private float clipTime;
    private List<ClipSampler> samplers;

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

    private void Awake()
    {
        // the end shot camera must never be live on its own (it would steal the view from the player)
        if (endShotVcam != null) endShotVcam.enabled = false;
        if (endShotAnimators != null)
        {
            foreach (Animator a in endShotAnimators)
            {
                if (a != null) a.enabled = false;
            }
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

    // Opening: Opening Black Seconds of plain black (nothing moves or talks), then the black fades away.
    // Returns when the black part is over (the fade runs on while the car starts).
    private IEnumerator OpeningBlack()
    {
        if (openingBlackSeconds <= 0f && openingFadeSeconds <= 0f) yield break;
        ScreenFader fader = ScreenFader.Instance;
        if (fader == null) yield break;

        // arrived through a door / New Game: the screen is still black, the fader waits longer and fades slower
        bool arriving = ScreenFader.IsBusy;
        if (arriving) fader.SetNextArrival(openingBlackSeconds, openingFadeSeconds);
        else fader.SetBlack();   // scene opened directly (e.g. Play in the editor)

        if (openingBlackSeconds > 0f) yield return new WaitForSeconds(openingBlackSeconds);

        if (!arriving) StartCoroutine(fader.FadeIn(openingFadeSeconds));
    }

    private void Update()
    {
        if (!IsPlaying || waitingOpening) return;

        // any key (DialogueSkip shows "Press any key to skip" and listens for it)
        if (allowSkip && DialogueSkip.WasSkipped && !skipRequested)
        {
            Debug.Log("[MenuIntro] intro skipped", this);
            skipRequested = true;
        }

        // skipping jumps to the end, so the car is where it would have stopped
        clipTime = skipRequested ? Duration : Mathf.Min(clipTime + Time.deltaTime * playbackSpeed, Duration);
        SampleClip();
    }

    // AnimationClip.SampleAnimation does nothing in a build for these (non-legacy) clips,
    // so every clip is driven through a ClipSampler (a manual PlayableGraph on an Animator).
    private void SampleClip()
    {
        if (samplers == null) CreateSamplers();
        foreach (ClipSampler s in samplers) s.Sample(clipTime);
    }

    private void CreateSamplers()
    {
        samplers = new List<ClipSampler>();
        if (cameraClip != null && cameraNode != null)
            samplers.Add(new ClipSampler(cameraNode.gameObject, cameraClip));

        if (alsoAnimate == null) return;
        foreach (AnimatedObject o in alsoAnimate)
        {
            if (o == null || o.root == null || o.clip == null) continue;
            samplers.Add(new ClipSampler(o.root.gameObject, o.clip));
        }
    }

    private void OnDestroy()
    {
        if (samplers == null) return;
        foreach (ClipSampler s in samplers) s.Destroy();
        samplers = null;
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

        waitingOpening = true;
        yield return OpeningBlack();
        waitingOpening = false;

        Debug.Log("[MenuIntro] intro playing (" + (Duration / Mathf.Max(0.01f, playbackSpeed)).ToString("F1") + "s"
            + (cameraClip == null || cameraNode == null ? ", no clip: camera stays still" : "") + ")", this);

        // the Boss's first call (Night 1 line, GameAudioLibrary > Car Intro Line) starts with the car.
        // It plays on GameSfx's voice, so it keeps going after the intro ends (or is skipped) until it has finished.
        // "Press any key to skip" under the subtitle for the whole intro: a key skips the camera move,
        // the end shot AND the call (Update turns DialogueSkip.WasSkipped into skipRequested)
        float callSeconds = NightDialogue.SayCarIntro();
        if (allowSkip) DialogueSkip.Begin(null, false);
        else if (callSeconds > 0f) DialogueSkip.Begin(null, true);   // only the call can be skipped

        while (!skipRequested && clipTime < Duration)
            yield return null;

        CinemachineBrain brain = FindBrain();

        // end shot: hard cut from the car to the sign, slow zoom in while the neon flickers
        if (endShotVcam != null && !skipRequested)
        {
            yield return PlayEndShot(brain);
        }

        // black screen first, so the switch to the player happens out of sight
        if (fadeToPlayer) yield return ScreenFader.Instance.FadeOut();

        // back to the player's CinemachineCamera: a hard cut, or the brain's Default Blend
        // (behind a black screen it is always a cut, a camera move would be invisible anyway)
        bool cut = cutToPlayer || fadeToPlayer;
        CinemachineBlendDefinition savedBlend = default;
        CinemachineBlenderSettings savedCustom = null;
        if (cut && brain != null) BeginCut(brain, out savedBlend, out savedCustom);

        introVcam.enabled = false;
        if (endShotVcam != null) endShotVcam.enabled = false;
        SetEndShotAnimators(false);
        IsPlaying = false;
        // the player gets control back: from here every key moves them, so the call can no longer be skipped
        DialogueSkip.End();

        if (brain == null)
        {
            Debug.LogWarning(name + ": no CinemachineBrain on the Main Camera, the view cannot switch.", this);
        }
        else if (cut)
        {
            // let the brain take the cut with the Cut blend, then put its own blend settings back
            yield return null;
            yield return null;
            EndCut(brain, savedBlend, savedCustom);
        }
        else
        {
            yield return null;   // the brain starts the blend on its next update
            float waitedBlend = 0f;
            while (brain.IsBlending && waitedBlend < maxBlendWait)
            {
                waitedBlend += Time.deltaTime;
                yield return null;
            }
        }

        LockPlayer(false);

        // the player's view is in place: fade the black away
        if (fadeToPlayer) yield return ScreenFader.Instance.FadeIn();
    }

    // car shot -> sign shot with a hard cut, then the Animators (camera zoom in, neon flicker) play
    private IEnumerator PlayEndShot(CinemachineBrain brain)
    {
        CinemachineBlendDefinition savedBlend = default;
        CinemachineBlenderSettings savedCustom = null;
        if (brain != null) BeginCut(brain, out savedBlend, out savedCustom);

        // start the clips first, so the camera is already at frame 0 when the brain cuts to it
        SetEndShotAnimators(true);

        // same priority as the intro camera, so it wins over the player's camera
        endShotVcam.Priority = introVcam.Priority;
        endShotVcam.enabled = true;
        introVcam.enabled = false;
        Debug.Log("[MenuIntro] end shot (" + endShotSeconds.ToString("F1") + "s)", this);

        // two frames: the brain has taken the cut, give it its own blend settings back
        yield return null;
        yield return null;
        if (brain != null) EndCut(brain, savedBlend, savedCustom);

        // at least End Shot Seconds, longer while the Boss is still talking
        float t = 2f * Time.deltaTime;
        while (!skipRequested && (t < endShotSeconds || (holdEndShotForVoice && GameSfx.IsVoicePlaying)))
        {
            t += Time.deltaTime;
            yield return null;
        }
    }

    private void SetEndShotAnimators(bool on)
    {
        if (endShotAnimators == null) return;
        foreach (Animator a in endShotAnimators)
        {
            if (a == null) continue;
            if (on)
            {
                a.enabled = true;
                a.Rebind();
                a.Play(0, 0, 0f);
                a.Update(0f);   // pose frame 0 right now
            }
            else
            {
                // switched off on its last frame: the camera / light keep where the clip ended
                a.enabled = false;
            }
        }
    }

    // makes the brain's next camera change an instant cut (no camera move)
    private static void BeginCut(CinemachineBrain brain, out CinemachineBlendDefinition savedBlend,
                                 out CinemachineBlenderSettings savedCustom)
    {
        savedBlend = brain.DefaultBlend;
        savedCustom = brain.CustomBlends;
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        brain.CustomBlends = null;
    }

    private static void EndCut(CinemachineBrain brain, CinemachineBlendDefinition savedBlend,
                               CinemachineBlenderSettings savedCustom)
    {
        brain.DefaultBlend = savedBlend;
        brain.CustomBlends = savedCustom;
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
        if (locked)
        {
            hiddenByIntro.Clear();
            foreach (GameObject go in hideDuringIntro) Hide(go);
        }
        else
        {
            foreach (GameObject go in hiddenByIntro)
            {
                if (go != null) go.SetActive(true);
            }
            hiddenByIntro.Clear();
        }
    }

    // Hides one object for the intro. The subtitles (PlayerUI's HintText) must stay visible during the
    // Boss's call, so an object that holds HintText is not switched off itself: only its other parts are.
    private void Hide(GameObject go)
    {
        if (go == null || !go.activeSelf) return;

        Transform hint = FindHint(go.transform);
        if (hint == null)
        {
            go.SetActive(false);
            hiddenByIntro.Add(go);
            return;
        }

        foreach (Transform child in go.transform)
        {
            if (child == hint) continue;
            if (hint.IsChildOf(child)) Hide(child.gameObject);
            else if (child.gameObject.activeSelf)
            {
                child.gameObject.SetActive(false);
                hiddenByIntro.Add(child.gameObject);
            }
        }
    }

    private static Transform FindHint(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "HintText") return t;
        }
        return null;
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
        if (endShotVcam != null) endShotVcam.enabled = false;
        SetEndShotAnimators(false);
        LockPlayer(false);
    }
}
