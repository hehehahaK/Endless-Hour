using UnityEngine;

// Local chimes and a quiet, detuned glass drone. No global mixer changes.
public class HourAudio : MonoBehaviour
{
    AudioSource voice;
    AudioClip bell, air;
    void Awake()
    {
        voice = gameObject.AddComponent<AudioSource>();
        bell = Tone(440, .55f, false);
        air = Tone(110, 8, true);
        var bed = gameObject.AddComponent<AudioSource>();
        bed.clip = air;
        bed.loop = true;
        bed.volume = .105f;
        bed.Play();
    }

    static AudioClip Tone(float hz, float duration, bool loop)
    {
        const int rate = 24000;
        float[] data = new float[(int)(duration * rate)];
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;
            float a = t * Mathf.PI * 2;
            float amplitude = loop ? .42f + .16f * Mathf.Sin(a / 8)
                : Mathf.Min(1, t * 140) * Mathf.Exp(-10 * t) * (1 - t / duration);
            data[i] = amplitude * (.48f * Mathf.Sin(hz * a) + .22f * Mathf.Sin(hz * 1.5f * a)
                + .13f * Mathf.Sin((hz * 2 + 1) * a));
        }
        var clip = AudioClip.Create(loop ? "Glass" : "Bell", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    public void Note(int hz)
    {
        voice.pitch = hz / 440f;
        voice.PlayOneShot(bell, .34f);
    }

    void OnDestroy() { Destroy(bell); Destroy(air); }
}
