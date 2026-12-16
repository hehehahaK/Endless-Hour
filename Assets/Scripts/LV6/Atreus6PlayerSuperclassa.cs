using System.Collections;
using UnityEngine;

public class Atreus6PlayerSuperclassa : MonoBehaviour
{
    // Movement Variables incl. jump and its relation w/ ground and speed
    public GameObject slashVFX;
    private bool attackConnected;
    private attackhitbox6 attackHitbox; // Reference to attack hitbox script
    private float currentSpeed;
    public float moveSpeed;
    public float jumpHeight;
    public KeyCode Spacebar = KeyCode.Space;
    public KeyCode L = KeyCode.A;
    public KeyCode R = KeyCode.D;
    public KeyCode RunKey = KeyCode.LeftShift;
    public LayerMask whatIsGround; //this variable stores what is considered a ground to the character,defines which physics layers count as ground.
    private bool grounded;
    private Animator anim; // ANIMATOR
    private SpriteRenderer sr; //SpritRenderer for flickering effect
    private Rigidbody2D rb;
    private float speedBoostTime = 0f;
    public float originalMoveSpeed = 5f;
    public float speedBoostDuration = 10f;
    // Health Variables
    public float health = 100;
    public float maxHealth = 100;
    public Healthbar healthBarUI;
    private int normalAttackDamage = 5;
    private float BoostDuration = 30f;
    private float BoostTime = 0f;
    public int AttackDamage = 5;
    private bool speedBoosted = false;
    private float flickerTime = 0f;
    private float flickerDuration = 0.1f;
    public bool isImmune = false;
    public bool isBoosted = false;
    private float immunityTime = 0f;
    public float immunityDuration = 1.5f;
    public float attackDuration = 1f; // How long the attack lasts
    public bool isAttacking = false;
    void Start()
    {
        normalAttackDamage = AttackDamage;
        moveSpeed = originalMoveSpeed;
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        attackHitbox = GetComponentInChildren<attackhitbox6>();
    }

    void Attack()
    {
        isAttacking = true;
        attackConnected = false;
        attackHitbox.DisableDamage();
        StartCoroutine(ResetAttack());

    }
    public void OnAttackConnect()
    {
        if (!isAttacking || attackConnected) return;
        attackConnected = true;
        attackHitbox.EnableDamage();
    }
    IEnumerator ResetAttack()
    {
        yield return new WaitForSeconds(attackDuration);
        attackHitbox.DisableDamage();
        isAttacking = false;
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;
        if (Input.GetMouseButtonDown(0) && !isAttacking)
        {
            Attack();
        }

        if (Input.GetKey(RunKey))
        {
            currentSpeed = moveSpeed * 2f;
        }
        else
        {
            currentSpeed = moveSpeed;
        }
        if (Input.GetKeyDown(Spacebar) && grounded)
        { Jump(); }

        int direction = (Input.GetKey(R) ? 1 : 0) - (Input.GetKey(L) ? 1 : 0);
        rb.velocity = new Vector2(direction * currentSpeed, rb.velocity.y);
        if (direction != 0)
            transform.localScale = new Vector3(direction, 1, 1);

        if (isImmune == true)
        {
            SpriteFlicker();
            immunityTime += Time.deltaTime;
            if (immunityTime >= immunityDuration)
            {
                isImmune = false;
                sr.enabled = true;
            }
        }
        if (isBoosted == true)
        {
            BoostTime += Time.deltaTime;
            if (BoostTime >= BoostDuration)
            {
                isBoosted = false;
                AttackDamage = normalAttackDamage;
            }

        }
        if (speedBoosted == true)
        {
            speedBoostTime += Time.deltaTime;
            if (speedBoostTime >= speedBoostDuration)
            {
                speedBoosted = false;
                moveSpeed = originalMoveSpeed;
            }
        }
        anim.SetFloat("Speed", Mathf.Abs(rb.velocity.x));
        anim.SetFloat("Height", rb.velocity.y);
        anim.SetBool("Grounded", grounded);
        anim.SetBool("IsRunning", Input.GetKey(RunKey));
        anim.SetBool("isAttacking", isAttacking);
    }

    public void Respawn()
    {
        StopAllCoroutines();
        attackHitbox.DisableDamage();
        slashVFX.SetActive(false);
        isAttacking = false;
        anim.SetBool("isAttacking", false);
        grounded = false;
        rb.velocity = Vector2.zero;
        FindObjectOfType<LevelManager>().RespawnPlayer();
    }

    void FixedUpdate()
    {
        if (transform.position.y < -10f)
        {
            Respawn();
            return;
        }
        grounded = false;
        if (rb.velocity.y > 0.1f) return;
        int count = rb.GetContacts(contacts);
        for (int i = 0; i < count; i++)
        {
            var contact = contacts[i];
            if (contact.normal.y > 0.6f && (whatIsGround.value & (1 << contact.collider.gameObject.layer)) != 0)
            {
                grounded = true;
                break;
            }
        }
    }

    private readonly ContactPoint2D[] contacts = new ContactPoint2D[16];

    void Jump()
    {
        grounded = false;
        rb.velocity = new Vector2(rb.velocity.x, jumpHeight);
    }

    void SpriteFlicker()
    {
        if (flickerTime < flickerDuration)
        {
            flickerTime += Time.deltaTime;
        }
        else if (flickerTime >= flickerDuration)
        {
            sr.enabled = !sr.enabled;
            flickerTime = 0;
        }
    }

    //Damage function, we send a DMG INT value to subtract from health. it also calls LevelManager to respawn player upon death.
    public void TakeDamage(int damage)
    {
        if (!isImmune)
        {
            health -= damage;
            health = Mathf.Clamp(health, 0f, maxHealth);
            healthBarUI.updateHealthBar();

            if (health <= 0)
            {
                Respawn();
                health = maxHealth;
                healthBarUI.updateHealthBar();

            }
            //     Debug.Log("Player Health:" + health.ToString());
            isImmune = true;
            immunityTime = 0f;
        }
        else
        {
            //   Debug.Log("Player took no damage.");
        }
    }

    public void Heal(int healAmount)
    {
        health = Mathf.Clamp(health + healAmount, 0f, maxHealth);
        healthBarUI.updateHealthBar();

        //Debug.Log("Player Health:" + health.ToString());
    }

    public void AttackBoost(int boostAmount)
    {
        if (!isBoosted)
        {
            AttackDamage += boostAmount;
            isBoosted = true;
        }
        BoostTime = 0f;
        // Debug.Log("Player Attack Damage:" + AttackDamage.ToString());
    }

    public void speedBoost(int boostAmount)
    {
        speedBoostTime = 0f;
        if (!speedBoosted)
        {
            moveSpeed += boostAmount;
            speedBoosted = true;
        }

        Debug.Log("Speed Upgrade: " + moveSpeed.ToString());

    }

    public void SpecialBoost(int boostAmount)
    {
        normalAttackDamage += boostAmount;
        AttackDamage += boostAmount;
        Debug.Log("Permanent Attack Damage Upgrade: " + AttackDamage.ToString());

    }
    public void PlaySlashVFX()
    {
        if (!isAttacking) return;
        slashVFX.SetActive(true);
        StartCoroutine(DisableVFXAfterDelay(0.3f));
    }

    IEnumerator DisableVFXAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        slashVFX.SetActive(false);
    }

}
