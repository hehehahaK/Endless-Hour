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
    private Text label;

    public float HealthRatio { get; private set; } = 1f;

    private void Awake()
    {
        boss = GetComponent<Chronovar>();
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

        RectTransform panel = CreateImage(root.transform, "Frame", new Color(0.035f, 0.02f, 0.02f, 0.92f));
        panel.anchorMin = new Vector2(0.18f, 1f);
        panel.anchorMax = new Vector2(0.82f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.anchoredPosition = new Vector2(0f, -28f);
        panel.sizeDelta = new Vector2(0f, 24f);

        RectTransform background = CreateImage(panel, "Background", new Color(0.16f, 0.04f, 0.025f, 1f));
        Stretch(background, 3f);
        fillRect = CreateImage(background, "Health Fill", new Color(0.95f, 0.2f, 0.04f, 1f));
        Stretch(fillRect, 0f);
        fill = fillRect.GetComponent<Image>();

        GameObject textObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(panel, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        Stretch(textRect, 0f);
        label = textObject.GetComponent<Text>();
        label.font = Font.CreateDynamicFontFromOSFont("Arial", 18);
        label.fontSize = 18;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        label.raycastTarget = false;
        Refresh();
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
        HealthRatio = boss.maxHealth > 0 ? Mathf.Clamp01((float)boss.currentHealth / boss.maxHealth) : 0f;
        // Resizing the RectTransform works even without a source sprite, unlike
        // Image.fillAmount which can silently render as a full simple image.
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(HealthRatio, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        fill.color = boss.isEnraged ? new Color(0.8f, 0.08f, 0.9f, 1f) : new Color(0.95f, 0.2f, 0.04f, 1f);
        int phase = boss.stateMachine != null ? boss.stateMachine.phase : 1;
        if (label != null) label.text = string.Format("CHRONOVAR  {0} / {1}   PHASE {2}", boss.currentHealth, boss.maxHealth, phase);
    }

    private void Update() { Refresh(); }

    private void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }
}
