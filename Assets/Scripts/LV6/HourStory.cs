using UnityEngine;

public sealed class HourStory
{
    public static readonly string[] Names = {
        "The Still Atrium", "The Brass Foundry", "Vault of the Bell", "The Rain Archive",
        "The Twin Mirrors", "The Winter Crypt", "The Crown of Hours", "Midnight, Unbound"
    };
    static readonly string[] cues = {
        "Opening   /   Strike now", "Cleave   /   Jump or parry", "Descent   /   Leave the column",
        "Aura   /   Clear the circle", "Low hand   /   Jump", "High hand   /   Stay low",
        "Needles   /   Reflect with parry", "Stolen time   /   Leave the mark", "Fracture   /   Find a gap"
    };
    static readonly Color Night = new Color(.023f,.023f,.062f,.94f);
    readonly CorenBoss g;
    GUIStyle label;

    public HourStory(CorenBoss game) { g=game; }
    void Box(float x,float y,float w,float h,Color c)
    {
        GUI.color=c;
        GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
        GUI.color=Color.white;
    }

    void Text(string s,float x,float y,float w,float h,int size,Color c,bool center=false)
    {
        label.fontSize=size;
        label.normal.textColor=c;
        label.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
        GUI.Label(new Rect(x,y,w,h),s,label);
    }
    void Meter(float x,float y,float width,float value,Color c)
    {
        Box(x,y,width,9,new Color(.16f,.15f,.24f));
        if(value>0) Box(x,y,width*Mathf.Clamp01(value),9,c);
    }

    void Card(string title,string body,string action)
    {
        Box(0,0,1280,720,new Color(.022f,.018f,.055f,.86f));
        Text("E N D L E S S    H O U R      /      V I",0,150,1280,46,17,HourArt.Gold,true);
        Text(title,0,217,1280,76,48,Color.white,true);
        Box(540,315,200,2,HourArt.Gold);
        Text(body,185,345,910,130,22,Color.white,true);
        Text(action,0,520,1280,50,19,HourArt.Mint,true);
    }

    public void Draw()
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(label==null) label=new GUIStyle(GUI.skin.label){wordWrap=true,fontStyle=FontStyle.Bold};
        Matrix4x4 old=GUI.matrix;
        Color previous=GUI.color;
        GUI.matrix=Matrix4x4.Scale(new Vector3(Screen.width/1280f,Screen.height/720f,1));
        Color gold=HourArt.Gold, mint=HourArt.Mint;
        var p=g.hero;
        if(g.mode==HourMode.Story)
        {
            string[] speech=g.lines[g.line].Split('|');
            Box(0,0,1280,72,Night);
            Text(g.title.ToUpperInvariant(),64,16,950,40,18,gold);
            Text((g.line+1)+"   /   "+g.lines.Length,1110,16,120,40,18,gold,true);
            Box(0,514,1280,206,Night);
            Box(65,548,3,114,gold);
            Text(speech[0],90,539,1000,35,18,mint);
            Text(speech[1],90,576,1090,77,26,Color.white);
            Text("SPACE    Continue                 ESC    Skip scene",800,662,440,36,15,gold,true);
        }
        else if(g.mode==HourMode.Fallen)
            Card("The hour folds back", "Your seals and memories are safe. Try the encounter again.", "R    /    Retry this room");
        else if(g.mode==HourMode.Ending)
            Card(g.memory?"Across the ice":"The missing hand",
                g.memory?"Two voices count the first minute of a new day.":"A page lies beneath the Rain Archive. Its author remembers another way.",
                "R    /    Begin the chapter again");
        else if(g.mode==HourMode.Pause)
            Card("The hour waits",
                "A / D   Move      Space   Jump      Shift   Dash      E   Interact\nJ or left click   Strike      L or right click   Parry      Hold F   Heal (40 aura)\nQ   Leave an echo, then press again to return within six seconds\nWest   Bell vault     |     Atrium   Crown     |     East   Mirrors and Crypt",
                "ESC    /    Resume");
        else
        {
            Box(0,0,1280,104,Night);
            Text("ATREUS     "+Mathf.CeilToInt(p.health)+" / "+(int)p.maxHealth,32,8,300,32,17,Color.white);
            Meter(34,44,240,p.health/p.maxHealth,HourArt.Rose);
            Meter(34,61,240,p.aura/100,mint);
            Text("AURA    "+(int)p.aura+"      /      F   HEAL",32,72,290,26,14,mint);
            Text(g.title,300,7,680,39,25,gold,true);
            if(g.Fighting)
            {
                Meter(405,48,470,g.fight.hp/(float)g.fight.maximum,HourArt.Rose);
                string name=g.fight.Guardian?(g.room==HourRoom.Crypt?"The Keeper":"Bell Warden"):"Coren";
                Text(name+"     /     "+cues[(int)g.fight.cue.move],296,62,688,34,17,Color.white,true);
            }
            else Text(g.objective,290,45,700,48,17,Color.white,true);
            Text(g.midnight?"FINAL HOUR":(g.bell?"BELL  +  ":"BELL  -  ")+(g.mirror?"MIRROR  +":"MIRROR  -"),990,10,274,30,16,gold,true);
            Text(p.anchorLife>0?"Q    RECALL   "+p.anchorLife.ToString("0.0"):p.echoCD>0?"ECHO   RECHARGING":"Q    SET ECHO",990,41,274,30,16,mint,true);
            Meter(1005,78,103,1-p.dashCD/.62f,mint);
            Meter(1120,78,103,1-p.guardCD/.72f,gold);
            if(g.room==HourRoom.Mirror && !g.mirror)
                Meter(505,114,270,g.seal,mint);
            if(!string.IsNullOrEmpty(g.prompt))
            {
                Box(405,574,470,48,Night);
                Text("E     /     "+g.prompt,405,574,470,48,20,gold,true);
            }
            Box(0,661,1280,59,Night);
            Text("A D   Move       SPACE   Jump       SHIFT   Dash       J   Strike       L   Parry       Q   Echo       F   Hold to heal       ESC   Guide",
                0,666,1280,42,16,Color.white,true);
            if(g.fade>0) Box(0,0,1280,720,new Color(.02f,.02f,.06f,g.fade));
        }
        GUI.matrix=old;
        GUI.color=previous;
    }
}
