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
    public bool bell, mirror, memory, metMarcus, metLyra, introSeen, knowsEcho;
    public float fade, shake, seal, pulse;
    public string prompt, objective, title;
    public string[] lines;
    public int line;
    public float lineTime;
    public bool Fighting => fight.active;
    public readonly HourDistrict map = new HourDistrict();
    public HourArt art;
    public float found;
    float entry;
    static int carryRelics;
    HourStory ui;
    HourAudio sound;
    float stop;
    System.Action after;
    static bool carryMemory, carryMetLyra;
    bool loading;
    System.Action interact;

    void Start()
    {
        Time.timeScale = 1;
        sound = gameObject.AddComponent<HourAudio>();
        hero.anim.enabled = false;
        coren.GetComponent<Animator>().enabled = false;
        hero.body.enabled = hero.slash.enabled = coren.enabled = lyra.enabled = marcus.enabled = false;
        map.relics = midnight ? carryRelics : 0;
        carryRelics = 0;
        art = new HourArt(this);
        ui = new HourStory(this);
        memory = midnight && carryMemory;
        metLyra = midnight && carryMetLyra;
        carryMemory = carryMetLyra = false;
        Enter(midnight ? HourRoom.Midnight : HourRoom.Atrium, -7);
        if (!midnight)
            Say(null, "ATREUS|The same drop of rain. I watched it fall past that window six times.",
                "LYRA|Seven. You missed one while you were blinking.",
                "ATREUS|Coren was right behind me.",
                "LYRA|She reached the clock before us. Go on. Ask me what it cost her.");
    }

    void Say(System.Action done, params string[] script)
    {
        hero.Settle();
        if (room == HourRoom.Crown || room == HourRoom.Midnight)
        {
            hero.pos = new Vector2(-4,0);
            hero.facing = 1;
        }
        else if (room == HourRoom.Atrium && Mathf.Abs(hero.pos.x+5)<2)
            hero.pos.x = -7;
        else if (room == HourRoom.Foundry && Mathf.Abs(hero.pos.x-3)<2)
            hero.pos.x = 1;
        if (room==HourRoom.Mirror && Mathf.Abs(hero.pos.x+5)<2) hero.pos.x=-7;
        if (room==HourRoom.Bell && Mathf.Abs(hero.pos.x-3)<2) hero.pos.x=1;
        if(room==HourRoom.Atrium || room==HourRoom.Mirror) hero.facing=hero.pos.x<-5?-1:1;
        if(room==HourRoom.Foundry || room==HourRoom.Bell) hero.facing=hero.pos.x<3?-1:1;
        stop = shake = pulse = 0;
        fight.flash = 0;
        art.ClearCombat();
        // The player can visit the Archive and Mirror without talking to the stranger.
        if (!metLyra)
            for (int i = 0; i < script.Length; i++)
            {
                if (script[i].StartsWith("LYRA|")) script[i] = "???" + script[i].Substring(4);
                else if (script[i].StartsWith("LYRA'S NOTE|")) script[i] = "UNSIGNED NOTE" + script[i].Substring(11);
            }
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
        // The Archive objective introduces Q; midnight is only reachable afterwards.
        knowsEcho |= next == HourRoom.Archive || next == HourRoom.Midnight;
        map.Build(next);
        found = 0;
        entry = x;
        mode = HourMode.Walking;
        fight.active = false;
        fight.bolts.Clear();
        stop = shake = seal = pulse = 0;
        prompt = objective = "";
        hero.maxHealth = (memory ? 125 : 100) + map.Bonus;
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
            System.Action begin = () => fight.Begin(last ? 540 : 395);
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
                Offer(1-map.edge, "West   /   Foundry", () => Enter(HourRoom.Foundry, 63));
                Offer(map.edge-1, "East   /   Archive", () => Enter(HourRoom.Archive, -69));
                Offer(-5, metLyra ? "Speak to Lyra" : "Speak to ???", () => {
                    if (metLyra && bell && mirror)
                    {
                        Say(null, "LYRA|She'll pretend she's forgotten you. Don't believe her.");
                        return;
                    }
                    string greeting = metLyra ? "LYRA|Coren tore a single hour out of the day." :
                        "???|I'm Lyra. I was here when Coren stole the hour.";
                    metLyra = true;
                    Say(null, greeting, "LYRA|We're living inside that hour. It keeps starting over.",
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
                Offer(map.edge-1, "East   /   Atrium", () => Enter(HourRoom.Atrium, -51));
                Offer(1-map.edge, "West   /   Bell vault", () => Enter(HourRoom.Bell, 8));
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
                Offer(map.edge-1, "East   /   Foundry", () => Enter(HourRoom.Foundry, -63));
                break;
            case HourRoom.Archive:
                objective = mirror ? "The lower archive is open   /   Optional memory below" : "East to the twin plates   /   Q leaves an echo";
                Offer(1-map.edge, "West   /   Atrium", () => Enter(HourRoom.Atrium, 51));
                Offer(map.edge-1, "East   /   Mirror chamber", () => Enter(HourRoom.Mirror, -21));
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
                Offer(1-map.edge, "West   /   Archive", () => Enter(HourRoom.Archive, 69));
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
                Offer(1-map.edge, "Rise   /   Archive", () => Enter(HourRoom.Archive, 2));
                break;
        }
        if (map.Wide && hero.pos.y > 13.8f && !hero.Air)
        {
            if (Mathf.Abs(hero.pos.x-map.relicX)<3 && !map.Collected)
            {
                map.relics |= map.bit;
                hero.maxHealth += 8;
                hero.health = hero.maxHealth;
                found = 3;
                Chime(880);
                Burst(hero.pos + Vector2.up, HourArt.Mint);
            }
            if (Mathf.Abs(Mathf.Abs(hero.pos.x)-32)<3)
            {
                bool west = hero.pos.x < 0;
                HourRoom dest = room == HourRoom.Atrium ? (west ? HourRoom.Foundry : HourRoom.Archive)
                    : room == HourRoom.Archive ? (west ? HourRoom.Atrium : HourRoom.Foundry)
                    : west ? HourRoom.Archive : HourRoom.Atrium;
                prompt = "Skyway   /   " + HourStory.Names[(int)dest];
                interact = () => Enter(dest, west ? 8 : -8);
            }
        }
        bool crossing = Mathf.Abs(hero.pos.x) >= map.edge-.01f && hero.Speed*hero.pos.x > 0;
        if (interact != null && (Input.GetKeyDown(KeyCode.E) || crossing)) interact();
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
            hero.health = hero.maxHealth = 125 + map.Bonus;
            Say(null, "A MEMORY   /   COREN|If I forget how to stop, remind me of the river.",
                "A MEMORY   /   ATREUS|The one we crossed in winter?",
                "A MEMORY   /   COREN|You took my hand. We crossed together.   [+25 vitality]");
        }
        else if (!midnight)
            Say(() => { carryMemory = memory; carryMetLyra = metLyra; carryRelics = map.relics; Load("LV6Scene2"); },
                "COREN|Can you hear them? Every bell we silenced.", "ATREUS|Then we let them ring.");
        else
        {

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
            hero.aura = Mathf.Min(100, hero.aura + 18);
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

    void FinishDialogue()
    {
        mode = HourMode.Walking;
        var done = after;
        after = null;
        done?.Invoke();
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
                    FinishDialogue();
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
                else Enter(room, entry);
            }
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            mode = mode == HourMode.Pause ? HourMode.Walking : HourMode.Pause;
            return;
        }
        if (mode == HourMode.Pause || (!Fighting && Input.GetKey(KeyCode.Tab))) return;
        shake = Mathf.Max(0, shake - dt);
        if (stop > 0) { hero.Capture(); stop -= dt; return; }
        fade = Mathf.Max(0, fade - dt * 3);
        int power = hero.Tick(this, dt);
        if (!Fighting)
        {
            found -= dt;
            map.Tick(this,dt,power);
            if (hero.health <= 0) mode = HourMode.Fallen;
            else Explore(dt);
            return;
        }
        prompt = "";
        objective = "";
        Vector2 delta = fight.pos - hero.pos - Vector2.up * 1.35f;
        if (power > 0 && Mathf.Abs(delta.x) < (power > 20 ? 3.9f : 3.3f)
            && Mathf.Abs(delta.y) < 2.25f && delta.x * hero.facing > -.9f)
        {
            // A winding clock resists direct hits. Parries and reflected needles
            // bypass this protection and create a longer opening.
            bool open = fight.cue.move == HourMove.Rest;
            fight.Damage(this, open ? power : Mathf.Max(1, power / 3));
            hero.aura = Mathf.Min(100, hero.aura + (open ? 10 : 3));
            fight.armor = open ? 0 : .7f;
            if (!open)
            {
                // A dull steel clink replaces the gold hit so the reduction reads.
                Burst(fight.pos, HourArt.Steel);
                Chime(1480);
            }
        }
        if (fight.active) fight.Tick(this, dt);
        if (hero.health <= 0) mode = HourMode.Fallen;
        else if (!fight.active) Won();
    }

    void LateUpdate()
    {
        if (loading) return;
        hero.Draw();
        art.Render(mode == HourMode.Pause || stop > 0 || (!Fighting && mode == HourMode.Walking && Input.GetKey(KeyCode.Tab)) ? 0 : Mathf.Min(.04f, Time.unscaledDeltaTime));
    }

    void OnGUI() { if (ui != null && !loading) ui.Draw(); }
    void OnDestroy() { art?.Dispose(); }
}
