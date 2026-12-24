using System.Collections.Generic;
using UnityEngine;

public sealed class CorenStateMachine
{
    public Vector2 pos;
    public int hp, maximum, turn;
    public bool active;
    public readonly List<HourNeedle> bolts = new List<HourNeedle>();
    public readonly CorenState cue = new CorenState();
    public float flash, echoTime, armor;
    public Vector2 echo;
    public bool delayedSeen;
    int chain;
    HourMove previous;
    public bool Guardian => maximum <= 130;

    public void Begin(int amount)
    {
        active = true;
        hp = maximum = amount;
        turn = 0;
        flash = echoTime = armor = chain = 0;
        previous = HourMove.Rest;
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
        // A distant player invites a dive. Repeated close attacks draw a pulse.
        // Follow-ups use a different response from the first strike.
        if (!Guardian && turn > 0)
        {
            float gap = Mathf.Abs(pos.x-player.x);
            if (chain == 0 && gap > 7.5f) cue.move = HourMove.Dive;
            else if (chain == 0 && gap < 2.5f && turn%3 == 1) cue.move = HourMove.Pulse;
            if (chain > 0)
            {
                if (previous == HourMove.Low) cue.move = HourMove.High;
                else if (previous == HourMove.Dive || previous == HourMove.Cut) cue.move = HourMove.Low;
                else if (previous == HourMove.Needles) cue.move = HourMove.Dive;
                else cue.move = gap < 5 ? HourMove.Cut : HourMove.Needles;
            }
            if (cue.move == previous) cue.move = previous == HourMove.Return ? HourMove.Storm : HourMove.Return;
        }
        previous = cue.move;
        turn++;
        cue.source = pos;
        cue.x = Mathf.Clamp(player.x, -11, 11);
        cue.y = 1.3f;
        cue.radius = 2.7f;
        float wind = Guardian ? 1.12f : rage ? .67f : last ? .78f : .94f;
        if (chain>0) wind = Mathf.Max(.57f,wind-.12f);
        if (cue.move==HourMove.Dive && !Guardian)
            cue.x = Mathf.Clamp(player.x + game.hero.Speed*.18f,-11,11);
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
        armor -= dt;
        if (echoTime > 0 && (echoTime -= dt) <= 0)
        {
            bool countered = Vector2.Distance(game.hero.pos+Vector2.up,echo) < 2.3f
                && game.Incoming(17,true);
            game.Burst(echo,countered ? HourArt.Mint : HourArt.Rose);
            if(game.hero.health<=0) return;
            // Same payoff as parrying the strike it repeats.
            if (countered)
            {
                Damage(game, 18);
                chain = 0;
                if (active) Rest(1.56f);
                return;
            }
        }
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
                bolts.Add(new HourNeedle(pos, aim + Vector2.up * i * 1.9f, last ? 13 : 9));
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
                parried = game.Incoming(last ? 24 : Guardian ? 15 : 19, true);
                if (cue.move == HourMove.Return && before > game.hero.health)
                    hp = Mathf.Min(maximum, hp + 12);
            }
            game.Burst(new Vector2(cue.x, cue.y), parried ? HourArt.Mint : HourArt.Rose);
        }
        if (parried) Damage(game, 18);
        if (!active) return;
        if (!Guardian && !parried)
        {
            if (last && chain == 0)
            {
                echo = game.hero.pos + Vector2.up;
                echoTime = 1.05f;
                delayedSeen = true;
            }
            int extra = last ? (hp < maximum*.4f ? 2 : 1) : (turn%3==1 ? 1 : 0);
            if (chain < extra)
            {
                chain++;
                WindUp(game);
                return;
            }
        }
        chain = 0;
        if (parried) echoTime = 0;
        Rest(parried ? 1.56f : last ? .73f : Guardian ? 1.25f : .98f);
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
        Vector2 from = position;
        position += velocity * dt;
        if (reflected && Swept(from - game.fight.pos, position - game.fight.pos, 1.25f))
        {
            game.fight.Damage(game, 24);
            return true;
        }
        // Relative to the hero, so a dash cannot skip across a needle between frames.
        Vector2 chest = game.hero.pos + Vector2.up * 1.2f;
        if (!reflected && Swept(from - chest + game.hero.Step, position - chest, 1.12f))
        {
            if (!game.Incoming(13, false)) return true;
            reflected = true;
        }
        return life <= 0 || Mathf.Abs(position.x) > 16 || position.y < -.6f;
    }

    // Does the straight path from a to b pass within radius of the origin?
    static bool Swept(Vector2 a, Vector2 b, float radius)
    {
        Vector2 d = b - a;
        float t = d.sqrMagnitude > 0 ? Mathf.Clamp01(-Vector2.Dot(a, d) / d.sqrMagnitude) : 0;
        return (a + d * t).sqrMagnitude < radius * radius;
    }
}
