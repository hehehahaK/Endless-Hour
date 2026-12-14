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
        transform.rotation = Quaternion.identity;
        if (body != null) body.velocity = Vector2.zero;
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(target, impactRadius))
        {
            var player = CombatHurtboxes.Player(hit);
            if (player != null) player.TakeDamage(damage);
        }
        SpriteRenderer visual = GetComponent<SpriteRenderer>();
        if (visual != null) visual.color = new Color(0.35f, 0.25f, 0.2f, 0.35f);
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
