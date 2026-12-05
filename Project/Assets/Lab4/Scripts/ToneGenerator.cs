using UnityEngine;

namespace Lab4
{
    /// <summary>Генерує короткий звуковий сигнал (синусоїда з плавним згасанням) — звуки без аудіофайлів.</summary>
    public static class ToneGenerator
    {
        public static AudioClip Create(string name, float frequency, float seconds, float secondFrequency = 0f)
        {
            const int sampleRate = 44100;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sampleRate * seconds));
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                // Якщо задано другу частоту — у другій половині звучить вищий тон («дзень-дзелень»).
                float f = secondFrequency > 0f && i > samples / 2 ? secondFrequency : frequency;
                float envelope = 1f - (float)i / samples;   // лінійне згасання, щоб не було клацання
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * envelope * 0.4f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
