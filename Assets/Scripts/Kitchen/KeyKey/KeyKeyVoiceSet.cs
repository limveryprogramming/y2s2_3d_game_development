using System;
using UnityEngine;

// A group of KeyKey voice lines. Each time you play it, one clip is picked at random.
[Serializable]
public class KeyKeyVoiceSet
{
    [SerializeField] private AudioClip[] clips;
    private int lastIndex = -1;

    public bool IsEmpty => clips == null || clips.Length == 0;

    // Pick a random clip, avoiding the same one twice in a row
    public AudioClip GetRandom()
    {
        if (IsEmpty) return null;
        if (clips.Length == 1) return clips[0];

        int index;
        do
        {
            index = UnityEngine.Random.Range(0, clips.Length);
        } while (index == lastIndex);

        lastIndex = index;
        return clips[index];
    }
}