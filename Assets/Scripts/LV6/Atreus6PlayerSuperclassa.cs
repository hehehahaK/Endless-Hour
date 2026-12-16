using UnityEngine;

// Animation events belong to the existing Atreus clips. Combat follows the
// simulation clock so looping clips cannot repeat an attack.
public class Atreus6PlayerSuperclassa : MonoBehaviour
{
    public float health = 100, maxHealth = 100;
    public float aura, dashCD, guard, guardCD, grace, swing, anchorLife, echoCD;
    public int facing = 1, chain;
    public Vector2 pos, anchor;
    public bool Dashing => dash > 0;
    public bool Air => pos.y > 0.001f;
    public SpriteRenderer body;
    public SpriteRenderer slash;
    public Animator anim;
    float vx, vy, dash, combo, jumpBuffer, attackBuffer, heal, lastSwing;
    int dashDir;
    bool airDash;

    public void Respawn() { ResetAt(-7); }
    public void ResetAt(float x)
    {
        pos = new Vector2(x, 0);
        vx = vy = dash = dashCD = guard = guardCD = swing = combo = 0;
        anchorLife = echoCD = heal = jumpBuffer = attackBuffer = 0;
        grace = .45f;
        chain = 0;
        facing = x > 0 ? -1 : 1;
        airDash = false;
        health = maxHealth;
        aura = 30;
        Draw();
    }

    public int Tick(CorenBoss game, float dt)
    {
        grace -= dt;
        guard -= dt;
        guardCD -= dt;
        dash -= dt;
        dashCD -= dt;
        swing -= dt;
        combo -= dt;
        anchorLife -= dt;
        echoCD -= dt;
        jumpBuffer -= dt;
        attackBuffer -= dt;
        int dir = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0)
                - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
        if (Input.GetKeyDown(KeyCode.Space)) jumpBuffer = .13f;
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J)) attackBuffer = .15f;
        if (!Dashing && dir != 0 && swing < .1f) facing = dir;
        if (Input.GetKeyDown(KeyCode.Q) && echoCD <= 0)
        {
            if (anchorLife > 0)
            {
                game.Burst(pos + Vector2.up, HourArt.Mint);
                pos = anchor;
                anchorLife = vx = vy = dash = 0;
                echoCD = 2;
                grace = .35f;
                game.Chime(660);
            }
            else
            {
                anchor = pos;
                anchorLife = 6;
                game.Chime(440);
            }
        }
        if ((Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.K))
            && dashCD <= 0 && !airDash)
        {
            dashDir = dir == 0 ? facing : dir;
            facing = dashDir;
            dash = .16f;
            dashCD = .62f;
            airDash = Air;
            guard = swing = 0;
            game.Chime(170);
        }
        if (!Dashing && guardCD <= 0 && (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.L)))
        {
            guard = .22f;
            guardCD = .72f;
            swing = 0;
            game.Chime(830);
        }
        if (Dashing)
        {
            vx = dashDir * 25;
            vy = 0;
        }
        else
        {
            vx = Mathf.Clamp(vx, -8.5f, 8.5f);
            vx = Mathf.MoveTowards(vx, dir * 8.5f, dt * (Air ? 66 : 100));
            if (!Air && jumpBuffer > 0)
            {
                vy = 16;
                jumpBuffer = 0;
                game.Chime(310);
            }
            if (Input.GetKeyUp(KeyCode.Space) && vy > 6) vy *= .48f;
            vy = Mathf.Max(-23, vy - 38 * dt);
        }
        pos += new Vector2(vx, vy) * dt;
        pos.x = Mathf.Clamp(pos.x, -13, 13);
        if (pos.y <= 0)
        {
            pos.y = vy = 0;
            airDash = false;
        }
        if (Input.GetKey(KeyCode.F) && !Air && dir == 0 && !Dashing && swing <= 0
            && aura >= 40 && health < maxHealth)
        {
            heal += dt;
            if (heal >= .65f)
            {
                health = Mathf.Min(maxHealth, health + 32);
                aura -= 40;
                heal = 0;
                game.Burst(pos + Vector2.up, HourArt.Mint);
                game.Chime(720);
            }
        }
        else heal = 0;
        if (attackBuffer > 0 && swing <= 0 && !Dashing && guard <= 0)
        {
            chain = combo > 0 ? chain % 3 + 1 : 1;
            combo = .77f;
            attackBuffer = 0;
            swing = lastSwing = chain == 3 ? .42f : .26f;
            game.Chime(210 + 42 * chain);
            return chain == 3 ? 23 : 13;
        }
        return 0;
    }

    public void Hurt(int amount)
    {
        health = Mathf.Max(0, health - amount);
        grace = .92f;
        heal = 0;
    }

    public void Draw()
    {
        transform.position = pos;
        transform.localScale = new Vector3(facing, 1, 1);
        anim.SetFloat("Speed", Mathf.Abs(vx));
        anim.SetFloat("Height", vy);
        anim.SetBool("Grounded", !Air);
        anim.SetBool("IsRunning", Mathf.Abs(vx) > 6);
        anim.SetBool("isAttacking", swing > 0);
        body.color = Dashing ? HourArt.Mint : grace > 0 && Mathf.Sin(grace * 36) > 0
            ? new Color(1, .65f, .65f, .55f) : Color.white;
        slash.enabled = swing > .04f;
        if (slash.enabled)
        {
            float t = 1 - swing / lastSwing;
            slash.transform.localRotation = Quaternion.Euler(0, 0, (chain == 2 ? -1 : 1) * (65 - t * 155));
            slash.transform.localPosition = new Vector3(1.6f, 1.35f, 0);
            slash.transform.localScale = Vector3.one * (chain == 3 ? 2.45f : 1.85f);
            slash.color = chain == 3 ? HourArt.Gold : HourArt.Mint;
        }
    }

    public void PlaySlashVFX() { if (swing > 0) slash.enabled = true; }
    public void OnAttackConnect() { }
}
