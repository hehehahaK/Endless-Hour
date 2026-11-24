using UnityEngine;
using UnityEngine.UI;

// Runtime-created UI keeps all Level 5 boss scenes consistent and avoids another
// scene-only Inspector dependency. It can later be replaced by final authored art.
public class ChronovarBossHealthUI : MonoBehaviour
{
    private Chronovar boss;
    private Canvas canvas;
    private Image fill;
    private RectTransform fillRect;
    private RectTransform trail;
    private Text label;
    private const float TrailDelay = 0.12f;
    private const float TrailDuration = 0.35f;
    private float trailStartTime;
    private float trailStartRatio;
    private int displayedHealth;
    private int displayedMax;
    private int displayedPhase;
    private bool displayedEnrage;
    private bool initialized;

    public float HealthRatio { get; private set; } = 1f;

    private void Awake()
    {
        boss = GetComponent<Chronovar>();
        if (boss == null)
        {
            enabled = false;
            return;
        }
        Build();
    }

    private void Build()
    {
        GameObject root = new GameObject("Chronovar Boss Health", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform panel = CreateImage(root.transform, "Frame", new Color(0.88f, 0.67f, 0.35f));
        panel.anchorMin = new Vector2(0.18f, 1f);
        panel.anchorMax = new Vector2(0.82f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.anchoredPosition = new Vector2(0f, -64f);
        panel.sizeDelta = new Vector2(0f, 20f);

        RectTransform background = CreateImage(panel, "Background", new Color(0.16f, 0.04f, 0.025f, 1f));
        Stretch(background, 2f);
        AddCap(panel, 0f);
        AddCap(panel, 1f);
        trail = CreateImage(background, "Damage Trail", new Color(1f, 0.76f, 0.36f));
        Stretch(trail, 0f);
        fillRect = CreateImage(background, "Health Fill", new Color(0.95f, 0.2f, 0.04f, 1f));
        Stretch(fillRect, 0f);
        fill = fillRect.GetComponent<Image>();
        AddPhaseTick(background, "Phase 2", boss.phase2Threshold);
        AddPhaseTick(background, "Phase 3", boss.phase3Threshold);

        GameObject textObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(panel, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = Vector2.one;
        textRect.pivot = new Vector2(0.5f, 0f);
        textRect.anchoredPosition = Vector2.zero;
        textRect.sizeDelta = new Vector2(0f, 43f);
        label = textObject.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = 28;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(1f, 0.91f, 0.72f);
        label.raycastTarget = false;
        Outline outline = textObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.09f, 0.02f, 0.03f, 0.95f);
        outline.effectDistance = new Vector2(2f, -2f);
        Refresh();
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
        tick.sizeDelta = new Vector2(4f, 16f);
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
        if (boss == null || fill == null) return;
        int phase = boss.stateMachine != null ? boss.stateMachine.phase : 1;
        if (initialized && displayedHealth == boss.currentHealth && displayedMax == boss.maxHealth &&
            displayedPhase == phase && displayedEnrage == boss.isEnraged) return;

        float ratio = boss.maxHealth > 0 ? Mathf.Clamp01((float)boss.currentHealth / boss.maxHealth) : 0f;
        if (!initialized || ratio > HealthRatio || displayedMax != boss.maxHealth)
        {
            // Healing and encounter resets should never leave a phantom damage segment.
            trail.anchorMax = new Vector2(ratio, 1f);
        }
        else if (ratio < HealthRatio)
        {
            trailStartRatio = trail.anchorMax.x;
            trailStartTime = Time.unscaledTime + TrailDelay;
        }
        HealthRatio = ratio;
        // Resizing the RectTransform works even without a source sprite, unlike
        // Image.fillAmount which can silently render as a full simple image.
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(HealthRatio, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        fill.color = boss.isEnraged || phase >= 3 ? new Color(0.74f, 0.09f, 0.78f)
            : phase == 2 ? new Color(0.85f, 0.08f, 0.18f) : new Color(0.95f, 0.2f, 0.04f);
        displayedHealth = boss.currentHealth;
        displayedMax = boss.maxHealth;
        displayedPhase = phase;
        displayedEnrage = boss.isEnraged;
        initialized = true;
        string numeral = phase == 3 ? "III" : phase == 2 ? "II" : "I";
        label.text = $"CHRONOVAR    {numeral}     <size=22>{displayedHealth} / {displayedMax}</size>";
    }

    private void LateUpdate()
    {
        Refresh();
        if (trail == null || trail.anchorMax.x <= HealthRatio || Time.unscaledTime < trailStartTime) return;
        float progress = (Time.unscaledTime - trailStartTime) / TrailDuration;
        trail.anchorMax = new Vector2(Mathf.SmoothStep(trailStartRatio, HealthRatio, progress), 1f);
    }

    private void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }
}
