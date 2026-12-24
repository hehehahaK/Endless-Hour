using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class lvl3playercontroller : PlayerSuperclass
{
    // Stairs Variables
    public bool isOnStairs = false;
    public float stairClimbBias = 4f;
    public float stairSpeedMultiplier = 0.2f;
    public float stairReattachCooldown = 0.25f;
    private float defaultGravity;
    private float stairReattachTimer = 0f;

    // Combat Variables
    public bool hasDaggers = true; 
    private HashSet<GameObject> hitThisAttack = new HashSet<GameObject>(); 

    public override void Start()
    {
        base.Start();
        defaultGravity = rb.gravityScale;
    }

    public override void Update()
    {
        if (stairReattachTimer > 0f) stairReattachTimer -= Time.deltaTime;
        bool climbingStairs = isOnStairs && stairReattachTimer <= 0f;

        // 1. GRAVITY FIX
        rb.gravityScale = climbingStairs ? 0f : defaultGravity;

        if (anim != null) anim.SetBool("HasDaggers", hasDaggers);

        // 2. ATTACK INPUT
        if (Input.GetMouseButtonDown(0) && !isAttacking && hasDaggers)
        {
            PerformAttack();
        }

        // 3. JUMP
        if (Input.GetKeyDown(Spacebar) && (grounded || climbingStairs))
        {
            Jump();
            if (isOnStairs)
            {
                stairReattachTimer = stairReattachCooldown;
                climbingStairs = false;
                rb.gravityScale = defaultGravity;
            }
        }

        // 4. MOVEMENT
        if (Input.GetKey(RunKey)){
           currentSpeed = moveSpeed*2;
        }
        else{
            currentSpeed = moveSpeed;
        }

        
        float yVelocity = rb.velocity.y;
        if (climbingStairs)
        {
            currentSpeed = moveSpeed;
            if (Input.GetKey(R)) yVelocity = stairClimbBias;
            else if (Input.GetKey(L)) yVelocity = -stairClimbBias;
            else yVelocity = 0;
        }

        if (Input.GetKey(L))
        {
            rb.velocity = new Vector2(-currentSpeed, yVelocity);
            if (sr != null) sr.flipX = true;
        }
        else if (Input.GetKey(R))
        {
            rb.velocity = new Vector2(currentSpeed, yVelocity);
            if (sr != null) sr.flipX = false;
        }
        else if (!Input.GetKey(L) && !Input.GetKey(R) && !climbingStairs)
        {
            rb.velocity = new Vector2(0, rb.velocity.y);
        }
        else if (climbingStairs)
        {
            rb.velocity = new Vector2(0, yVelocity);
        }

        // --- 5. IMPORTANT: IMMUNITY TIMER (THIS WAS MISSING) ---
        if (isImmune)
        {
            SpriteFlicker();
            immunityTime += Time.deltaTime;
            if (immunityTime >= immunityDuration)
            {
                isImmune = false; // Player can take damage again
                sr.enabled = true; // Make sure sprite is visible
            }
        }
        

        

        // Animation Updates
        anim.SetFloat("Speed", Mathf.Abs(rb.velocity.x));
        anim.SetFloat("Height", rb.velocity.y);
        anim.SetBool("Grounded", grounded);
        anim.SetBool("IsRunning", Input.GetKey(RunKey));  
    }

    void PerformAttack()
    {
        if (!hasDaggers) return;

        isAttacking = true;
        hitThisAttack.Clear(); 

        int randomAttack = Random.Range(0, 2); 
        if (randomAttack == 0) anim.SetTrigger("topstablvl3");
        else anim.SetTrigger("firehitlvl3");

        StartCoroutine(EndAttack());
    }

    IEnumerator EndAttack()
    {
        yield return new WaitForSeconds(attackDuration);
        isAttacking = false;
    }

    private bool IsFacingTarget(Transform target)
    {
        if (target == null) return false;
        float facing = (sr != null && sr.flipX) || transform.localScale.x < 0f ? -1f : 1f;
        return (target.position.x - transform.position.x) * facing >= -0.1f;
    }

    // --- COLLISION LOGIC ---
    void OnTriggerEnter2D(Collider2D collision)
    {
        TryHitGuard(collision);
    }

    void OnTriggerStay2D(Collider2D collision)
    {
        TryHitGuard(collision);
    }

    private void TryHitGuard(Collider2D collision)
    {
        if (!isAttacking || !hasDaggers || collision == null) return;

        royalguard guard = collision.GetComponent<royalguard>();
        if (guard == null || !IsFacingTarget(guard.transform)) return;

        if (!hitThisAttack.Contains(guard.gameObject))
        {
            guard.TakeDamage(AttackDamage);
            hitThisAttack.Add(guard.gameObject);
            Debug.Log("Hit Guard via Collision!");
        }
    }
}