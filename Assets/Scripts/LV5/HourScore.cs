using UnityEngine;
using UnityEngine.SceneManagement;

// Two non-spatial voices survive the three arena loads. Only local game assets are used.
public sealed class HourScore : MonoBehaviour
{
    static HourScore instance;
    static readonly string[] Tracks = { "The Summoning", "Juggernaut", "Goliath", "Fate and Fortune" };
    AudioSource current, retiring;
    float elapsed, length, outgoing, gain = 1;
    // Enter on the orchestral pickup, past the quiet lead-ins. Tail lengths exclude the timed overlap.
    static readonly float[] Levels = { .44f, .41f, .36f, .34f };
    static readonly float[] Heads = { 3.05f, 1.68f, .88f, 1.36f };
    static readonly float[] Tails = { 1.91f, .98f, 1.98f, 2.59f };
    float level = .32f, head, tail;

    public static bool Available => instance && instance.current.clip;

    public static void Cue(int index)
    {
        var clip = Resources.Load<AudioClip>("Level5Music/" + Tracks[index]);
        if (!clip && !instance) return;
        if (!instance)
        {
            instance = new GameObject("Music • The Endless Hour").AddComponent<HourScore>();
            DontDestroyOnLoad(instance.gameObject);
        }
        instance.level = Levels[index];
        instance.head = Heads[index];
        instance.tail = Tails[index];
        instance.Fade(clip, instance.current.clip ? 1.65f : .28f);
    }

    public static void Silence()
    {
        if (instance) instance.Fade(null, .85f);
    }

    void Awake()
    {
        current = Voice();
        retiring = Voice();
        SceneManager.sceneLoaded += Loaded;
    }

    AudioSource Voice()
    {
        var voice = gameObject.AddComponent<AudioSource>();
        voice.loop = true;
        voice.priority = 32;
        voice.spatialBlend = 0f;
        voice.playOnAwake = false;
        voice.volume = 0;
        return voice;
    }

    void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single && scene.name != "LV5Scene1Final" &&
            scene.name != "LV5SceneFight" && scene.name != "LV5SceneFight2")
            Destroy(gameObject);
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= Loaded;
        if (instance == this) instance = null;
    }

    public void Fade(AudioClip clip, float duration)
    {
        if (current.clip == clip) return;
        Switch(clip, duration);
    }

    void Switch(AudioClip clip, float duration)
    {
        var spare = retiring;
        retiring = current;
        current = spare;
        current.Stop();
        current.volume = clip && !retiring.clip ? level * .12f : 0;
        current.clip = clip;
        if (clip)
        {
            current.time = head;
            current.Play();
        }
        elapsed = 0;
        length = Mathf.Max(.01f, duration);
        outgoing = retiring.volume;
    }

    void Update()
    {
        if (length <= 0) return;
        if (tail > 0 && current.clip && current.time >= current.clip.length - tail - 2f)
            Switch(current.clip, 2f);
        elapsed += Time.unscaledDeltaTime;
        float angle = Mathf.Clamp01(elapsed / length) * Mathf.PI * .5f;
        float target = LevelFiveRun.Showing ? .94f : Time.timeScale <= 0 ? .62f : 1;
        gain = Mathf.MoveTowards(gain, target, Time.unscaledDeltaTime * .65f);
        current.volume = level * gain * Mathf.Sin(angle);
        if (retiring.clip)
        {
            retiring.volume = outgoing * Mathf.Max(0, Mathf.Cos(angle));
            if (elapsed >= length)
            {
                retiring.Stop();
                retiring.clip = null;
            }
        }
    }
}
