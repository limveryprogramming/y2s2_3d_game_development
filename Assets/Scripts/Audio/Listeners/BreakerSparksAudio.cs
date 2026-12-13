using UnityEngine;

// summary
// A crackle for every burst of the power switch sparks (BreakerSparks.SparksBurst).
// Added by GameSfx when the scene loads. Clips: GameAudioLibrary > Power Switch > Sparks (one picked at random).
[RequireComponent(typeof(BreakerSparks))]
public class BreakerSparksAudio : MonoBehaviour
{
    [Tooltip("Bursts with at least this many sparks play at full volume, smaller ones quieter.")]
    [SerializeField] private int fullVolumeSparks = 20;

    private BreakerSparks sparks;

    private void Awake()
    {
        sparks = GetComponent<BreakerSparks>();
    }

    private void OnEnable()
    {
        sparks.SparksBurst += HandleBurst;
    }

    private void OnDisable()
    {
        sparks.SparksBurst -= HandleBurst;
    }

    private void HandleBurst(int count)
    {
        GameAudioLibrary lib = GameSfx.Lib;
        if (lib == null || count <= 0) return;
        float scale = Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(count / (float)Mathf.Max(1, fullVolumeSparks)));
        GameSfx.PlayAt(GameSfx.Pick(lib.sparks), transform.position, lib.electricVolume * scale);
    }
}
