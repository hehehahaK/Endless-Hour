using UnityEngine;

// Keeps visual corrections isolated from Chronovar's physics root.
public class ChronovarVisualStabilizer : MonoBehaviour
{
    public SpriteRenderer targetRenderer;
    public float groundedAnchorY = -1.425f;
    public float flyingAnchorY = 0f;
    public float referenceVisualHeight = 3.6f;
    [Header("Readable idle motion")]
    public float idleBreathScale = 0.04f;
    public float idleBreathSpeed = 4.2f;
    public float idleBobDistance = 0.05f;
    [Header("Accepted sheets: fixed body scale")]
    public float authoredStandingHeightPixels = 215f;

    private Sprite lastSprite;
    private Vector3 baseScale;
    private Vector3 normalizedScale;
    private Vector3 normalizedPosition;
    private bool isIdle;
    private float footY;

    private void Awake()
    {
        if (targetRenderer == null) targetRenderer = GetComponent<SpriteRenderer>();
        float parentX = Mathf.Abs(transform.parent != null ? transform.parent.lossyScale.x : 1f);
        float parentY = Mathf.Abs(transform.parent != null ? transform.parent.lossyScale.y : 1f);
        baseScale = new Vector3(1f, parentY > 0.001f ? parentX / parentY : 1f, 1f);
        ApplyCurrentSprite();
    }

    private void LateUpdate()
    {
        if (targetRenderer != null && targetRenderer.sprite != lastSprite) ApplyCurrentSprite();
        ApplyIdleMotion();
    }

    public void ApplyCurrentSprite()
    {
        if (targetRenderer == null || targetRenderer.sprite == null) return;
        lastSprite = targetRenderer.sprite;
        string sheet = lastSprite.texture != null ? lastSprite.texture.name : string.Empty;
        bool flying = sheet == "ChronovarFlying25" || sheet == "fireFlying";
        isIdle = sheet == "ChronovarIdle_Consistent";
        // All 25 flight poses share a 640 x 588 canvas. The wings change
        // silhouette by over 160 pixels while the torso keeps its scale.
        if (sheet == "ChronovarFlying25")
        {
            float flightScale = referenceVisualHeight * lastSprite.pixelsPerUnit / 320f;
            transform.localScale = new Vector3(baseScale.x * flightScale, baseScale.y * flightScale, 1f);
            transform.localPosition = new Vector3(0f, flyingAnchorY, 0f);
            return;
        }
        // Rectangles include very different amounts of transparent padding. Use
        // the sprite's tight mesh so we normalize the painted dragon itself.
        Vector2 visibleY = VisibleYRange(lastSprite);
        bool authored = sheet == "ChronovarIdle_Consistent" || sheet == "ChronovarBite_Consistent";
        float visibleHeight = Mathf.Max(0.01f, visibleY.y - visibleY.x);
        float correction = referenceVisualHeight / (authored ? authoredStandingHeightPixels / lastSprite.pixelsPerUnit : visibleHeight);
        footY = visibleY.x;
        float scaledMin = visibleY.x * baseScale.y * correction;
        float scaledCenter = (visibleY.x + visibleY.y) * 0.5f * baseScale.y * correction;
        float anchor = flying ? flyingAnchorY - scaledCenter : groundedAnchorY - scaledMin;

        normalizedPosition = new Vector3(0f, anchor, 0f);
        normalizedScale = new Vector3(baseScale.x * correction, baseScale.y * correction, 1f);
        transform.localPosition = normalizedPosition;
        transform.localScale = normalizedScale;
    }

    private void ApplyIdleMotion()
    {
        if (!isIdle) return;
        float breath = Mathf.Sin(Time.time * idleBreathSpeed);
        transform.localScale = new Vector3(
            normalizedScale.x * (1f - breath * idleBreathScale * 0.25f),
            normalizedScale.y * (1f + breath * idleBreathScale),
            normalizedScale.z);
        // Breathe around the feet rather than moving the entire grounded body.
        transform.localPosition = normalizedPosition + Vector3.up *
            (footY * (normalizedScale.y - transform.localScale.y));
    }

    private static Vector2 VisibleYRange(Sprite sprite)
    {
        Vector2[] vertices = sprite.vertices;
        if (vertices == null || vertices.Length == 0)
            return new Vector2(sprite.bounds.min.y, sprite.bounds.max.y);

        float min = vertices[0].y;
        float max = vertices[0].y;
        for (int i = 1; i < vertices.Length; i++)
        {
            min = Mathf.Min(min, vertices[i].y);
            max = Mathf.Max(max, vertices[i].y);
        }
        return new Vector2(min, max);
    }
}
