using UnityEngine;
using UnityEngine.UI;

// summary
// Attach to any Button to play a sound when it is clicked.
// Leave clip empty to use the AudioManager's default click sound.
[RequireComponent(typeof(Button))]
public class ButtonSfx : MonoBehaviour
{
    [SerializeField] AudioClip clip;

    void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Play);
    }

    void Play()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlaySfx(clip);
    }
}