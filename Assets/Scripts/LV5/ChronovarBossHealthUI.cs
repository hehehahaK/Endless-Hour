using UnityEngine;
using UnityEngine.UI;

// Both meters use one screen-space layout in every Chronovar encounter.
public class ChronovarBossHealthUI : MonoBehaviour
{
    private Chronovar boss;
    private PlayerSuperclass player;
    private Meter bossMeter;
    private Meter playerMeter;
    private Text phaseLabel;
    private Text rewindLabel;
    private float rewindUntil;
    private float speedBeforeInventory;
    private bool inventoryWasOpen;
    private int shownPhase;
    private Text titleLabel;
    private Text lineLabel;
    private Text finaleLabel;
    private Image frameImage;
    private CanvasGroup bossGroup;
    private Color frameColor;
    private float introStart = -1f;
    private float pulseUntil;
    private float finaleStart = -1f;
    private const float PulseDuration = 0.6f;
    private const float FinaleDuration = 1.5f;
    private static readonly string[] LoopLines =
    {
        "Another soul, lost between seconds.",
        "You have stood here before.",
        "How many times must I kill you?"
    };
    private static readonly string[] LoopTitles =
    {
        "CHRONOVAR  ·  THE GUARDIAN",
        "CHRONOVAR  ·  THE REMEMBERING",
        "CHRONOVAR  ·  THE UNBOUND"
    };
    // Set by a rewind or the finale; the intro never replays within a scene.
    private bool introDismissed;
    private static readonly Color Gold =new Color(1f, 0.8f, 0.49f);
    private static readonly Color Ivory = new Color(1f, 0.94f, 0.8f);
    public float HealthRatio { get; private set; }

    private void Awake()
    {
        boss = GetComponent<Chronovar>();
        if (boss == null) { enabled = false; return; }

        GameObject root = new GameObject("Chronovar Boss Health", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        bossMeter = new Meter(root.transform, "Chronovar", boss.hudFont, 0.37f, 0.955f);
        AddPhaseTick(bossMeter.track, "Phase 2", boss.phase2Threshold);
        AddPhaseTick(bossMeter.track, "Phase 3", boss.phase3Threshold);
        phaseLabel = Caption(bossMeter.frame, "Phase", null, 25, TextAnchor.MiddleCenter, Ivory);
        Outline(phaseLabel);
        rewindLabel = Caption(root.transform, "Rewind", boss.hudFont, 36, TextAnchor.MiddleCenter, Gold);
        rewindLabel.rectTransform.anchoredPosition = new Vector2(0f, -205f);
        rewindLabel.text = "THE HOUR REWINDS";
        rewindLabel.enabled = false;
        BuildOrnament(root.transform);
        Refresh();

        player = boss.player != null ? boss.player.GetComponent<PlayerSuperclass>() : null;
        if (player == null) return;
        playerMeter = new Meter(root.transform, "Atreus", boss.hudFont, 0.045f, 0.295f);
        // The shared canvas has a legacy heart baked into both images. Retire
        // only that panel, leaving the inventory and other canvas children alone.
        var oldBar = player.healthBarUI;
        if (oldBar != null && oldBar.healthbarfill != null)
        {
            oldBar.enabled = false;
            oldBar.healthbarfill.transform.parent.gameObject.SetActive(false);
            oldBar.healthbarfill = playerMeter.fill;
        }
        RefreshPlayer();
    }

    // Clock ticks, per-loop fractures, centre hub and the intro/finale text. All
    // decoration is non-interactive and lives inside the existing boss frame.
    private void BuildOrnament(Transform root)
    {
        RectTransform track = bossMeter.track;
        for (int i = 1; i <= 9; i++)
        {
            float x = i / 10f;
            if (Mathf.Abs(x - boss.phase2Threshold) < 0.02f || Mathf.Abs(x - boss.phase3Threshold) < 0.02f) continue;
            bool major = i == 5;
            AddMinorTick(track, x, 0f, major ? 9f : 6f);
            AddMinorTick(track, x, 1f, major ? 9f : 6f);
        }
        float[] crackAt = { 0.18f, 0.52f, 0.81f, 0.34f };
        int cracks = Mathf.Clamp((boss.LoopNumber - 1) * 2, 0, crackAt.Length);
        for (int i = 0; i < cracks; i++) AddCrack(track, crackAt[i], i % 2 == 0 ? 1f : -1f);

        var hub = CreateImage(bossMeter.frame, "Clock Hub", new Color(1f, 0.79f, 0.43f));
        hub.anchorMin = hub.anchorMax = new Vector2(0.5f, 0f);
        hub.sizeDelta = Vector2.one * 11f;
        hub.anchoredPosition = new Vector2(0f, -3f);
        hub.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Stretch(CreateImage(hub, "Inlay", new Color(0.22f, 0.035f, 0.06f)), 3f);

        frameImage = bossMeter.frame.GetComponent<Image>();
        frameColor = frameImage.color;
        bossGroup = bossMeter.frame.gameObject.AddComponent<CanvasGroup>();
        bossGroup.interactable = false;
        bossGroup.blocksRaycasts = false;

        titleLabel = Caption(root, "Boss Title", boss.hudFont, 30, TextAnchor.MiddleCenter, Ivory);
        SetText(titleLabel, LoopTitles[Mathf.Clamp(boss.LoopNumber, 1, LoopTitles.Length) - 1]);
        lineLabel = Caption(root, "Boss Line", boss.hudFont, 28, TextAnchor.MiddleCenter, Ivory);
        Outline(lineLabel);
        SetText(lineLabel, LoopLines[Mathf.Clamp(boss.LoopNumber, 1, LoopLines.Length) - 1]);
        finaleLabel = Caption(root, "Final Words", boss.hudFont, 36, TextAnchor.MiddleCenter, Gold);
        SetText(finaleLabel, "At last… the hour moves.");
        // Centre every caption under the boss meter (not the whole screen) so
        // none reach the player's bar, and stack them below the meter's bottom edge.
        titleLabel.rectTransform.anchoredPosition = new Vector2(0f, -150f);
        lineLabel.rectTransform.anchoredPosition = new Vector2(0f, -195f);
        finaleLabel.rectTransform.anchoredPosition = new Vector2(0f, -205f);
        foreach (Text caption in new[] { titleLabel, lineLabel, finaleLabel, rewindLabel })
        {
            caption.rectTransform.anchorMin = new Vector2(0.37f, 1f);
            caption.rectTransform.anchorMax = new Vector2(0.955f, 1f);
        }
        titleLabel.enabled = lineLabel.enabled = finaleLabel.enabled = false;
    }

    // Fonts without the middle dot / ellipsis / accents fall back to the built-in
    // font, then to plain ASCII, rather than rendering empty boxes.
    private static void SetText(Text label, string value)
    {
        if (!Covers(label.font, value))
        {
            label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (!Covers(label.font, value))
                value = value.Replace("·", "-").Replace("…", "...");
        }
        label.text = value;
    }

    private static bool Covers(Font font, string value)
    {
        if (font == null) return false;
        font.RequestCharactersInTexture(value);
        foreach (char c in value)
            if (c > 127 && !font.HasCharacter(c)) return false;
        return true;
    }

    private static void AddMinorTick(RectTransform track, float x, float edge, float height)
    {
        RectTransform tick = CreateImage(track, "Minute Tick", new Color(1f, 0.88f, 0.59f, 0.45f));
        tick.anchorMin = tick.anchorMax = new Vector2(x, edge);
        tick.pivot = new Vector2(0.5f, edge);
        tick.anchoredPosition = Vector2.zero;
        tick.sizeDelta = new Vector2(1.5f, height);
    }

    // A two-segment zigzag: dark break with a faint gold edge.
    private static void AddCrack(RectTransform track, float x, float lean)
    {
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1f : -1f;
            RectTransform dark = CreateImage(track, "Crack", new Color(0.03f, 0.01f, 0.04f, 0.95f));
            dark.anchorMin = dark.anchorMax = new Vector2(x, 0.5f);
            dark.anchoredPosition = new Vector2(1.2f * i * lean, 5f * side);
            dark.sizeDelta = new Vector2(2.5f, 11f);
            dark.localRotation = Quaternion.Euler(0f, 0f, lean * side * 22f);
            RectTransform edge = CreateImage(dark, "Crack Edge", new Color(1f, 0.82f, 0.45f, 0.5f));
            edge.anchorMin = Vector2.zero;
            edge.anchorMax = new Vector2(0f, 1f);
            edge.pivot = new Vector2(1f, 0.5f);
            edge.sizeDelta = new Vector2(1f, 0f);
            edge.anchoredPosition = Vector2.zero;
        }
    }

    private static float Window(float t, float a, float b, float c, float d)
    {
        return Mathf.Clamp01((t - a) / (b - a)) * Mathf.Clamp01((d - t) / (d - c));
    }

    private static void SetAlpha(Text text, float alpha)
    {
        text.enabled = alpha > 0.001f;
        text.canvasRenderer.SetAlpha(alpha);
    }

    private void UpdateDecor()
    {
        float now = Time.unscaledTime;
        if (introStart < 0f) introStart = now;
        float t = now - introStart;
        if (t < 6.5f && !introDismissed)
        {
            SetAlpha(titleLabel, Window(t, 0.4f, 1f, 3.2f, 4f));
            SetAlpha(lineLabel, Window(t, 2f, 2.7f, 5.5f, 6.4f));
        }
        else if (titleLabel.enabled || lineLabel.enabled)
        {
            SetAlpha(titleLabel, 0f);
            SetAlpha(lineLabel, 0f);
        }

        float pulse = Mathf.Clamp01((pulseUntil - now) / PulseDuration);
        frameImage.color = Color.Lerp(frameColor, new Color(1f, 0.95f, 0.75f), pulse);
        phaseLabel.rectTransform.localScale = Vector3.one * (1f + 0.15f * pulse);

        if (finaleStart >= 0f)
        {
            float f = now - finaleStart;
            finaleLabel.canvasRenderer.SetAlpha(Mathf.Clamp01(f / 0.4f));
            bossGroup.alpha = Mathf.Lerp(1f, 0.3f, Mathf.SmoothStep(0f, 1f, f / FinaleDuration));
        }
    }

    // Called from Chronovar.Die on the last loop, alongside the dissolution.
    public void ShowFinale()
    {
        if (finaleLabel == null || finaleStart >= 0f) return;
        finaleStart = Time.unscaledTime;
        rewindUntil = 0f;
        introDismissed = true;
        rewindLabel.enabled = false;
        // LateUpdate can run this same frame with f=0; UpdateDecor only fades alpha, so it stays enabled.
        finaleLabel.enabled = true;
        finaleLabel.canvasRenderer.SetAlpha(0f);
        SetAlpha(titleLabel, 0f);
        SetAlpha(lineLabel, 0f);
        introStart = finaleStart - 100f;
    }

    private sealed class Meter
    {
        public readonly RectTransform frame;
        public readonly RectTransform track;
        public readonly Image fill;
        private readonly RectTransform trail;
        private readonly Text value;
        private float previous = -1f;
        private float trailStart;
        private float holdUntil;
        private int shownHealth = -1;
        private int shownMax = -1;

        public Meter(Transform parent, string title, Font font, float left, float right)
        {
            frame = CreateImage(parent, title + " Frame", new Color(0.87f, 0.63f, 0.33f));
            frame.anchorMin = new Vector2(left, 1f);
            frame.anchorMax = new Vector2(right, 1f);
            frame.pivot = new Vector2(0.5f, 1f);
            frame.anchoredPosition = new Vector2(0f, -78f);
            frame.sizeDelta = new Vector2(0f, 24f);
            track = CreateImage(frame, "Background", new Color(0.095f, 0.048f, 0.075f));
            Stretch(track, 2f);
            trail = CreateImage(track, "Damage Trail", Gold);
            Stretch(trail, 2f);
            fill = CreateImage(track, "Health Fill", Color.white).GetComponent<Image>();
            Stretch(fill.rectTransform, 2f);
            var shine = CreateImage(track, "Highlight", new Color(1f, 1f, 1f, 0.22f));
            Stretch(shine, 2f);
            shine.anchorMin = new Vector2(0f, 0.66f);
            AddCap(frame, 0f);
            AddCap(frame, 1f);
            Caption(frame, title, font, 34, TextAnchor.MiddleLeft, Ivory).text = title.ToUpperInvariant();
            value = Caption(frame, "Health", null, 24, TextAnchor.MiddleRight, Ivory);
        }

        public void Show(int hp, int max, float ratio, Color tint)
        {
            if (hp != shownHealth || max != shownMax)
            {
                value.text = $"{hp} / {max}";
                shownHealth = hp;
                shownMax = max;
            }
            if (previous != ratio)
            {
                if (ratio > previous) SetWidth(trail, ratio);
                else
                {
                    trailStart = trail.anchorMax.x;
                    holdUntil = Time.unscaledTime + 0.12f;
                }
                SetWidth(fill.rectTransform, ratio);
                previous = ratio;
            }
            fill.color = tint;
            if (trail.anchorMax.x > ratio && Time.unscaledTime >= holdUntil)
                SetWidth(trail, Mathf.SmoothStep(trailStart, ratio, (Time.unscaledTime - holdUntil) / 0.35f));
        }

        private static void SetWidth(RectTransform rect, float ratio)
        {
            rect.anchorMax = new Vector2(ratio, 1f);
            rect.offsetMin = new Vector2(2f, 2f);
            rect.offsetMax = new Vector2(2f - 4f * ratio, -2f);
        }
    }

    internal static Text Caption(Transform parent, string name, Font font, int size, TextAnchor alignment, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font != null ? font : Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        var rect = text.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 3f);
        rect.sizeDelta = new Vector2(0f, 50f);
        var shadow = go.GetComponent<Shadow>();
        shadow.effectColor = new Color(0.03f, 0.01f, 0.04f, 0.95f);
        shadow.effectDistance = new Vector2(1f, -2f);
        return text;
    }

    // Small text over the bright sky needs a dark edge on every side, not only a drop shadow.
    private static void Outline(Text text)
    {
        var edge = text.gameObject.AddComponent<Outline>();
        edge.effectColor = new Color(0.03f, 0.01f, 0.04f, 0.9f);
        edge.effectDistance = new Vector2(1.5f, 1.5f);
    }

    private static void AddCap(RectTransform panel, float side)
    {
        var cap = CreateImage(panel, "Gold end cap", new Color(1f, 0.79f, 0.43f));
        cap.anchorMin = cap.anchorMax = new Vector2(side, 0.5f);
        cap.sizeDelta = Vector2.one * 21f;
        cap.anchoredPosition = Vector2.zero;
        cap.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Stretch(CreateImage(cap, "Inlay", new Color(0.22f, 0.035f, 0.06f)), 4f);
    }

    private static void AddPhaseTick(RectTransform background, string name, float threshold)
    {
        RectTransform tick = CreateImage(background, name, new Color(1f, 0.88f, 0.59f));
        tick.anchorMin = tick.anchorMax = new Vector2(Mathf.Clamp01(threshold), 0f);
        tick.pivot = new Vector2(0.5f, 0f);
        tick.anchoredPosition = Vector2.zero;
        tick.sizeDelta = new Vector2(4f, 20f);
    }

    internal static RectTransform CreateImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        go.GetComponent<Image>().raycastTarget = false;
        return go.GetComponent<RectTransform>();
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    public void Refresh()
    {
        if (boss == null || bossMeter == null) return;
        int phase = boss.stateMachine != null ? boss.stateMachine.phase : 1;
        if (phase != shownPhase)
        {
            if (shownPhase > 0 && phase > shownPhase) pulseUntil = Time.unscaledTime + PulseDuration;
            shownPhase = phase;
            phaseLabel.text = $"LOOP  {boss.LoopNumber} / 3    ·    PHASE  {phase}";
        }
        HealthRatio = Mathf.Clamp01((float)boss.currentHealth / Mathf.Max(1, boss.maxHealth));
        Color tint = phase >= 3 ? new Color(0.82f, 0.29f, 0.88f) :
            phase == 2 ? new Color(0.93f, 0.17f, 0.28f) : new Color(1f, 0.35f, 0.1f);
        bossMeter.Show(boss.currentHealth, boss.maxHealth, HealthRatio, tint);
    }

    private void RefreshPlayer()
    {
        if (player == null) return;
        float ratio = player.maxHealth > 0f ? Mathf.Clamp01(player.health / player.maxHealth) : 0f;
        playerMeter.Show(Mathf.CeilToInt(player.health), Mathf.CeilToInt(player.maxHealth), ratio,
            ratio <= 0.25f ? new Color(1f, 0.2f, 0.22f) : new Color(0.17f, 0.84f, 0.72f));
    }

    private void LateUpdate()
    {
        var inventory = InventoryController.Instance;
        bool open = inventory != null && inventory.inventoryUI != null && inventory.inventoryUI.activeInHierarchy;
        if (open && !inventoryWasOpen)
        {
            // An overlapping hit stop must finish before we take ownership of the pause.
            HitStop6.CancelFor(gameObject);
            speedBeforeInventory = Time.timeScale;
            Time.timeScale = 0f;
            inventoryWasOpen = true;
        }
        else if (!open && inventoryWasOpen) ResumeCombat();

        if (rewindLabel.enabled)
        {
            float remaining = rewindUntil - Time.unscaledTime;
            rewindLabel.canvasRenderer.SetAlpha(Mathf.Clamp01(remaining / 0.45f));
            rewindLabel.enabled = remaining > 0f;
        }
        Refresh();
        RefreshPlayer();
        UpdateDecor();
    }

    public void ShowRewind()
    {
        introDismissed = true;
        if (titleLabel != null) { SetAlpha(titleLabel, 0f); SetAlpha(lineLabel, 0f); }
        rewindUntil = Time.unscaledTime + 1.45f;
        rewindLabel.enabled = true;
        rewindLabel.canvasRenderer.SetAlpha(1f);
    }

    public void ClearPausedSlow(float slow, float normal)
    {
        if (inventoryWasOpen && Mathf.Approximately(speedBeforeInventory,slow)) speedBeforeInventory = normal;
    }

    private void ResumeCombat()
    {
        if (speedBeforeInventory > 0f && Time.timeScale == 0f) Time.timeScale = speedBeforeInventory;
        speedBeforeInventory = 0f;
        inventoryWasOpen = false;
    }

    private void OnDisable() => ResumeCombat();
}
