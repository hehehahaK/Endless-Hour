using UnityEngine;

public class LAVA : MonoBehaviour
{
    public int damage = 25;
    public float fallSpeed = 12f;
    public float impactRadius = 1.75f;
    public float activeDuration = 0.75f;
    public bool IsResolved { get; private set; }

    private Chronovar owner;
    private Rigidbody2D body;
    private Vector2 target;
    private bool configured;
    private ChronovarLavaWarning warning;
    public void SetWarning(ChronovarLavaWarning marker) { warning = marker; }

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        // The falling sprite is anticipation. Only the marked ground impact deals damage.
        if (TryGetComponent(out Collider2D sensor))
        {
            sensor.isTrigger = true;
            sensor.enabled = false;
        }
        if (body != null)
        {
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }
        BuildBottomAnchoredVisual();
    }

    // The prefab sprite pivot is centered and the object is spawned rotated 90 degrees, so its
    // center sat on the physics point and half the sprite (~3.3 units) hung below the target.
    // A child renderer shifted along the parent's local +X (world up) puts the sprite's lower end
    // on the physics point instead.
    private SpriteRenderer source;
    private Transform visual;
    private SpriteRenderer visualRenderer;
    private Vector2 bottomOffset; // parent-local offset that puts the sprite's lower end at the origin
    private float flashAge = -1f;
    private float flashLength;
    private Color flashColor;

    private void BuildBottomAnchoredVisual()
    {
        source = GetComponent<SpriteRenderer>();
        if (source == null || source.sprite == null) return;
        Bounds b = source.sprite.bounds;
        bottomOffset = new Vector2(b.extents.x - b.center.x, -b.center.y);
        var child = new GameObject("LavaVisual");
        visual = child.transform;
        visual.SetParent(transform, false);
        visual.localPosition = bottomOffset;
        visualRenderer = child.AddComponent<SpriteRenderer>();
        visualRenderer.sprite = source.sprite;
        visualRenderer.color = source.color;
        visualRenderer.flipX = source.flipX;
        visualRenderer.flipY = source.flipY;
        visualRenderer.sharedMaterial = source.sharedMaterial;
        visualRenderer.sortingLayerID = source.sortingLayerID;
        visualRenderer.sortingOrder = source.sortingOrder;
        source.enabled = false;
    }

    private void Update()
    {
        if (flashAge < 0f || visual == null) return;
        flashAge += Time.deltaTime;
        float t = Mathf.Clamp01(flashAge / flashLength);
        // Squash toward the ground along the (rotated) vertical axis, keeping the bottom on the floor.
        float squash = Mathf.Lerp(1f, 0.3f, t);
        visual.localScale = new Vector3(squash, 1f, 1f);
        visual.localPosition = new Vector3(bottomOffset.x * squash, bottomOffset.y, 0f);
        Color c = flashColor;
        c.a = Mathf.Lerp(flashColor.a, 0f, t);
        visualRenderer.color = c;
    }

    public void Configure(Chronovar encounterOwner, Vector2 impactPoint, float speed, int hitDamage, float radius)
    {
        owner = encounterOwner;
        target = impactPoint;
        fallSpeed = speed;
        damage = hitDamage;
        impactRadius = radius;
        configured = true;
        if (owner != null) owner.RegisterHazard(gameObject);
    }

    private void FixedUpdate()
    {
        if (!configured || IsResolved || body == null) return;
        Vector2 next = Vector2.MoveTowards(body.position, target, fallSpeed * Time.fixedDeltaTime);
        body.MovePosition(next);
        if (next == target && (warning == null || warning.IsDue)) Impact();
    }

    private void Impact()
    {
        if (IsResolved) return;
        IsResolved = true;
        if (warning != null) warning.Remove();
        transform.position = target;
        // Keep the upright spawn rotation: resetting it laid the sprite sideways as a stripe.
        if (body != null) body.velocity = Vector2.zero;
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(target, impactRadius))
        {
            var player = CombatHurtboxes.Player(hit);
            if (player != null) LevelFiveRun.Hit(player, damage, "You stood where the sky was falling.");
        }
        if (visualRenderer != null)
        {
            flashColor = visualRenderer.color;
            flashLength = Mathf.Max(0.01f, Mathf.Min(0.3f, activeDuration));
            flashAge = 0f;
        }
        Invoke(nameof(Remove), activeDuration);
    }

    private void Remove()
    {
        if (owner != null) owner.UnregisterHazard(gameObject);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (warning != null) warning.Remove();
        if (owner != null) owner.UnregisterHazard(gameObject);
    }
}
