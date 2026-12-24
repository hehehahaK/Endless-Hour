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
    bool landed = true;
    float coyote;
    public bool Air => !landed;
    public float Speed => vx;
    public float Stride { get; private set; }
    public float SwingProgress => lastSwing > 0 ? 1 - swing / lastSwing : 0;
    public void Settle()
    {
        vx = vy = dash = swing = guard = grace = jumpBuffer = attackBuffer = combo = heal = anchorLife = 0;
        dashBuffer = parryBuffer = echoBuffer = 0;
        strike = 0;
        jumpReleased = false;
        Step = Vector2.zero;
        pos.y = 0;
        chain = 0;
        landed = true;
        airDash = false;
        slash.enabled = false;
    }
    public SpriteRenderer body;
    public SpriteRenderer slash;
    public Animator anim;
    float vx, vy, dash, combo, jumpBuffer, attackBuffer, heal, lastSwing;
    float dashBuffer, parryBuffer, echoBuffer;
    int dashDir, strike;
    bool airDash, jumpReleased;
    // How far the last simulated step carried the hero; zero after a teleport.
    public Vector2 Step { get; private set; }
    // Swing progress at which the drawn blade reaches the front of the hero.
    const float Contact = .32f;

    // Key presses last one frame. Hit stop skips Tick, so it calls this to keep
    // them; the buffers only run down while the simulation does.
    public void Capture()
    {
        if (Input.GetKeyDown(KeyCode.Space)) { jumpBuffer = .13f; jumpReleased = false; }
        if (Input.GetKeyUp(KeyCode.Space)) jumpReleased = true;
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J)) attackBuffer = .15f;
        if (Input.GetKeyDown(KeyCode.Q)) echoBuffer = .1f;
        if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.K)) dashBuffer = .1f;
        if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.L)) parryBuffer = .1f;
    }

    public void Respawn() { ResetAt(-7); }
    public void ResetAt(float x)
    {
        Settle();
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
        coyote = landed ? .09f : coyote - dt;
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
        Capture();
        if (!Dashing && dir != 0 && swing < .1f) facing = dir;
        if (echoBuffer > 0 && echoCD <= 0)
        {
            echoBuffer = 0;
            if (anchorLife > 0)
            {
                game.Burst(pos + Vector2.up, HourArt.Mint);
                pos = anchor;
                landed = false;
                coyote = 0;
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
        if (dashBuffer > 0 && dashCD <= 0 && !airDash)
        {
            dashBuffer = 0;
            strike = 0;
            dashDir = dir == 0 ? facing : dir;
            facing = dashDir;
            dash = .16f;
            dashCD = .62f;
            airDash = Air;
            guard = swing = 0;
            game.Chime(170);
        }
        if (!Dashing && guardCD <= 0 && parryBuffer > 0)
        {
            parryBuffer = 0;
            strike = 0;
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
            if (coyote > 0 && jumpBuffer > 0)
            {
                vy = 16;
                coyote = 0;
                landed = false;
                jumpBuffer = 0;
                game.Chime(310);
            }
            if (jumpReleased && vy > 6) { vy *= .48f; jumpReleased = false; }
            else if (jumpBuffer <= 0) jumpReleased = false;
            vy = Mathf.Max(-23, vy - 38 * dt);
        }
        Vector2 old = pos;
        pos += new Vector2(vx, vy) * dt;
        pos.x = Mathf.Clamp(pos.x, -game.map.edge, game.map.edge);
        float surface = game.map.Land(old,pos,Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow));
        landed = vy <= 0 && pos.y <= surface;
        if (landed)
        {
            pos.y = surface;
            vy = 0;
            airDash = false;
            Stride += Mathf.Abs(pos.x-old.x)*2.18f;
        }
        Step = pos - old;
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
            strike = chain == 3 ? 23 : 13;
        }
        // Damage is reported once, on the frame the blade arrives.
        if (strike > 0 && SwingProgress >= Contact)
        {
            int power = strike;
            strike = 0;
            return power;
        }
        return 0;
    }

    public void Hurt(int amount)
    {
        health = Mathf.Max(0, health - amount);
        grace = .92f;
        heal = 0;
    }

    public void Draw() { transform.position = pos; }
    // Legacy clip events are inert while the articulated renderer owns the pose.
    public void PlaySlashVFX() { }
    public void OnAttackConnect() { }
}
