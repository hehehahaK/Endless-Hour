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
    private static readonly Color Gold = new Color(1f, 0.8f, 0.49f);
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
        phaseLabel = Caption(bossMeter.frame, "Phase", null, 23, TextAnchor.MiddleCenter, Gold);
        rewindLabel = Caption(root.transform, "Rewind", boss.hudFont, 36, TextAnchor.MiddleCenter, Gold);
        rewindLabel.rectTransform.anchoredPosition = new Vector2(0f, -205f);
        rewindLabel.text = "THE HOUR REWINDS";
        rewindLabel.enabled = false;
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

    private static Text Caption(Transform parent, string name, Font font, int size, TextAnchor alignment, Color color)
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

    private static RectTransform CreateImage(Transform parent, string name, Color color)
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
    }

    public void ShowRewind()
    {
        rewindUntil = Time.unscaledTime + 1.45f;
        rewindLabel.enabled = true;
        rewindLabel.canvasRenderer.SetAlpha(1f);
    }

    private void ResumeCombat()
    {
        if (speedBeforeInventory > 0f && Time.timeScale == 0f) Time.timeScale = speedBeforeInventory;
        speedBeforeInventory = 0f;
        inventoryWasOpen = false;
    }

    private void OnDisable() => ResumeCombat();
}
