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
    private Chronovar owner;
    private LineRenderer strike;
    private Material strikeMaterial;

    private void Awake()
    {
        if (targetRenderer == null) targetRenderer = GetComponent<SpriteRenderer>();
        owner = GetComponentInParent<Chronovar>();
        float parentX = Mathf.Abs(transform.parent != null ? transform.parent.lossyScale.x : 1f);
        float parentY = Mathf.Abs(transform.parent != null ? transform.parent.lossyScale.y : 1f);
        baseScale = new Vector3(1f, parentY > 0.001f ? parentX / parentY : 1f, 1f);
        ApplyCurrentSprite();
    }

    private void LateUpdate()
    {
        if (targetRenderer != null && targetRenderer.sprite != lastSprite) ApplyCurrentSprite();
        ApplyIdleMotion();
        UpdateStrike();
    }

    // Animate a tapered arc in world units. Its endpoints follow the combat
    // geometry even when the sprite changes scale or the dragon turns.
    private void UpdateStrike()
    {
        if (strike != null) strike.enabled = false;
        if (owner == null || !owner.isAttacking || owner.isDead) return;
        AnimatorStateInfo pose = owner.anim.GetCurrentAnimatorStateInfo(0);
        bool sweep = pose.IsName("chronoSweep");
        bool bite = pose.IsName("chronobite");
        if (!sweep && !bite && !pose.IsName("chronovarlunge")) return;

        float contact = sweep ? 0.55f : bite ? 0.48f : owner.lungeStartTime;
        float end = sweep || bite ? contact + 0.14f : owner.lungeEndTime;
        float t = pose.normalizedTime;
        if (t <= contact - 0.1f || t >= end) return;
        if (strike == null)
        {
            var arc = new GameObject("Chronovar strike");
            arc.transform.SetParent(owner.transform, false);
            strike = arc.AddComponent<LineRenderer>();
            strikeMaterial = new Material(Shader.Find("Sprites/Default"));
            strike.sharedMaterial = strikeMaterial;
            strike.sortingLayerID = targetRenderer.sortingLayerID;
            strike.sortingOrder = targetRenderer.sortingOrder + 2;
            strike.positionCount = 25;
            strike.widthCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.65f, 1), new Keyframe(1, 0));
        }
        float travel = Mathf.InverseLerp(contact - 0.1f, contact, t);
        float fade = Mathf.InverseLerp(end, contact, t);
        float side = targetRenderer.flipX ? 1f : -1f;
        float reach = sweep ? owner.TailReach : bite ? owner.BiteReach :
            owner.lungeHitboxOffset.x + owner.lungeHitboxSize.x * 0.5f;
        strike.enabled = true;
        strike.widthMultiplier = 0.24f * travel * Mathf.Sqrt(fade);
        strike.startColor = new Color(0.75f, 0.26f, 1f, 0.16f * fade);
        strike.endColor = new Color(1f, 0.86f, 0.42f, fade);
        for (int i = 0; i < strike.positionCount; i++)
        {
            float u = i / (float)(strike.positionCount - 1);
            float x = Mathf.Lerp(sweep ? -reach : 2.5f, reach, u * travel);
            float y = sweep ? -1.35f - Mathf.Sin(u * Mathf.PI) * 0.6f :
                Mathf.Lerp(bite ? 0.7f : 0f, -1.4f, u * u) + 0.4f * fade;
            strike.SetPosition(i, owner.transform.position + new Vector3(side * x, y, 0f));
        }
    }

    private void OnDisable()
    {
        if (strike != null) strike.enabled = false;
    }

    private void OnDestroy()
    {
        if (strikeMaterial != null) Destroy(strikeMaterial);
    }

    public void ApplyCurrentSprite()
    {
        if (targetRenderer == null || targetRenderer.sprite == null) return;
        lastSprite = targetRenderer.sprite;
        string sheet = lastSprite.texture != null ? lastSprite.texture.name : string.Empty;
        isIdle = sheet == "ChronovarIdle_Consistent";
        bool legacyPivot = isIdle || sheet == "ChronovarBite_Consistent";
        bool airborne = sheet == "ChronovarFlight" || lastSprite.name.StartsWith("ChronovarDescent_Dive_");
        // Match midtones to the idle painting without dulling eyes and horn highlights.
        Material material = targetRenderer.sharedMaterial;
        if (material != null && material.HasProperty("_Contrast"))
        {
            float contrast = legacyPivot ? 0.93f : sheet == "ChronovarSweep" ? 1.03f :
                sheet == "ChronovarRoar" || sheet == "ChronovarLunge" ? 1.34f : 1.22f;
            material.SetFloat("_Contrast", contrast);
        }

        // All newer sheets have anatomical pivots set at import. Scale follows
        // the model sheet, never the height of a particular wing or tail pose.
        float standingPixels = legacyPivot ? authoredStandingHeightPixels :
            sheet == "ChronovarSweep" ? 275f : 250f;
        float scale = referenceVisualHeight * lastSprite.pixelsPerUnit / Mathf.Max(1f, standingPixels);
        normalizedScale = new Vector3(baseScale.x * scale, baseScale.y * scale, 1f);
        footY = legacyPivot ? VisibleFoot(lastSprite) : 0f;
        float anchor = airborne ? flyingAnchorY : groundedAnchorY - footY * normalizedScale.y;
        normalizedPosition = new Vector3(0f, anchor, 0f);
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

    private static float VisibleFoot(Sprite sprite)
    {
        Vector2[] vertices = sprite.vertices;
        if (vertices.Length == 0) return sprite.bounds.min.y;
        float min = vertices[0].y;
        for (int i = 1; i < vertices.Length; i++)
            min = Mathf.Min(min, vertices[i].y);
        return min;
    }
}
