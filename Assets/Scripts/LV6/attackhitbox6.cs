using UnityEngine;

public sealed class attackhitbox6
{
    public Vector2 position, velocity;
    public bool reflected;
    public float life = 7;

    public attackhitbox6(Vector2 origin, Vector2 aim, float speed)
    {
        position = origin;
        velocity = (aim - origin).normalized * speed;
    }

    public bool Tick(CorenBoss game, float dt)
    {
        life -= dt;
        if (reflected)
            velocity = (game.fight.pos - position).normalized * 22;
        position += velocity * dt;
        if (reflected && Vector2.Distance(position, game.fight.pos) < 1.25f)
        {
            game.fight.Damage(game, 24);
            return true;
        }
        if (!reflected && Vector2.Distance(position, game.hero.pos + Vector2.up * 1.2f) < 1.12f)
        {
            if (!game.Incoming(13, false)) return true;
            reflected = true;
        }
        return life <= 0 || Mathf.Abs(position.x) > 16 || position.y < -.6f;
    }
}
