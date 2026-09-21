using System.Collections.Generic;
using UnityEngine;

public class LAVA : MonoBehaviour
{
    public int damage = 25;
    public float fallSpeed = 12f;
    public float impactRadius = 1.75f;
    public float activeDuration = 0.75f;
    public bool IsResolved { get; private set; }

    private readonly HashSet<PlayerSuperclass> damagedPlayers = new HashSet<PlayerSuperclass>();
    private Chronovar owner;
    private Rigidbody2D body;
    private Collider2D damageCollider;
    private Vector2 target;
    private bool configured;
    private ChronovarLavaWarning warning;
    public void SetWarning(ChronovarLavaWarning marker) { warning = marker; }

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        damageCollider = GetComponent<Collider2D>();
        if (body != null)
        {
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }
        if (damageCollider != null) damageCollider.isTrigger = true;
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
        if (Vector2.Distance(next, target) <= 0.03f) Impact();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!configured || IsResolved) return;
        Damage(CombatHurtboxes.Player(other));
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
            Damage(CombatHurtboxes.Player(hit));
        if (damageCollider != null) damageCollider.enabled = false;
        SpriteRenderer visual = GetComponent<SpriteRenderer>();
        if (visual != null) visual.color = new Color(0.35f, 0.25f, 0.2f, 0.35f);
        Invoke(nameof(Remove), activeDuration);
    }

    private void Damage(PlayerSuperclass player)
    {
        if (player != null && damagedPlayers.Add(player)) player.TakeDamage(damage);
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
