using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// summary
// Plays the sounds of GameAudioLibrary. Created by itself when the game starts and kept across scenes
// (like SheepyHourAnnouncer), so a door sound keeps playing while the next room loads.
//
// Every time a scene loads it also:
// - switches the music (GameAudioLibrary > Room Music in the rooms, Menu Music back in MainMenu),
// - in the rooms, plays GameAudioLibrary > Room Occasional once every now and then (e.g. a distant laugh),
// - starts that scene's ambience loops (GameAudioLibrary > Scene Loops, e.g. the freezer air conditioner),
// - adds the small sound listeners to the scene's objects, so nothing has to be set up in the scenes:
//   SceneDoor -> SceneDoorAudio, AnimatronicDoor -> AnimatronicDoorAudio, ElectricDevice -> ElectricDeviceAudio,
//   BreakerSparks -> BreakerSparksAudio, PlayerController -> PlayerFootsteps.
//
// All sounds go to the SFX mixer group (Sound Effects slider), music goes through AudioManager (Music slider).
public class GameSfx : MonoBehaviour
{
    private static GameSfx instance;
    private const string MenuScene = "MainMenu";

    private AudioSource oneShot2D;     // UI / door / jumpscare sounds that are not in the room
    private AudioSource voice;         // Boss / player lines, one at a time
    private readonly List<AudioSource> sceneLoops = new List<AudioSource>();
    private AudioSource occasional;    // Room Occasional (background, Music slider)
    private Coroutine occasionalRoutine;

    public static GameAudioLibrary Lib
    {
        get { return GameAudioLibrary.Default; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateOnStart()
    {
        if (instance != null) return;
        GameObject go = new GameObject("GameSfx");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameSfx>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        instance = null;
    }

    private void Awake()
    {
        oneShot2D = Make2DSource(gameObject);
        voice = Make2DSource(gameObject);

        SceneManager.sceneLoaded += HandleSceneLoaded;
        // this object is made after the first scene loaded: set that scene up now
        HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (instance == this) instance = null;
    }

    // ---------- playing ----------

    // 2D (same in both ears, survives loading the next scene)
    public static void Play2D(AudioClip clip, float volume = 1f)
    {
        if (clip == null || instance == null) return;
        instance.oneShot2D.outputAudioMixerGroup = MixerGroup;
        instance.oneShot2D.PlayOneShot(clip, volume * AudioManager.EffectiveSfxVolume);
    }

    // 3D at a point in the room (a temporary object that removes itself)
    public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float minDistance = 1.5f, float maxDistance = 20f)
    {
        if (clip == null) return;
        GameObject go = new GameObject("Sfx_" + clip.name);
        go.transform.position = position;
        AudioSource source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = minDistance;
        source.maxDistance = Mathf.Max(minDistance + 0.1f, maxDistance);
        source.outputAudioMixerGroup = MixerGroup;
        source.PlayOneShot(clip, volume * AudioManager.EffectiveSfxVolume);
        Destroy(go, clip.length + 0.2f);
    }

    // a spoken line (2D): stops the line before it
    public static void PlayVoice(AudioClip clip, float volume = 1f)
    {
        if (clip == null || instance == null) return;
        instance.voice.Stop();
        instance.voice.outputAudioMixerGroup = MixerGroup;
        instance.voice.clip = clip;
        instance.voice.volume = volume * AudioManager.EffectiveSfxVolume;
        instance.voice.Play();
    }

    // cuts the spoken line short (DialogueSkip)
    public static void StopVoice()
    {
        if (instance != null) instance.voice.Stop();
    }

    // a Boss / player line is still being spoken
    public static bool IsVoicePlaying
    {
        get { return instance != null && instance.voice.isPlaying; }
    }

    // a looping source on host (not playing yet). spatial = 3D sound coming from host.
    public static AudioSource MakeLoop(GameObject host, AudioClip clip, float volume, bool spatial)
    {
        AudioSource source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.clip = clip;
        source.volume = volume * AudioManager.EffectiveSfxVolume;
        source.spatialBlend = spatial ? 1f : 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1.5f;
        source.maxDistance = 15f;
        source.outputAudioMixerGroup = MixerGroup;
        return source;
    }

    public static AudioClip Pick(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        return clips[Random.Range(0, clips.Length)];
    }

    public static void PlayCue2D(SoundCue cue, float volumeScale = 1f)
    {
        if (cue == null || instance == null || !cue.HasClips) return;
        AudioClip clip = cue.PickClip();
        if (clip != null) Play2D(clip, cue.volume * volumeScale);
    }

    public static void PlayCueAt(SoundCue cue, Vector3 position, float volumeScale = 1f)
    {
        if (cue == null || !cue.HasClips) return;
        cue.PlayAtPoint(position, volumeScale, MixerGroup);
    }

    public static void PlayCustom(string cueId, Vector3 position, float volumeScale = 1f)
    {
        GameAudioLibrary lib = Lib;
        if (lib != null) lib.PlayCustom(cueId, position, volumeScale);
    }

    private static UnityEngine.Audio.AudioMixerGroup MixerGroup
    {
        get
        {
            GameAudioLibrary lib = Lib;
            return lib != null ? lib.ResolveSfxMixerGroup() : AudioManager.EffectiveSfxGroup;
        }
    }

    private static AudioSource Make2DSource(GameObject host)
    {
        AudioSource source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        return source;
    }

    // ---------- scene setup ----------

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        GameAudioLibrary lib = Lib;
        if (lib == null) return;

        ApplyMusic(lib, scene.name);
        ApplyOccasional(lib, scene.name);
        ApplySceneLoops(lib, scene.name);
        AttachListeners();
    }

    private static void ApplyMusic(GameAudioLibrary lib, string sceneName)
    {
        AudioManager audio = AudioManager.Instance;
        if (audio == null) return;

        if (Contains(lib.roomMusicScenes, sceneName))
        {
            if (lib.roomMusic != null) audio.PlayBgm(lib.roomMusic);
            else audio.StopBgm();
        }
        else if (sceneName == MenuScene) audio.PlayDefaultBgm();
        else audio.StopBgm();   // the menu music belongs to the main menu only (e.g. not in the Tutorial lot)
    }

    private void ApplyOccasional(GameAudioLibrary lib, string sceneName)
    {
        if (occasionalRoutine != null) StopCoroutine(occasionalRoutine);
        occasionalRoutine = null;
        if (occasional != null) occasional.Stop();

        if (lib.roomOccasional == null || !Contains(lib.roomMusicScenes, sceneName)) return;
        if (occasional == null) occasional = Make2DSource(gameObject);
        occasionalRoutine = StartCoroutine(OccasionalLoop(lib));
    }

    private System.Collections.IEnumerator OccasionalLoop(GameAudioLibrary lib)
    {
        while (true)
        {
            float min = Mathf.Max(1f, lib.roomOccasionalGap.x);
            float max = Mathf.Max(min, lib.roomOccasionalGap.y);
            yield return new WaitForSeconds(Random.Range(min, max));

            // a sound effect, not music: only the menu music and the rain use the Background Music slider
            occasional.outputAudioMixerGroup = MixerGroup;
            occasional.PlayOneShot(lib.roomOccasional, lib.roomOccasionalVolume * AudioManager.EffectiveSfxVolume);
        }
    }

    private void ApplySceneLoops(GameAudioLibrary lib, string sceneName)
    {
        foreach (AudioSource s in sceneLoops)
        {
            if (s != null) Destroy(s);
        }
        sceneLoops.Clear();

        if (lib.sceneLoops == null) return;
        foreach (GameAudioLibrary.SceneLoop loop in lib.sceneLoops)
        {
            if (loop == null || loop.clip == null || loop.scene != sceneName) continue;
            AudioSource s = MakeLoop(gameObject, loop.clip, loop.volume, false);
            s.Play();
            sceneLoops.Add(s);
        }
    }

    private static void AttachListeners()
    {
        Attach<SceneDoor, SceneDoorAudio>();
        Attach<AnimatronicDoor, AnimatronicDoorAudio>();
        Attach<ElectricDevice, ElectricDeviceAudio>();
        Attach<BreakerSparks, BreakerSparksAudio>();
        Attach<PlayerController, PlayerFootsteps>();
    }

    private static void Attach<TTarget, TListener>() where TTarget : Component where TListener : Component
    {
        foreach (TTarget t in FindObjectsByType<TTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.GetComponent<TListener>() == null) t.gameObject.AddComponent<TListener>();
        }
    }

    private static bool Contains(string[] list, string value)
    {
        if (list == null) return false;
        foreach (string s in list)
        {
            if (s == value) return true;
        }
        return false;
    }
}
