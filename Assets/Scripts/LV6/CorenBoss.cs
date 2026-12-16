using UnityEngine;
using UnityEngine.SceneManagement;

public class CorenBoss : MonoBehaviour
{
    public Atreus6PlayerSuperclassa hero;
    public SpriteRenderer coren, lyra, marcus, sky, floor, dial, glass;
    public Sprite[] auraFrames;
    public bool midnight;
    public HourRoom room;
    public HourMode mode;
    public readonly CorenStateMachine fight = new CorenStateMachine();
    public bool bell, mirror, memory, metMarcus, metLyra, introSeen;
    public float fade, shake, seal, pulse;
    public string prompt, objective, title;
    public string[] lines;
    public int line;
    public float lineTime;
    public bool Fighting => fight.active;
    public HourArt art;
    HourStory ui;
    HitStop6 sound;
    float stop;
    System.Action after;
    static bool carryMemory;
    bool loading;
    System.Action interact;

    void Start()
    {
        Time.timeScale = 1;
        sound = gameObject.AddComponent<HitStop6>();
        art = new HourArt(this);
        ui = new HourStory(this);
        memory = midnight && carryMemory;
        carryMemory = false;
        Enter(midnight ? HourRoom.Midnight : HourRoom.Atrium, -7);
        if (!midnight)
            Say(null, "ATREUS|The same drop of rain. I watched it fall past that window six times.",
                "LYRA|Seven. You missed one while you were blinking.",
                "ATREUS|Coren was right behind me.",
                "LYRA|She reached the clock before us. Go on. Ask me what it cost her.");
    }

    void Say(System.Action done, params string[] script)
    {
        lines = script;
        line = 0;
        lineTime = 0;
        after = done;
        mode = HourMode.Story;
        Chime(392);
    }

    void Enter(HourRoom next, float x)
    {
        room = next;
        mode = HourMode.Walking;
        fight.active = false;
        fight.bolts.Clear();
        stop = shake = seal = pulse = 0;
        prompt = objective = "";
        hero.maxHealth = memory ? 125 : 100;
        hero.ResetAt(x);
        fade = 1;
        title = HourStory.Names[(int)room];
        art.ChangeRoom();
        Chime(262);
        if (next == HourRoom.Bell && !bell) fight.Begin(96);
        if (next == HourRoom.Crypt && !memory) fight.Begin(130);
        if (next == HourRoom.Crown || next == HourRoom.Midnight)
        {
            bool last = next == HourRoom.Midnight;
            System.Action begin = () => fight.Begin(last ? 420 : 315);
            if (introSeen) begin();
            else
            {
                introSeen = true;
                if (last)
                    Say(begin, "COREN|You broke the hour. Now every second I borrowed is coming back at once.",
                        "ATREUS|Give me half.", "COREN|You have no idea how long a second can be.");
                else
                    Say(begin, "ATREUS|You followed me all this way. Why shut the door now?",
                        "COREN|I watched you die on these steps. Then I turned the hand back.",
                        "COREN|The second time I was faster. You still died.",
                        "ATREUS|How many times, Coren?",
                        "COREN|I stopped counting when I forgot the sound of my own voice.");
            }
        }
    }

    void Offer(float x, string label, System.Action action)
    {
        if (Mathf.Abs(hero.pos.x - x) > 2 || hero.pos.y > .7f) return;
        prompt = label;
        interact = action;
    }

    void Explore(float dt)
    {
        interact = null;
        prompt = "";
        switch (room)
        {
            case HourRoom.Atrium:
                objective = bell && mirror ? "Return to the central clock" : "Find the two seals   /   West bell   +   East mirror";
                Offer(-12, "West   /   Foundry", () => Enter(HourRoom.Foundry, 10));
                Offer(12, "East   /   Archive", () => Enter(HourRoom.Archive, -10));
                Offer(-5, "Speak to Lyra", () => {
                    if (metLyra && bell && mirror)
                    {
                        Say(null, "LYRA|She'll pretend she's forgotten you. Don't believe her.");
                        return;
                    }
                    metLyra = true;
                    Say(null, "LYRA|Coren tore a single hour out of the day. We are living inside it.",
                        "LYRA|Marcus hid the bell's tongue in the west. I hid its reflection in the east.",
                        "LYRA|Bring them together and the stair will remember where it leads.");
                });
                Offer(0, bell && mirror ? "Ascend to Coren" : "Read the inscription", () => {
                    if (bell && mirror) Enter(HourRoom.Crown, -7);
                    else Say(null, "THE DIAL|One voice to wake the hour. One reflection to let it go.");
                });
                break;
            case HourRoom.Foundry:
                objective = bell ? "East to the Atrium   /   The bell is yours" : "Visit Marcus   /   West to the Bell Warden";
                Offer(12, "East   /   Atrium", () => Enter(HourRoom.Atrium, -10));
                Offer(-12, "West   /   Bell vault", () => Enter(HourRoom.Bell, 8));
                Offer(3, "Speak to Marcus", () => {
                    if (metMarcus && bell)
                    {
                        Say(null, "MARCUS|You let the bell finish its song. I think you're ready for her now.");
                        return;
                    }
                    metMarcus = true;
                    Say(null, "MARCUS|I cast that bell from the swords of men who never made it home.",
                        "MARCUS|When the red line closes, parry. The Warden will ring like a struck cup.",
                        "MARCUS|Or jump the low strike and walk beneath the high one. I won't tell anyone.");
                });
                Offer(-4, "Practice a parry", () => { pulse = 1.35f; Chime(330); });
                if (pulse > 0 && (pulse -= dt) <= 0)
                {
                    bool success = hero.guard > 0;
                    if (success) hero.aura = 100;
                    Burst(hero.pos + Vector2.up, success ? HourArt.Mint : HourArt.Rose);
                    Chime(success ? 880 : 155);
                }
                break;
            case HourRoom.Bell:
                objective = "Bell seal recovered   /   Return east";
                Offer(12, "East   /   Foundry", () => Enter(HourRoom.Foundry, -10));
                break;
            case HourRoom.Archive:
                objective = mirror ? "The lower archive is open   /   Optional memory below" : "East to the twin plates   /   Q leaves an echo";
                Offer(-12, "West   /   Atrium", () => Enter(HourRoom.Atrium, 10));
                Offer(12, "East   /   Mirror chamber", () => Enter(HourRoom.Mirror, -10));
                Offer(0, mirror ? "Descend   /   The lost memory" : "Examine the sealed hatch", () => {
                    if (mirror) Enter(HourRoom.Crypt, -8);
                    else Say(null, "LYRA'S NOTE|Leave an echo on one plate with Q. Stand on the other until the glass sings.",
                        "LYRA'S NOTE|Press Q again to return to your echo. Your wounds travel with you.");
                });
                Offer(6, "Read a torn page", () => Say(null, "COREN'S JOURNAL|Day 41. Atreus asked why I keep looking at his hands.",
                    "COREN'S JOURNAL|I couldn't tell him. I was checking whether they were still warm."));
                break;
            case HourRoom.Mirror:
                objective = mirror ? "Mirror seal recovered   /   Return west" : "Q on one plate   /   Stand on the other for one second";
                Offer(-12, "West   /   Archive", () => Enter(HourRoom.Archive, 10));
                if (!mirror)
                {
                    bool paired = hero.anchorLife > 0 && hero.anchor.y < .2f && !hero.Air &&
                        Mathf.Abs(Mathf.Abs(hero.pos.x) - 6) < 1.3f &&
                        Mathf.Abs(hero.pos.x + hero.anchor.x) < 1.5f &&
                        Mathf.Abs(Mathf.Abs(hero.anchor.x) - 6) < 1.3f;
                    seal = paired ? seal + dt : 0;
                    if (seal >= 1)
                    {
                        mirror = true;
                        Burst(hero.pos + Vector2.up, HourArt.Mint);
                        Say(null, "LYRA|Two moments, standing side by side. She taught you that, didn't she?",
                            "LYRA|The hatch in the Archive just opened. There is one memory Coren never let me read.");
                    }
                }
                break;
            case HourRoom.Crypt:
                objective = "Memory restored   /   Return west";
                Offer(-12, "Rise   /   Archive", () => Enter(HourRoom.Archive, 2));
                break;
        }
        if (interact != null && Input.GetKeyDown(KeyCode.E)) interact();
    }

    void Won()
    {
        fight.bolts.Clear();
        stop = 0;
        Chime(988);
        if (room == HourRoom.Bell)
        {
            bell = true;
            Say(null, "MARCUS|Hear that? For the first time in years, the note has an end.");
        }
        else if (room == HourRoom.Crypt)
        {
            memory = true;
            hero.health = hero.maxHealth = 125;
            Say(null, "A MEMORY   /   COREN|If I forget how to stop, remind me of the river.",
                "A MEMORY   /   ATREUS|The one we crossed in winter?",
                "A MEMORY   /   COREN|You took my hand. We crossed together.   [+25 vitality]");
        }
        else if (!midnight)
            Say(() => { carryMemory = memory; Load("LV6Scene2"); },
                "COREN|Can you hear them? Every bell we silenced.", "ATREUS|Then we let them ring.");
        else
        {
            coren.GetComponent<Animator>().SetTrigger("Death");
            if (memory)
                Say(End, "ATREUS|Remember the river. You took my hand.",
                    "COREN|The ice was breaking.", "ATREUS|It held long enough for two.",
                    "LYRA|At dawn, I saw two sets of footprints in the snow.");
            else
                Say(End, "COREN|Go. I can hold the door for one last second.",
                    "ATREUS|I'll come back for you.", "MARCUS|The clock started again. Its second hand is missing.");
        }
    }

    void End() { mode = HourMode.Ending; Chime(523); }
    void Load(string scene)
    {
        loading = true;
        SceneManager.LoadScene(scene);
    }
    public void Burst(Vector2 p, Color c) { art.Burst(p, c); }
    public void Chime(int hz) { sound.Note(hz); }
    public void Impact(float seconds) { stop = seconds; shake = .13f; Chime(112); }

    public bool Incoming(int damage, bool melee)
    {
        if (hero.guard > 0)
        {
            hero.aura = Mathf.Min(100, hero.aura + 26);
            hero.guard = 0;
            hero.guardCD = .18f;
            hero.grace = .35f;
            Burst(hero.pos + Vector2.up, HourArt.Mint);
            Chime(melee ? 920 : 1150);
            return true;
        }
        if (!hero.Dashing && hero.grace <= 0)
        {
            hero.Hurt(damage);
            Burst(hero.pos + Vector2.up, HourArt.Rose);
            Impact(.08f);
        }
        return false;
    }

    void Update()
    {
        if (loading) return;
        float dt = Mathf.Min(.04f, Time.unscaledDeltaTime);
        if (mode == HourMode.Story)
        {
            lineTime += dt;
            bool skip = Input.GetKeyDown(KeyCode.Escape);
            if (skip || (lineTime > .15f && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0))))
            {
                if (skip || ++line >= lines.Length)
                {
                    mode = HourMode.Walking;
                    var done = after;
                    after = null;
                    done?.Invoke();
                }
                else { lineTime = 0; Chime(495); }
            }
            return;
        }
        if (mode == HourMode.Ending || mode == HourMode.Fallen)
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                if (mode == HourMode.Ending) Load("LV6Scene1");
                else Enter(room, -7);
            }
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            mode = mode == HourMode.Pause ? HourMode.Walking : HourMode.Pause;
            return;
        }
        if (mode == HourMode.Pause) return;
        shake = Mathf.Max(0, shake - dt);
        if (stop > 0) { stop -= dt; return; }
        fade = Mathf.Max(0, fade - dt * 3);
        int power = hero.Tick(this, dt);
        if (!Fighting) { Explore(dt); return; }
        prompt = "";
        objective = "";
        Vector2 delta = fight.pos - hero.pos - Vector2.up * 1.35f;
        if (power > 0 && Mathf.Abs(delta.x) < (power > 20 ? 3.9f : 3.3f)
            && Mathf.Abs(delta.y) < 2.25f && delta.x * hero.facing > -.9f)
        {
            // A winding clock resists direct hits. Parries and reflected needles
            // bypass this protection and create a longer opening.
            fight.Damage(this, fight.cue.move == HourMove.Rest ? power : Mathf.Max(1, power / 3));
            hero.aura = Mathf.Min(100, hero.aura + 11);
        }
        if (fight.active) fight.Tick(this, dt);
        if (hero.health <= 0) mode = HourMode.Fallen;
        else if (!fight.active) Won();
    }

    void LateUpdate()
    {
        if (loading) return;
        float speed = mode == HourMode.Pause || stop > 0 ? 0 : 1;
        hero.anim.speed = speed;
        coren.GetComponent<Animator>().speed = speed;
        hero.Draw();
        art.Render(mode == HourMode.Pause ? 0 : Mathf.Min(.04f, Time.unscaledDeltaTime));
    }

    void OnGUI() { if (ui != null && !loading) ui.Draw(); }
    void OnDestroy() { art?.Dispose(); }
}
