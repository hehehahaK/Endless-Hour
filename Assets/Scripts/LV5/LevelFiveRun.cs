using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static ChronovarBossHealthUI;

// Lives until the arena scene unloads. Only a completed transition may carry a run into another loop.
public sealed class LevelFiveRun : MonoBehaviour
{
    const string UnlockKey = "EndlessHour.LV5.Nightmare";
    public const string FirstScene = "LV5Scene1Final";
    static int expectedLoop, deaths, counters;
    static float seconds;
    static bool completeRoute, startNightmare;
    public static bool Nightmare { get; private set; }
    public static bool Showing { get; private set; }
    public static void Counter() => counters++;
    static string LastHit;
    public static void Hit(PlayerSuperclass target, int damage, string line)
    {
        LastHit = line;
        target.TakeDamage(damage);
        LastHit = null;
    }
    Chronovar boss;
    SpriteRenderer hero;
    static Sprite heroArt;
    // Painted portrait when imported, else the live gameplay frame.
    Sprite HeroPose => heroArt ? heroArt : hero ? hero.sprite : null;
    // The results screen asked for another run instead of the next level.
    public bool Replay { get; private set; }
    bool frozen, paused;
    KeyCode armed;
    Text pauseText;
    float speed, hintUntil;
    Text banner;
    int loop;
    public static string Rank(int losses, int perfect, float time)
    {
        float score = time + losses * 40 - Mathf.Min(perfect, 10) * 4;
        return losses == 0 && perfect >= 3 && score <= 160 ? "S" :
            score <= 210 ? "A" : score <= 300 ? "B" : "C";
    }

    public void Begin(Chronovar owner)
    {
        boss = owner;
        loop = boss.LoopNumber;
        HourScore.Cue(loop == 1 ? 0 : loop);
        if (loop == 1 || expectedLoop != loop)
        {
            deaths = counters = 0;
            seconds = 0;
            completeRoute = loop == 1;
            Nightmare = loop == 1 && startNightmare;
        }
        startNightmare = false;
        expectedLoop = 0;
        LastHit = null;
        hero = boss.player.GetComponentInChildren<SpriteRenderer>();
        if (!heroArt) heroArt = Resources.Load<Sprite>("Level5Art/Atreus-hero");
        if (loop > 1 && Nightmare) Harden();
    }

    void Harden()
    {
        boss.maxHealth = boss.currentHealth = Mathf.RoundToInt(boss.maxHealth * 1.35f);
        boss.moveSpeed *= 1.25f;
        boss.attackDamage += 5;
        boss.lavaDamage += 5;
        boss.diveBombDamage += 5;
        if (boss.fireBreath) boss.fireBreath.damage += 5;
    }

    void Freeze()
    {
        if (frozen) return;
        hintUntil = 0f;
        HitStop6.CancelFor(gameObject);
        speed = Time.timeScale;
        Time.timeScale = 0;
        frozen = Showing = true;
    }

    void Resume()
    {
        if (!frozen) return;
        if (Time.timeScale == 0) Time.timeScale = speed;
        frozen = Showing = paused = false;
        if (banner) banner.enabled = false;
        if (pauseText) pauseText.transform.parent.gameObject.SetActive(false);
    }

    static bool InventoryOpen
    {
        get
        {
            var inventory = InventoryController.Instance;
            return inventory && inventory.inventoryUI && inventory.inventoryUI.activeInHierarchy;
        }
    }

    void Pause()
    {
        if (frozen || InventoryOpen || !boss || boss.isDead) return;
        Freeze();
        paused = true;
        armed = KeyCode.None;
        if (banner) banner.enabled = false;
        ShowPause();
    }

    // Losing the window should not cost a life. The editor is exempt so clicking
    // the Inspector, or running tests in the background, does not stop the fight.
    void OnApplicationFocus(bool focused)
    {
        if (!focused && !Application.isEditor) Pause();
    }

    void ShowPause()
    {
        if (!pauseText)
        {
            pauseText = Panel("Pause menu", "Pause choices", 640);
            Backdrop(pauseText);
            pauseText.rectTransform.anchorMin = new Vector2(.05f, .15f);
            pauseText.rectTransform.anchorMax = new Vector2(.95f, .85f);
            pauseText.lineSpacing = 1.5f;
        }
        pauseText.transform.parent.gameObject.SetActive(true);
        pauseText.text = "PAUSED\n\nESC    /    RESUME\n" +
            (armed == KeyCode.R ? "PRESS R AGAIN TO RESTART FROM LOOP 1" : "R    /    RESTART LEVEL 5") +
            (!NightmareUnlocked ? "" : armed == KeyCode.N ? "\nPRESS N AGAIN TO RESTART FROM LOOP 1" :
                Nightmare ? "\nN    /    RESTART IN NORMAL" : "\nN    /    RESTART IN NIGHTMARE") +
            (armed == KeyCode.Q ? "\nPRESS Q AGAIN TO QUIT" : "\nQ    /    QUIT GAME");
    }

    // Anything that throws the run away takes a second press of the same key.
    void Choose(KeyCode key)
    {
        if (key == KeyCode.Escape) { Resume(); return; }
        if (armed != key) { armed = key; ShowPause(); return; }
        if (key == KeyCode.Q) Quit();
        else Restart(key == KeyCode.N ? !Nightmare : Nightmare);
    }

    void Restart(bool nightmare)
    {
        Resume();
        // Ends any perfect-dodge slow motion, which would otherwise outlive the scene.
        var actor = boss && boss.player ? boss.player.GetComponent<PlayerSuperclass>() : null;
        if (actor) actor.enabled = false;
        startNightmare = nightmare;
        SceneManager.LoadScene(FirstScene);
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnDisable() => Resume();

    Text Banner()
    {
        if (banner) return banner;
        banner = Panel("Hour inscription", "Inscription", 650);
        var rect = banner.rectTransform;
        rect.anchorMin = new Vector2(.05f, .02f);
        rect.anchorMax = new Vector2(.95f, .16f);
        return banner;
    }

    Text Panel(string title, string label, int order)
    {
        var panel = new GameObject(title, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        panel.transform.SetParent(transform, false);
        var canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = panel.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = .5f;
        var text = Caption(panel.transform, label, null, 32, TextAnchor.MiddleCenter, new Color(1,.84f,.58f));
        text.rectTransform.sizeDelta = text.rectTransform.anchoredPosition = Vector2.zero;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 14;
        text.resizeTextMaxSize = 32;
        return text;
    }

    static void Backdrop(Text screen)
    {
        var bg = CreateImage(screen.transform.parent, "Midnight", new Color(.035f,.018f,.08f,.96f));
        bg.anchorMin = Vector2.zero;
        bg.anchorMax = Vector2.one;
        bg.sizeDelta = Vector2.zero;
        bg.SetAsFirstSibling();
    }

    IEnumerator Start()
    {
        if (!boss || boss.isDead) yield break;
        if (loop == 3)
        {
            var hint = Banner();
            hint.enabled = true;
            hint.text = "GHOST ECHO     •     Q on gold: Counter";
            hintUntil = Time.unscaledTime + 3.5f;
            yield break;
        }
        if (loop != 1) yield break;
        Freeze();
        bool unlocked = NightmareUnlocked;
        Banner().text = Nightmare ? "NIGHTMARE  (N: Normal)     •     J / LMB: Attack     •     SHIFT / F: Dodge" : unlocked
            ? "NORMAL  (N: Nightmare)     •     J / LMB: Attack     •     SHIFT / F: Dodge"
            : "J / LMB: Attack     •     SHIFT / F: Dodge     •     Hold SHIFT: Sprint";
        yield return HourCinema.Play(transform, 0, boss.spriteRenderer.sprite, HeroPose);
        HourScore.Cue(1);
        if (Nightmare && boss) Harden();
        Resume();
    }

    static readonly KeyCode[] PauseKeys = { KeyCode.Escape, KeyCode.R, KeyCode.N, KeyCode.Q };

    void Update()
    {
        if (hintUntil > 0f && !frozen && Time.unscaledTime >= hintUntil)
        {
            hintUntil = 0f;
            if (banner) banner.enabled = false;
        }
        if (!boss || boss.isDead) return;
        if (paused)
        {
            foreach (KeyCode key in PauseKeys)
                if (Input.GetKeyDown(key) && (key != KeyCode.N || NightmareUnlocked)) { Choose(key); break; }
            return;
        }
        if (!frozen && Input.GetKeyDown(KeyCode.Escape))
        {
            if (InventoryOpen) InventoryController.Instance.ToggleInventory();
            else Pause();
        }
        if (!frozen && Time.timeScale > 0) seconds += Time.unscaledDeltaTime;
        if (frozen && loop == 1 && deaths == 0 && Input.GetKeyDown(KeyCode.N) && NightmareUnlocked)
        {
            Nightmare = !Nightmare;
            Banner().text = Nightmare ? "NIGHTMARE     •     N: Normal" : "NORMAL     •     N: Nightmare";
        }
    }

    public IEnumerator Lost()
    {
        if (frozen) yield break;
        deaths++;
        Freeze();
        var label = Banner();
        label.enabled = true;
        label.text = "CHRONOVAR    /    DEATH " + deaths + "\n" +
            (LastHit ?? "Even your shadow knows when to run.");
        LastHit = null;
        yield return HourCinema.Play(transform, 3, boss.spriteRenderer.sprite, HeroPose);
        Resume();
    }

    IEnumerator Credits(Text screen)
    {
        var root = (RectTransform)screen.transform.parent;
        screen.enabled = false;
        Color brass = new Color(1f,.77f,.43f);
        Color blue = new Color(.55f,.92f,1f);
        var roll = CreateImage(root, "End credits", Color.clear);
        roll.anchorMin = new Vector2(0,.5f);
        roll.anchorMax = new Vector2(1,.5f);
        roll.sizeDelta = Vector2.zero;
        var ink = roll.gameObject.AddComponent<CanvasGroup>();
        Text Line(Transform parent, string words, float y, int size, Color color)
        {
            var label = Caption(parent, "Credit", null, size, TextAnchor.MiddleCenter, color);
            label.text = words;
            label.rectTransform.pivot = Vector2.one * .5f;
            label.rectTransform.anchoredPosition = new Vector2(0,y);
            label.rectTransform.sizeDelta = new Vector2(-80,size*1.5f);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = size;
            return label;
        }
        Line(roll, "E N D L E S S     H O U R", 270, 52, brass);
        Line(roll, "A GAME BY GROUP 1", 195, 23, Color.white);
        Line(roll, "V     /     THE GUARDIAN OF THE HOUR", 80, 22, brass);
        Line(roll, "Atreus     •     Chronovar", 24, 36, Color.white);
        if (HourScore.Available)
        {
            Line(roll, "MUSIC     /     SCOTT BUCKLEY", -90, 22, brass);
            Line(roll, "The Summoning     •     Juggernaut     •     Goliath     •     Fate and Fortune", -145, 26, Color.white);
            Line(roll, "www.scottbuckley.com.au     /     CC BY 4.0     /     creativecommons.org/licenses/by/4.0/", -190, 19, Color.white);
            Line(roll, "Looped and crossfaded for gameplay", -225, 17, Color.white);
        }
        else Line(roll, "Thank you for playing.", -150, 30, Color.white);
        var ending = Line(roll, "T H E    E N D", -365, 42, brass);
        var seam = CreateImage(root, "Hairline fracture", blue);
        seam.sizeDelta = Vector2.zero;
        var speaker = Line(root, "???", 44-root.rect.height*.5f, 30, blue);
        var voice = Line(root, "You missed one.", -32-root.rect.height*.5f, 45, Color.white);
        speaker.enabled = voice.enabled = false;
        float start = -root.rect.height*.5f-300;
        for (float t=0;t<9;t+=Time.unscaledDeltaTime)
        {
            roll.anchoredPosition = new Vector2(0,Mathf.Lerp(start,365,Mathf.SmoothStep(0,1,t/8.7f)));
            if (t>.4f && Input.GetKeyDown(KeyCode.Escape)) break;
            yield return null;
        }
        HourScore.Silence();
        for (float t=0;t<3.6f;t+=Time.unscaledDeltaTime)
        {
            float split = Mathf.SmoothStep(0,1,t/.85f);
            roll.anchoredPosition = new Vector2(Mathf.Sin(55*t)*12*(1-split),365-580*split);
            ending.text = t < .26f ? "T H E    E N D" : "T H E    E N D  ?";
            ink.alpha = 1-split;
            seam.sizeDelta = new Vector2(root.rect.width*split, 4*(1-split));
            speaker.enabled = t>.55f;
            voice.enabled = t>1.28f;
            float fade = Mathf.SmoothStep(0,1,(t-.55f)/.55f)*(1-Mathf.SmoothStep(0,1,(t-3f)/.6f));
            speaker.canvasRenderer.SetAlpha(fade);
            voice.canvasRenderer.SetAlpha(fade * Mathf.SmoothStep(0,1,(t-1.28f)/.25f));
            if (t>1.3f && Input.GetKeyDown(KeyCode.Escape)) break;
            yield return null;
        }
    }


    public IEnumerator Victory(Sprite pose)
    {
        // Opened while he dissolved, it would stay open and pause the next loop.
        if (InventoryOpen) InventoryController.Instance.ToggleInventory();
        Freeze();
        Sprite player = HeroPose;
        if (loop == 2) yield return HourCinema.Play(transform, 1, pose, player);
        if (loop == 3)
        {
            yield return HourCinema.Play(transform, 2, pose, player);
            var screen = ShowResults(UnlockNightmare());
            // Longer when there is a choice to read.
            float wait = NightmareUnlocked ? 12f : 6f;
            for (float t = 0; t < wait && !Input.GetKeyDown(KeyCode.Escape); t += Time.unscaledDeltaTime)
            {
                if (NightmareUnlocked && Input.GetKeyDown(KeyCode.N)) { Replay = startNightmare = true; break; }
                yield return null;
            }
            if (!Replay) yield return Credits(screen);
            Resume();
        }
        expectedLoop = loop < 3 ? loop + 1 : 0;
    }

    static bool NightmareUnlocked => PlayerPrefs.GetInt(UnlockKey) == 1;

    static bool UnlockNightmare()
    {
        if (!completeRoute || PlayerPrefs.GetInt(UnlockKey) != 0) return false;
        PlayerPrefs.SetInt(UnlockKey, 1);
        PlayerPrefs.Save();
        return true;
    }

    Text ShowResults(bool unlock)
    {
        bool secret = completeRoute && deaths == 0;
        var screen = Banner();
        screen.enabled = true;
        Backdrop(screen);
        screen.rectTransform.anchorMin = new Vector2(.05f,.15f);
        screen.rectTransform.anchorMax = new Vector2(.95f,.85f);
        screen.supportRichText = true;
        screen.text = (secret ? "<color=#A5F4E8>THE UNBROKEN HOUR</color>\nChronovar opens his eye. No chain binds him.\nFor the first time, he walks beside you.\n\n" : "") +
            (Nightmare ? "NIGHTMARE" : completeRoute ? "THE HOUR BREAKS" : "PRACTICE") +
            "\n<size=72>" + Rank(deaths,counters,seconds) + "</size>\n" +
            $"{(int)seconds / 60:00}:{(int)seconds % 60:00}     /     {deaths} DEATHS     /     {counters} COUNTERS" +
            (unlock ? "\n\nNIGHTMARE UNLOCKED" : "") +
            (NightmareUnlocked ? "\n\nN    /    PLAY AGAIN IN NIGHTMARE" : "") +
            "\n\n<size=20>ESC    /    CONTINUE</size>";
        return screen;
    }
}
