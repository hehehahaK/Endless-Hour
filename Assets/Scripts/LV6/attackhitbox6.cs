using UnityEngine;

// Retain the original component and animation-event contract for existing prefabs.
// The rebuilt Level 6 handles direct strikes in CorenBoss and bolts separately.
public sealed class attackhitbox6 : MonoBehaviour
{
    private bool armed;
    private PlayerSuperclass wielder;

    void Awake()
    {
        wielder = GetComponentInParent<PlayerSuperclass>();
    }

    public void EnableDamage() { armed = true; }
    public void DisableDamage() { armed = false; }
    void OnDisable() { DisableDamage(); }

    void OnTriggerEnter2D(Collider2D other) { TryStrike(other); }
    void OnTriggerStay2D(Collider2D other) { TryStrike(other); }

    private void TryStrike(Collider2D other)
    {
        if (!armed || !other.CompareTag("CorenEnemy")) return;
        var boss = other.GetComponentInParent<CorenBoss>();
        if (!boss || !boss.Fighting) return;

        DisableDamage();
        boss.fight.Damage(boss, wielder ? wielder.AttackDamage : 13);
    }
}
