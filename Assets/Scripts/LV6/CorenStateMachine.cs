using System.Collections.Generic;
using UnityEngine;

public sealed class CorenStateMachine
{
    public Vector2 pos;
    public int hp, maximum, turn;
    public bool active;
    public readonly List<HourNeedle> bolts = new List<HourNeedle>();
    public readonly CorenState cue = new CorenState();
    public float flash;
    public bool Guardian => maximum <= 130;

    public void Begin(int amount)
    {
        active = true;
        hp = maximum = amount;
        turn = 0;
        flash = 0;
        bolts.Clear();
        pos = new Vector2(7, 1.65f);
        Rest(.95f);
    }

    public void Rest(float seconds)
    {
        cue.move = HourMove.Rest;
        cue.left = cue.duration = seconds;
    }

    public void Damage(CorenBoss game, int amount)
    {
        if (!active) return;
        hp = Mathf.Max(0, hp - amount);
        flash = .12f;
        game.Burst(pos, HourArt.Gold);
        game.Impact(.047f);
        if (hp == 0) active = false;
    }

    void WindUp(CorenBoss game)
    {
        bool last = game.room == HourRoom.Midnight;
        bool rage = last && hp < maximum * .4f;
        var player = game.hero.pos;
        cue.move = game.room == HourRoom.Crypt ? CorenPhase2.Pattern(turn + 2, false)
            : last ? CorenPhase2.Pattern(turn, rage) : CorenPhase1.Pattern(turn, Guardian);
        turn++;
        cue.source = pos;
        cue.x = Mathf.Clamp(player.x, -11, 11);
        cue.y = 1.3f;
        cue.radius = 2.7f;
        float wind = rage ? .76f : last ? .92f : 1.12f;
        switch (cue.move)
        {
            case HourMove.Pulse:
                cue.x = pos.x; cue.y = pos.y; cue.radius = 4.5f; break;
            case HourMove.Return:
                cue.x = player.x; cue.y = player.y + 1; cue.radius = 3.3f; wind += .32f; break;
            case HourMove.Storm:
                cue.radius = 1.65f; break;
        }
        cue.duration = cue.left = wind;
        game.Chime(290);
    }

    public void Tick(CorenBoss game, float dt)
    {
        flash -= dt;
        for (int i = bolts.Count - 1; i >= 0; i--)
        {
            if (bolts[i].Tick(game, dt)) bolts.RemoveAt(i);
            if (!active || game.hero.health <= 0) return;
        }
        cue.left -= dt;
        pos = CorenMovement.Approach(cue, game.hero.pos, pos, dt);
        if (cue.left > 0) return;
        if (cue.move == HourMove.Rest) { WindUp(game); return; }
        bool last = game.room == HourRoom.Midnight;
        bool parried = false;
        if (cue.move == HourMove.Needles)
        {
            Vector2 aim = game.hero.pos + Vector2.up;
            for (int i = -1; i <= 1; i++)
                bolts.Add(new HourNeedle(pos, aim + Vector2.up * i * 1.9f, last ? 11 : 9));
        }
        else
        {
            bool hit = cue.Hits(game.hero.pos);
            if (cue.move == HourMove.Storm)
            {
                for (int i = -4; i <= 4; i++)
                    if (Mathf.Abs(game.hero.pos.x - cue.x - i * 6) < cue.radius) hit = true;
            }
            if (hit)
            {
                float before = game.hero.health;
                parried = game.Incoming(last ? 19 : 15, true);
                if (cue.move == HourMove.Return && before > game.hero.health)
                    hp = Mathf.Min(maximum, hp + 12);
            }
            game.Burst(new Vector2(cue.x, cue.y), parried ? HourArt.Mint : HourArt.Rose);
        }
        if (parried) Damage(game, 18);
        Rest(parried ? 2.05f : last ? .89f : 1.25f);
    }
}

public sealed class HourNeedle
{
    public Vector2 position, velocity;
    public bool reflected;
    public float life = 7;

    public HourNeedle(Vector2 origin, Vector2 aim, float speed)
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
