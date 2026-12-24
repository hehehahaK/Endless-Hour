using UnityEngine;

// Procedural, non-musical combat foley for Chronovar (growls, wingbeats, claws,
// fire, footfalls, impacts, clock ticks). All clips are synthesized from noise at
// startup (no assets). Cues are driven by polling the boss, its animator and the
// player's health, so no other script needs to call into this one.
//
// Rules: the boss's rewind AudioSource (the first AudioSource on the object) is
// never touched and takes priority; our sources are created in Start, after it.
// Audio pauses while the inventory is open (or a freeze outlasts a hit stop); a short
// hit stop keeps playing so impact cues land during the freeze. Everything goes
// silent on death, disable and rewind/reset.
[DisallowMultipleComponent]
public class ChronovarSound : MonoBehaviour
{
    const int Rate = 22050;
    const float Master = 0.7f;

    static AudioClip growl, roar, wing, claw, fireLoop, foot, impact, tick, counterBreak;

    static readonly int Bite = Animator.StringToHash("chronobite");
    static readonly int Sweep = Animator.StringToHash("chronoSweep");
    static readonly int Lunge = Animator.StringToHash("chronovarlunge");
    static readonly int FlyAttack = Animator.StringToHash("chronovarFlyAttack");
    static readonly int Roar = Animator.StringToHash("chronovarRoar");
    static readonly int DiveBomb = Animator.StringToHash("chronoDiveBomb");
    static readonly int Bomb = Animator.StringToHash("chronoBOMB");
    static readonly int Walk = Animator.StringToHash("ChronovarWalk");
    static readonly int Fly = Animator.StringToHash("chronovflyinh");

    Chronovar boss;
    PlayerSuperclass player;
    // Pitch belongs to the source, so ticks get their own to avoid bending a ringing impact.
    AudioSource rewind, voice, body, fire, crystal, ticker;
    // Local jitter source so foley never consumes UnityEngine.Random gameplay state.
    readonly System.Random jitter = new System.Random(8841);
    const float HitStopGrace = 0.4f; // real seconds; longer freezes are treated as pauses
    float frozenSince = -1f;
    bool paused, silenced, suppressNextHitThud;
    int lastHash = -1, lastBossHealth, lastPhase;
    float lastNorm, lastPlayerHealth, lastRoarTime = -99f, nextTick, fireTarget;

    public int CounterBreakCount { get; private set; }
    public AudioClip CounterBreakClip => counterBreak;

    void Awake()
    {
        boss = GetComponent<Chronovar>();
        if (boss == null) enabled = false;
    }

    void Start()
    {
        if (boss == null) return;
        rewind = GetComponent<AudioSource>(); // boss rewind source, if it has a clip
        BuildClips();
        voice = NewSource(false);
        body = NewSource(false);
        ticker = NewSource(false);
        crystal = NewSource(false);
        crystal.spatialBlend = 0.15f; // keep reflected counter break crisp across the arena
        fire = NewSource(true);
        fire.volume = 0f; // flame fades in from silence; the default volume is 1
        fire.clip = fireLoop;
        Sync();
    }

    void OnEnable() { if (voice != null) Sync(); }

    void OnDisable() { StopAll(); }

    void OnDestroy() { StopAll(); }

    AudioSource NewSource(bool loop)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 0.35f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 20f;
        s.maxDistance = 90f;
        s.dopplerLevel = 0f;
        return s;
    }

    void Sync()
    {
        silenced = false;
        suppressNextHitThud = false;
        lastHash = -1;
        lastNorm = 0f;
        lastBossHealth = boss.currentHealth;
        lastPhase = boss.stateMachine != null ? boss.stateMachine.phase : 1;
        player = boss.player != null ? boss.player.GetComponent<PlayerSuperclass>() : null;
        lastPlayerHealth = player != null ? player.health : 0f;
        fireTarget = 0f;
        nextTick = 0f;
    }

    void StopAll()
    {
        fireTarget = 0f;
        suppressNextHitThud = false;
        if (voice != null && voice.isPlaying) voice.Stop();
        if (body != null && body.isPlaying) body.Stop();
        if (crystal != null && crystal.isPlaying) crystal.Stop();
        if (ticker != null && ticker.isPlaying) ticker.Stop();
        if (fire != null) { if (fire.isPlaying) fire.Stop(); fire.volume = 0f; }
    }

    public void PlayCounterBreak()
    {
        if (crystal == null || paused || silenced) return;
        if (rewind != null && rewind.isPlaying) return;
        if (boss == null || boss.isDead) return;
        BuildClips();
        if (counterBreak == null) return;
        CounterBreakCount++;
        suppressNextHitThud = true;
        // Dedicated source keeps the crystal transient and shard ring from being
        // pitch-warped by overlapping growls, footsteps or clock ticks on body.
        crystal.pitch = 0.98f + 0.04f * Jit();
        crystal.PlayOneShot(counterBreak, 0.95f * Master);
    }

    void Update()
    {
        if (voice == null) return;

        // Inventory (or any freeze outlasting a hit stop) pauses audio. A short
        // timeScale == 0 hit stop does not: its impact cues must sound during the freeze.
        if (Time.timeScale > 0f) frozenSince = -1f;
        else if (frozenSince < 0f) frozenSince = Time.unscaledTime;
        var inv = InventoryController.Instance;
        bool inventoryOpen = inv != null && inv.inventoryUI != null && inv.inventoryUI.activeInHierarchy;
        bool stopped = inventoryOpen || (frozenSince >= 0f && Time.unscaledTime - frozenSince > HitStopGrace);
        if (stopped != paused)
        {
            paused = stopped;
            if (paused) { voice.Pause(); body.Pause(); crystal.Pause(); ticker.Pause(); fire.Pause(); }
            else { voice.UnPause(); body.UnPause(); crystal.UnPause(); ticker.UnPause(); fire.UnPause(); }
        }
        if (paused) return;

        // Rewind owns the soundscape: stay clear until it finishes, then resume fresh.
        if (rewind != null && rewind.isPlaying) { if (!silenced) { StopAll(); silenced = true; } return; }
        if (boss.isDead) { if (!silenced) { StopAll(); silenced = true; } return; }
        if (silenced) Sync();

        // Encounter reset restores health; resync without cues.
        if (boss.currentHealth > lastBossHealth) { StopAll(); Sync(); return; }

        bool playerDown = player != null && player.health <= 0f;
        if (player != null)
        {
            if (player.health < lastPlayerHealth - 0.01f)
            {
                float hurt = Mathf.Clamp01((lastPlayerHealth - player.health) / 30f);
                Play(body, impact, 0.55f + 0.45f * hurt, 1.1f - 0.3f * hurt);
            }
            lastPlayerHealth = player.health;
        }
        if (playerDown) { if (voice.isPlaying || body.isPlaying || ticker.isPlaying || fire.isPlaying) StopAll(); return; }

        if (boss.currentHealth < lastBossHealth)
        {
            if (!suppressNextHitThud) Play(body, claw, 0.6f, 0.55f); // armoured thud when struck
        }
        suppressNextHitThud = false;
        lastBossHealth = boss.currentHealth;

        int phase = boss.stateMachine != null ? boss.stateMachine.phase : 1;
        // Phase 3 gets its roar from the roar animation state.
        if (phase == 2 && lastPhase < 2) Play(voice, roar, 0.9f, 0.95f);
        lastPhase = phase;

        AnimCues();

        if (boss.ActiveHazardCount > 0 && Time.time >= nextTick)
        {
            nextTick = Time.time + 0.45f;
            Play(ticker, tick, 0.5f, 1f);
        }

        FireUpdate();
    }

    void AnimCues()
    {
        Animator anim = boss.anim;
        if (anim == null || !anim.isActiveAndEnabled) { fireTarget = 0f; lastHash = -1; return; }
        AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(0);
        int h = info.shortNameHash;
        float n = info.normalizedTime;
        bool entered = h != lastHash || n < lastNorm - 0.001f;
        float prev = entered ? -0.001f : lastNorm;
        lastHash = h;
        lastNorm = n;

        float intensity = 1f - 0.08f * (lastPhase - 1);
        if (h == Bite)
        {
            if (entered) Play(voice, growl, 0.8f, 1.05f);
            if (Crossed(prev, n, 0.48f)) { Play(body, claw, 0.9f, 0.9f); }
        }
        else if (h == Sweep)
        {
            if (entered) Play(body, wing, 0.8f, 0.7f);
            if (Crossed(prev, n, 0.55f)) Play(body, impact, 0.8f, 0.9f);
        }
        else if (h == Lunge)
        {
            if (entered) Play(voice, growl, 0.9f, 0.9f * intensity);
            if (Crossed(prev, n, 0.25f)) Play(body, claw, 1f, 1f);
            if (Crossed(prev, n, 0.65f)) Play(body, foot, 1f, 0.9f);
        }
        else if (h == FlyAttack)
        {
            if (entered) Play(voice, growl, 0.8f, 0.8f * intensity);
        }
        else if (h == Roar)
        {
            if (entered)
            {
                bool full = Time.time - lastRoarTime > 3f;
                lastRoarTime = Time.time;
                Play(voice, full ? roar : growl, 1f, 0.9f * intensity);
            }
        }
        else if (h == DiveBomb)
        {
            if (entered) Play(body, wing, 1f, 0.6f);
        }
        else if (h == Bomb)
        {
            if (entered)
            {
                Play(body, impact, 1f, 0.7f);
                Play(voice, growl, 0.6f, 0.6f);
            }
        }
        else if (h == Walk)
        {
            if (Mathf.Floor(n * 2f) > Mathf.Floor(prev * 2f)) Play(body, foot, 0.6f, 0.85f + 0.3f * Jit());
        }
        else if (h == Fly)
        {
            if (Mathf.Floor(n) > Mathf.Floor(prev)) Play(body, wing, 0.45f, 0.9f + 0.2f * Jit());
        }

        // Flame only while the breath is actually out (ChronovarFireBreath window).
        fireTarget = h == FlyAttack && n >= 0.18f && n < 0.78f ? 0.6f : 0f;
    }

    void FireUpdate()
    {
        if (fire == null) return;
        fire.volume = Mathf.MoveTowards(fire.volume, fireTarget * Master, Time.deltaTime * 4f);
        if (fireTarget > 0f && !fire.isPlaying) fire.Play();
        else if (fireTarget <= 0f && fire.isPlaying && fire.volume <= 0.01f) fire.Stop();
    }

    static bool Crossed(float prev, float now, float t) { return prev < t && now >= t; }

    void Play(AudioSource s, AudioClip c, float volume, float pitch)
    {
        if (s == null || c == null) return;
        s.pitch = pitch * (0.94f + 0.12f * Jit());
        s.PlayOneShot(c, volume * Master);
    }

    float Jit() { return (float)jitter.NextDouble(); }

    // ---- synthesis ----

    static void BuildClips()
    {
        if (growl != null && roar != null && wing != null && claw != null &&
            fireLoop != null && foot != null && impact != null && tick != null &&
            counterBreak != null) return;
        var r = new System.Random(5150);
        growl = Growl("CV_Growl", 0.75f, 70f, 42f, 26f, r);
        roar = Growl("CV_Roar", 1.8f, 85f, 38f, 18f, r);
        wing = Whoosh("CV_Wing", 0.38f, r);
        claw = Scrape("CV_Claw", 0.26f, r);
        fireLoop = Fire("CV_Fire", 1.2f, r);
        foot = Thud("CV_Foot", 0.3f, 80f, 0.3f, r);
        impact = Thud("CV_Impact", 0.75f, 100f, 0.9f, r);
        tick = Tick("CV_Tick", 0.06f, r);
        counterBreak = CrystalBreak("CV_CounterBreak", 0.48f, r);
    }

    static float Rand(System.Random r) { return (float)(r.NextDouble() * 2.0 - 1.0); }

    static float Soft(float x) { return x / (1f + Mathf.Abs(x)); }

    static AudioClip Make(string name, float[] d)
    {
        var c = AudioClip.Create(name, d.Length, 1, Rate, false);
        c.SetData(d, 0);
        return c;
    }

    // Noise-heavy rasp with a slow amplitude flutter and falling inharmonic rumble.
    static AudioClip Growl(string name, float len, float f0, float f1, float flutter, System.Random r)
    {
        var d = new float[(int)(len * Rate)];
        float ph = 0f, lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / d.Length;
            float f = Mathf.Lerp(f0, f1, t);
            ph += 2f * Mathf.PI * f / Rate;
            lp += 0.22f * (Rand(r) - lp);
            float rumble = Mathf.Sin(ph) + 0.6f * Mathf.Sin(ph * 2.37f) + 0.3f * Mathf.Sin(ph * 3.91f);
            float am = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * flutter * t * len);
            float env = Mathf.Min(1f, t * len / 0.06f) * Mathf.Pow(1f - t, 0.7f);
            d[i] = Soft((0.45f * rumble + 1.6f * lp) * am * env);
        }
        return Make(name, d);
    }

    static AudioClip Whoosh(string name, float len, System.Random r)
    {
        var d = new float[(int)(len * Rate)];
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / d.Length;
            float coef = Mathf.Lerp(0.05f, 0.3f, Mathf.Sin(Mathf.PI * t));
            lp += coef * (Rand(r) - lp);
            float env = Mathf.Sin(Mathf.PI * t);
            d[i] = Soft(lp * 3f * env * env);
        }
        return Make(name, d);
    }

    // High-passed noise in a few sharp grains: scrape / snap.
    static AudioClip Scrape(string name, float len, System.Random r)
    {
        var d = new float[(int)(len * Rate)];
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float n = Rand(r);
            lp += 0.3f * (n - lp);
            float hp = n - lp;
            float env = Mathf.Exp(-t * 22f) * (0.6f + 0.4f * Mathf.Sin(t * 260f));
            d[i] = Soft(hp * 1.6f * env);
        }
        return Make(name, d);
    }

    static AudioClip Fire(string name, float len, System.Random r)
    {
        int count = (int)(len * Rate);
        var d = new float[count];
        float lp = 0f, lp2 = 0f, crackle = 0f;
        int fade = Rate / 20;
        for (int i = 0; i < count; i++)
        {
            float n = Rand(r);
            lp += 0.06f * (n - lp);
            lp2 += 0.35f * (n - lp2);
            if (r.NextDouble() < 0.0012) crackle = 0.6f + 0.4f * (float)r.NextDouble();
            crackle *= 0.985f;
            float v = Soft(lp * 5f + (lp2 - lp) * crackle * 3f);
            // Fade the ends so the loop seam never clicks.
            float edge = Mathf.Min(1f, Mathf.Min(i, count - 1 - i) / (float)fade);
            d[i] = v * edge;
        }
        return Make(name, d);
    }

    // Falling low "thump" plus muffled noise: footfall / impact.
    static AudioClip Thud(string name, float len, float f0, float noiseAmt, System.Random r)
    {
        var d = new float[(int)(len * Rate)];
        float ph = 0f, lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            ph += 2f * Mathf.PI * Mathf.Lerp(f0, 28f, 1f - Mathf.Exp(-t * 10f)) / Rate;
            lp += 0.12f * (Rand(r) - lp);
            float env = Mathf.Exp(-t * (len > 0.5f ? 5f : 11f));
            float click = Mathf.Exp(-t * 90f) * Rand(r);
            d[i] = Soft((Mathf.Sin(ph) * 1.2f + lp * 2.5f * noiseAmt + click * 0.5f * noiseAmt) * env);
        }
        return Make(name, d);
    }

    // Dry noise click, like a clock escapement.
    static AudioClip Tick(string name, float len, System.Random r)
    {
        var d = new float[(int)(len * Rate)];
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float n = Rand(r);
            lp += 0.5f * (n - lp);
            d[i] = (n - lp) * Mathf.Exp(-t * 110f) * 0.9f;
        }
        return Make(name, d);
    }

    // Crisp clock-crystal break: short high-passed snap, bright inharmonic glass
    // partials, and staggered high ringing shard pings.
    static AudioClip CrystalBreak(string name, float len, System.Random r)
    {
        int count = (int)(len * Rate);
        var d = new float[count];
        float[] primaryFreq = { 2120f, 3190f, 4630f, 5870f };
        float[] primaryDecay = { 9.5f, 12.5f, 16f, 21f };
        float[] primaryGain = { 0.42f, 0.32f, 0.24f, 0.16f };

        const int shardCount = 6;
        float[] shardStart = new float[shardCount];
        float[] shardFreq = new float[shardCount];
        float[] shardDecay = new float[shardCount];
        float[] shardGain = new float[shardCount];
        for (int s = 0; s < shardCount; s++)
        {
            shardStart[s] = 0.018f + s * 0.024f + 0.012f * (float)r.NextDouble();
            shardFreq[s] = 3350f + 3850f * (float)r.NextDouble();
            shardDecay[s] = 15f + 13f * (float)r.NextDouble();
            shardGain[s] = 0.2f * (1f - s * 0.11f);
        }

        float lp = 0f;
        int tailFade = Rate / 25;
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / Rate;
            float n = Rand(r);
            lp += 0.55f * (n - lp);
            float snap = (n - lp) * Mathf.Exp(-t * 135f) * 1.15f;

            float ring = 0f;
            for (int p = 0; p < primaryFreq.Length; p++)
            {
                float w = 2f * Mathf.PI * primaryFreq[p] * t;
                ring += Mathf.Sin(w) * Mathf.Exp(-t * primaryDecay[p]) * primaryGain[p];
            }

            float shards = 0f;
            for (int s = 0; s < shardCount; s++)
            {
                float dt = t - shardStart[s];
                if (dt <= 0f) continue;
                float attack = Mathf.Min(1f, dt / 0.002f);
                float env = attack * Mathf.Exp(-dt * shardDecay[s]);
                float w = 2f * Mathf.PI * shardFreq[s] * dt;
                shards += (Mathf.Sin(w) + 0.35f * Mathf.Sin(w * 1.49f)) * env * shardGain[s];
            }

            float fade = Mathf.Min(1f, (count - 1 - i) / (float)tailFade);
            d[i] = Soft((snap + ring + shards) * fade);
        }
        return Make(name, d);
    }
}
