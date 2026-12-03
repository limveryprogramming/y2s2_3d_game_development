using UnityEngine;

// summary
// Plays the door creaking sound while the door is being pushed open.
// It listens to AnimatronicDoor.OpeningChanged (event), so the door script does not need to know about audio.
// - Only the first Max Play Time seconds of the clip are used (4s), with a short fade out at the end.
// - Pitch and volume change a little every time so it does not sound the same each time.
// - If the door stops opening (the player holds it, or it is fully open) the sound stops.
[RequireComponent(typeof(AudioSource))]
public class DoorSfx : MonoBehaviour
{
    [SerializeField] private AnimatronicDoor door;
    [SerializeField] private AudioClip creakClip;

    [Tooltip("Only this many seconds of the clip are played.")]
    [SerializeField] private float maxPlayTime = 4f;
    [SerializeField] private float fadeOutTime = 0.3f;

    [Header("Random Variation")]
    [SerializeField] private Vector2 pitchRange = new Vector2(0.92f, 1.08f);
    [SerializeField] private Vector2 volumeRange = new Vector2(0.85f, 1f);

    private AudioSource source;
    private float playTimer;     // counts down while the creak is playing
    private float baseVolume;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        if (door == null) door = GetComponent<AnimatronicDoor>();
    }

    private void OnEnable()
    {
        if (door != null) door.OpeningChanged += OnDoorOpeningChanged;
    }

    private void OnDisable()
    {
        if (door != null) door.OpeningChanged -= OnDoorOpeningChanged;
    }

    private void OnDoorOpeningChanged(bool opening)
    {
        if (opening) PlayCreak();
        else Stop();
    }

    private void PlayCreak()
    {
        if (creakClip == null) return;

        baseVolume = Random.Range(volumeRange.x, volumeRange.y);
        source.clip = creakClip;
        source.pitch = Random.Range(pitchRange.x, pitchRange.y);
        source.volume = baseVolume;
        source.time = 0f;
        source.Play();
        playTimer = maxPlayTime;
    }

    private void Stop()
    {
        playTimer = 0f;
        source.Stop();
    }

    private void Update()
    {
        if (playTimer <= 0f) return;

        playTimer -= Time.deltaTime;
        if (playTimer <= 0f)
        {
            Stop();
            return;
        }

        // fade out during the last moment so the cut is not sudden
        if (fadeOutTime > 0f && playTimer < fadeOutTime)
            source.volume = baseVolume * (playTimer / fadeOutTime);
    }
}
