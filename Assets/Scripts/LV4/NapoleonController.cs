using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NapoleonController : MonoBehaviour
{
    public Transform player;

    public float attackDistance = 2f;

    public int damage = 10;
    public float attackCooldown = 1.2f;
    private float nextAttackTime;

    private SpriteRenderer spriteRenderer;
    public float flickerDuration = 0.1f;
    public int flickerCount = 3;


    public int maxHealth = 3;
    private int currentHealth;
    private bool isDead = false;
    private PlayerSuperclass lastAttacker;
    private int lastHitAttackSequence = -1;

    private Animator anim;

    void Start()
    {
        anim = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        currentHealth = maxHealth;
    }

    void Update()
    {
        if (isDead || player == null) return;

        float distance = Vector2.Distance(transform.position, player.position);

        if (distance <= attackDistance)
        {
            AttackPlayer();
        }
        else
        {
            Idle();
        }
    }

    void Idle()
    {
        anim.SetBool("isAttacking", false);
    }

    void AttackPlayer()
    {
        anim.SetBool("isAttacking", true);

        if (Time.time >= nextAttackTime)
        {
            nextAttackTime = Time.time + attackCooldown;

            PlayerSuperclass playerHealth = player.GetComponent<PlayerSuperclass>();
            if (playerHealth != null)
            {
             Debug.Log("the player has taken damage");   playerHealth.TakeDamage(damage);
            }
        }
    }

    public void TakeDamage(int damageAmount)
    {
        if (isDead) return;

        currentHealth -= damageAmount;

        StartCoroutine(Flicker());

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    void Die()
    {
        if (isDead) return;
        isDead = true;

        anim.SetBool("isAttacking", false);
        anim.SetTrigger("Die");

        // Stop physics
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Static;
        }

        // Disable collider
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

        TakeDamage(1);
    }

    private bool IsPlayerFacingTarget(PlayerSuperclass attacker)
    {
        SpriteRenderer attackerSr = attacker.sr != null ? attacker.sr : attacker.GetComponent<SpriteRenderer>();
        float facing = (attackerSr != null && attackerSr.flipX) || attacker.transform.localScale.x < 0f ? -1f : 1f;
        float deltaX = transform.position.x - attacker.transform.position.x;
        return deltaX * facing >= -0.1f;
    }

    IEnumerator Flicker()
    {
        for (int i = 0; i < flickerCount; i++)
        {
            spriteRenderer.enabled = false;
            yield return new WaitForSeconds(flickerDuration);

            spriteRenderer.enabled = true;
            yield return new WaitForSeconds(flickerDuration);
        }
    }
}

