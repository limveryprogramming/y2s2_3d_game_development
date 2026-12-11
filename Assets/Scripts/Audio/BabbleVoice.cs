using System;
using UnityEngine;

// summary
// A robot voice box made in code: one short buzzy "syllable" per few letters, each at a slightly different pitch.
// Used by characters that talk without recorded clips (KeyKey, Sheepy's hour announcements).
// The caller owns the returned clip and should Destroy() it when it is replaced.
public static class BabbleVoice
{
    private const int SampleRate = 22050;

    // basePitch: Hz (low = big character, high = small character)
    // syllableSeconds: length of one syllable
    // wobble: how much the pitch jumps between syllables (0 - 1)
    public static AudioClip Make(string text, float basePitch, float syllableSeconds, float wobble, string clipName = "Babble")
    {
        int syllables = Mathf.Clamp(CountLetters(text) / 3, 3, 40);
        float gapSeconds = syllableSeconds * 0.35f;
        int syllableSamples = Mathf.RoundToInt(syllableSeconds * SampleRate);
        int gapSamples = Mathf.RoundToInt(gapSeconds * SampleRate);
        float[] data = new float[syllables * (syllableSamples + gapSamples)];

        System.Random rng = new System.Random(text.GetHashCode());
        int index = 0;
        double phase = 0;
        for (int s = 0; s < syllables; s++)
        {
            float freq = basePitch * (1f + wobble * ((float)rng.NextDouble() * 2f - 1f));
            // sentences go down in pitch at the end
            if (s == syllables - 1) freq *= 0.8f;

            for (int i = 0; i < syllableSamples; i++)
            {
                float t = i / (float)syllableSamples;
                float envelope = Mathf.Min(1f, t * 12f) * Mathf.Min(1f, (1f - t) * 6f);   // quick in, quick out
                phase += freq / SampleRate;
                double p = phase - Math.Floor(phase);
                float square = p < 0.5 ? 1f : -1f;
                float sine = Mathf.Sin((float)(p * 2.0 * Math.PI));
                data[index++] = (square * 0.35f + sine * 0.65f) * envelope * 0.5f;
            }
            index += gapSamples;   // silence between syllables
        }

        AudioClip clip = AudioClip.Create(clipName, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static int CountLetters(string text)
    {
        int n = 0;
        foreach (char c in text)
        {
            if (char.IsLetter(c)) n++;
        }
        return n;
    }
}
