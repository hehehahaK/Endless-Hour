using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SoldierAI : MonoBehaviour
{
    public Transform player;

    public float chaseSpeed = 3f;
    public float attackDistance = 1.5f;  // When soldier starts attacking
    public bool isActivated = false;

    public int damage = 10;
    public float attackCooldown = 1f;
    private float nextAttackTime = 0f;

    public int maxHealth = 1;   // dies in one hit
    private int currentHealth;
    private bool isDead = false;
    private PlayerSuperclass lastAttacker;
    private int lastHitAttackSequence = -1;

    private Animator anim;

    void Start()
    {
        anim = GetComponent<Animator>();
        currentHealth = maxHealth;

        if (player == null)
        {
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            if (found != null) player = found.transform;
        }
    }

    void Update()
    {
        if (!isActivated || isDead || player == null) return;

        float distance = Vector2.Distance(transform.position, player.position);

        if (distance > attackDistance)
            RunTowardsPlayer();
        else
            AttackPlayer();
    }
    
    void RunTowardsPlayer()
    {
        anim.SetBool("isRunning", true);
        anim.SetBool("isAttacking", false);

        Vector2 direction = (player.position - transform.position).normalized;
        transform.position += (Vector3) direction * chaseSpeed * Time.deltaTime;

        // Flip sprite
        if (direction.x > 0)
            transform.localScale = new Vector3(1, 1, 1);
        else
            transform.localScale = new Vector3(-1, 1, 1);
    }

    void AttackPlayer()
    {
        anim.SetBool("isRunning", false);
        anim.SetBool("isAttacking", true);

        if (Time.time >= nextAttackTime)
        {
            nextAttackTime = Time.time + attackCooldown;

        // Damage the player (uses your existing script!)
            PlayerSuperclass playerHealth = player.GetComponent<PlayerSuperclass>();
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(damage);
            }
        }
    }

    public void TakeDamage(int damageAmount)
    {
        if (isDead) return;

        currentHealth -= damageAmount;

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    public void Die()
    {
        if (isDead) return;
        isDead = true;

        anim.SetBool("isRunning", false);
        anim.SetBool("isAttacking", false);
        anim.SetTrigger("Die");

        isActivated = false;

        // Stop physics
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Static;
        }

        // Disable collider so it can’t be triggered again
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        TryReceivePlayerAttack(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        TryReceivePlayerAttack(other);
    }

    private void TryReceivePlayerAttack(Collider2D other)
    {
        if (isDead || other == null || !other.CompareTag("Player")) return;

        PlayerSuperclass attacker = other.GetComponentInParent<PlayerSuperclass>();
        if (attacker == null || !attacker.isAttacking) return;

        if (!IsPlayerFacingTarget(attacker)) return;

        if (attacker == lastAttacker && attacker.AttackSequence == lastHitAttackSequence) return;

        lastAttacker = attacker;
        lastHitAttackSequence = attacker.AttackSequence;

        int dmg = attacker.AttackDamage > 0 ? attacker.AttackDamage : 1;
        TakeDamage(dmg);
    }

    private bool IsPlayerFacingTarget(PlayerSuperclass attacker)
    {
        SpriteRenderer attackerSr = attacker.sr != null ? attacker.sr : attacker.GetComponent<SpriteRenderer>();
        float facing = (attackerSr != null && attackerSr.flipX) || attacker.transform.localScale.x < 0f ? -1f : 1f;
        float deltaX = transform.position.x - attacker.transform.position.x;
        return deltaX * facing >= -0.1f;
    }
}