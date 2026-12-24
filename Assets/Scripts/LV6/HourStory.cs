using UnityEngine;

public sealed class HourStory
{
    public static readonly string[] Names = {
        "The Still Atrium", "The Brass Foundry", "Vault of the Bell", "The Rain Archive",
        "The Twin Mirrors", "The Winter Crypt", "The Crown of Hours", "Midnight, Unbound"
    };
    static readonly Color Night = new Color(.023f,.023f,.062f,.94f);
    readonly CorenBoss g;
    GUIStyle label;

    public HourStory(CorenBoss game) { g=game; }

    // The pause card only lists what the story has already shown.
    public static string Controls(bool echo,bool delayed) =>
        "A / D   Move      Space   Jump      Shift   Dash      E   Interact\nJ or left click   Strike      L or right click   Parry      Hold F   Heal (40 aura)\n"
        + (echo ? "Q   Leave an echo, then press again to return within six seconds\n" : "")
        + "TAB   Map      S   Drop through a ledge" + (delayed ? "      Violet rings mark a delayed strike" : "");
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

    void Chart()
    {
        Box(100,105,1080,505,Night);
        Text("T H E    H O U R W O R K S",130,126,1020,42,21,HourArt.Gold,true);
        Color track=new Color(.34f,.33f,.42f);
        Box(196,338,880,2,track);
        Box(640,222,2,116,track);
        Box(856,338,2,120,track);
        string[] names={"Bell vault","Foundry","Atrium","Archive","Mirrors","Crown","Winter crypt"};
        HourRoom[] rooms={HourRoom.Bell,HourRoom.Foundry,HourRoom.Atrium,HourRoom.Archive,HourRoom.Mirror,HourRoom.Crown,HourRoom.Crypt};
        for(int i=0;i<rooms.Length;i++)
        {
            float x=i==5?640:i==6?856:208+i*216;
            float y=i==5?220:i==6?458:338;
            bool here=g.room==rooms[i] || i==5 && g.midnight;
            bool locked=i==5 && !(g.bell&&g.mirror) && !g.midnight || i==6 && !g.mirror;
            Box(x-76,y-20,152,40,here?HourArt.Mint:Night);
            Text(names[i],x-76,y-20,152,40,17,here?Color.black:locked?Color.grey:Color.white,true);
            if(here) Text("YOU",x-60,y+22,120,22,13,HourArt.Mint,true);
        }
        Text(g.objective,180,486,920,39,17,Color.white,true);
        Text("Climb to the gold arches for skyways and extra vitality. Hold S to drop through a ledge.",130,527,1020,44,17,HourArt.Gold,true);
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
            Box(0,0,1280,32,Night);
            Box(0,530,1280,190,Night);
            Box(444,530,392,1,gold);
            Text(speech[0],90,546,1100,30,17,gold,true);
            Text(speech[1],115,580,1050,75,25,Color.white,true);
            Text("SPACE    Continue          ESC    Skip",395,664,490,29,14,mint,true);
        }
        else if(g.mode==HourMode.Fallen)
            Card("The hour folds back", "Your seals and memories are safe. Try the encounter again.", "R    /    Retry this room");
        else if(g.mode==HourMode.Ending)
            Card(g.memory?"Across the ice":"The missing hand",
                g.memory?"Two voices count the first minute of a new day.":"A page lies beneath the Rain Archive. Its author remembers another way.",
                "R    /    Begin the chapter again");
        else if(g.mode==HourMode.Pause)
            Card("The hour waits",
                Controls(g.knowsEcho,g.fight.delayedSeen),
                "ESC    /    Resume");
        else
        {
            Box(23,21,246,68,Night);
            Meter(38,36,214,p.health/p.maxHealth,HourArt.Rose);
            Meter(38,51,214,p.aura/100,mint);
            Meter(38,67,100,1-p.dashCD/.62f,mint);
            Meter(152,67,100,1-p.guardCD/.72f,gold);
            if(g.Fighting)
            {
                Box(338,610,604,78,Night);
                string name=g.fight.Guardian?(g.room==HourRoom.Crypt?"The Keeper":"Bell Warden"):
                    g.midnight?"Coren, Unbound":"Coren, Keeper of Hours";
                Text(name,340,619,600,34,20,gold,true);
                Meter(361,661,558,g.fight.hp/(float)g.fight.maximum,g.fight.armor>0?HourArt.Steel:HourArt.Rose);
                if(g.fight.armor>0)
                    Text("Armored while winding up   /   Strike in the opening",340,577,600,30,16,HourArt.Steel,true);
            }
            else
            {
                Box(943,21,314,61,Night);
                Text(g.title,947,23,306,30,18,gold,true);
                Text((g.bell?"Bell   +":"Bell   -")+"      "+(g.mirror?"Mirror   +":"Mirror   -")+"      TAB   Map",947,53,306,23,14,mint,true);
            }
            if(p.anchorLife>0 || p.echoCD>0)
                Text(p.anchorLife>0 ? "Recall   "+p.anchorLife.ToString("0.0") : "Echo recharging",38,89,275,33,17,mint);
            if(g.room==HourRoom.Mirror && !g.mirror)
                Meter(505,62,270,g.seal,mint);
            if(!string.IsNullOrEmpty(g.prompt))
            {
                Box(405,587,470,47,Night);
                Text("E     /     "+g.prompt,405,587,470,47,19,gold,true);
            }
            if(g.found>0) Text("A fragment of spring     +8 vitality",350,100,580,48,23,gold,true);
            if(Input.GetKey(KeyCode.Tab) && !g.Fighting) Chart();
            if(g.fade>0) Box(0,0,1280,720,new Color(.02f,.02f,.06f,g.fade));
        }
        GUI.matrix=old;
        GUI.color=previous;
    }
}
