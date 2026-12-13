using UnityEngine;

// summary
// Footstep sounds while the player walks on the ground. Faster = steps closer together.
// Added by GameSfx to the PlayerController when the scene loads.
// Clip / timing / volume: GameAudioLibrary > Player.
[RequireComponent(typeof(PlayerController))]
public class PlayerFootsteps : MonoBehaviour
{
    [Tooltip("Slower than this (metres per second) counts as standing still.")]
    [SerializeField] private float minSpeed = 0.5f;

    private PlayerController player;
    private CharacterController controller;
    private AudioSource source;
    private float timer;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        controller = GetComponent<CharacterController>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;   // the player's own feet
    }

    private void Update()
    {
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib == null || lib.footstep == null || controller == null) return;

        Vector3 v = controller.velocity;
        v.y = 0f;
        float speed = v.magnitude;
        bool walking = player.enabled && controller.enabled && controller.isGrounded && speed > minSpeed;
        if (!walking)
        {
            timer = 0f;   // the first step plays as soon as the player starts walking again
            return;
        }

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        float baseSpeed = Mathf.Max(0.1f, player.BaseSpeed);
        timer = lib.footstepInterval * Mathf.Clamp(baseSpeed / speed, 0.5f, 2f);

        if (AudioManager.Instance != null) source.outputAudioMixerGroup = AudioManager.Instance.SfxMixerGroup;
        source.pitch = Random.Range(0.9f, 1.1f);
        source.PlayOneShot(lib.footstep, lib.footstepVolume * AudioManager.EffectiveSfxVolume);
    }
}
