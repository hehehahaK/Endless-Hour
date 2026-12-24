using System.Collections.Generic;
using UnityEngine;

public sealed class HourArt
{
    public static readonly Color Mint = new Color(.42f, 1, .92f);
    public static readonly Color Gold = new Color(1, .81f, .47f);
    public static readonly Color Rose = new Color(1, .32f, .47f);
    public static readonly Color Steel = new Color(.57f, .59f, .72f);
    static readonly Color Ink = new Color(.038f, .036f, .092f);
    readonly CorenBoss g;
    readonly Camera cam;
    readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
    readonly List<Sprite> brushes = new List<Sprite>();
    readonly Sprite bar, ring, halo, orb;
    readonly HourPlayers players = new HourPlayers();
    readonly Transform stage;
    int used;
    float time, lens, cameraX, cameraY;
    Color tint;
    Vector2 burst;
    Color spark;
    float age = 9;

    public HourArt(CorenBoss game)
    {
        g = game;
        cam = g.GetComponent<Camera>();

        g.coren.enabled = false;
        stage = new GameObject("Hourworks").transform;
        bar = Brush(0);
        ring = Brush(1);
        halo = Brush(2);
        orb = Brush(3);
        Sort(g.sky, -100);
        Sort(g.floor, -15);
        Sort(g.dial, -70);
        Sort(g.glass, -8);
        Sort(g.marcus, -4);
        Sort(g.lyra, -4);
        Sort(g.hero.body, 20);
        Sort(g.hero.slash, 24);
        Sort(g.coren, 10);
    }

    static void Sort(SpriteRenderer sr, int order)
    {
        sr.sortingLayerID = 0;
        sr.sortingOrder = order;
    }

    Sprite Brush(int type)
    {
        int n = type == 0 ? 2 : type == 1 ? 256 : 64;
        var texture = new Texture2D(n, n, TextureFormat.RGBA32, true);
        texture.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float d = new Vector2((2*x+1f)/n-1, (2*y+1f)/n-1).magnitude;
            float alpha = type == 0 ? 1 : type == 1 ? Mathf.Clamp01(2 - Mathf.Abs(d - .98f)*125)
                : type == 2 ? Mathf.Pow(Mathf.Clamp01(1-d), 2.6f) : Mathf.Clamp01((1-d)*30);
            texture.SetPixel(x, y, new Color(1, 1, 1, alpha));
        }
        texture.Apply(true, true);
        var sprite = Sprite.Create(texture, new Rect(0,0,n,n), Vector2.one*.5f, n, 0, SpriteMeshType.FullRect);
        brushes.Add(sprite);
        return sprite;
    }

    public void Dispose()
    {
        players.Dispose();
        foreach (var sprite in brushes)
        {
            if (!sprite) continue;
            Object.Destroy(sprite.texture);
            Object.Destroy(sprite);
        }
        if (stage) Object.Destroy(stage.gameObject);
    }

    void Paint(Sprite shape, Vector2 pos, float w, float h, Color color, int layer, float degrees = 0)
    {
        if (!shape) return;
        if (used == pool.Count)
        {
            var obj = new GameObject("Inlay");
            obj.transform.SetParent(stage, false);
            pool.Add(obj.AddComponent<SpriteRenderer>());
        }
        var sr = pool[used++];
        sr.enabled = true;
        sr.sprite = shape;
        sr.color = color;
        sr.sortingOrder = layer;
        sr.transform.SetPositionAndRotation(pos, Quaternion.Euler(0,0,degrees));
        Vector2 size = shape.bounds.size;
        sr.transform.localScale = new Vector3(w/size.x, h/size.y, 1);
    }

    static Color A(Color c, float a) { c.a = a; return c; }
    static Vector2 P(float x, float y) { return new Vector2(x, y); }
    void Circle(Vector2 p, float r, Color c, int z) { Paint(ring,p,r*2,r*2,c,z); }
    void Glow(Vector2 p, float r, Color c, int z) { Paint(halo,p,r*2,r*2,c,z); }
    void Stroke(Vector2 a, Vector2 b, float width, Color c, int z)
    {
        Vector2 d = b-a;
        Paint(bar,(a+b)*.5f,d.magnitude,width,c,z,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
    }

    public void ChangeRoom()
    {
        Color[] colors = { Mint, Gold, new Color(1,.56f,.26f), new Color(.52f,.76f,1),
            new Color(.73f,.58f,1), new Color(.97f,.42f,.72f), Gold, Rose };
        tint = colors[(int)g.room];
        age = 9;
        lens = 0;
    }

    public void Burst(Vector2 at, Color c) { burst = at; spark = c; age = 0; }

    static void Fit(SpriteRenderer sr, float w, float h, Vector2 center)
    {
        if (!sr.sprite) return;
        Vector2 s = sr.sprite.bounds.size;
        sr.transform.localScale = new Vector3(w/s.x,h/s.y,1);
        sr.transform.position += (Vector3)center - sr.bounds.center;
    }

    void Architecture(float pan)
    {
        float axis = 4.25f + Mathf.Sin(time*.5f)*.1f;
        Vector2 center = P(pan*.25f,axis);
        bool broken = g.room == HourRoom.Midnight || g.room == HourRoom.Crypt;
        g.dial.transform.position = center;
        g.dial.transform.localScale = Vector3.one * (broken ? 1.56f : 1.09f);
        g.dial.transform.rotation = Quaternion.Euler(0,0,time*(broken ? 6 : -1.4f));
        g.dial.color = A(tint,.48f);
        Glow(center,7,A(tint,.36f),-80);
        Circle(center,4.4f,A(tint,.58f),-63);
        Circle(center,4.58f,A(Gold,.3f),-63);
        for (int i=0;i<48;i++)
        {
            float a = i*Mathf.PI/24 + time*.024f;
            Vector2 n = P(Mathf.Cos(a),Mathf.Sin(a));
            Stroke(center+n*4.4f,center+n*(i%4==0?4.02f:4.25f),i%4==0 ? .058f : .026f,A(tint,.7f),-62);
        }
        for (int i=0;i<2;i++)
        {
            float a = time*(i==0 ? -.35f : -.054f);
            Stroke(center,center+P(Mathf.Cos(a),Mathf.Sin(a))*(i==0?3.8f:2.6f),.065f,A(Gold,.75f),-58);
        }
        int count = g.room==HourRoom.Archive ? 5 : broken ? 2 : 3;
        for (int sign=-1;sign<=1;sign+=2)
        for (int i=0;i<count;i++)
        {
            float x = sign*(5.6f+i*8f/count)+pan*.45f;
            float h = 6 + i*.75f + (broken ? Mathf.Sin(time+i)*.8f : 0);
            Paint(bar,P(x,h/2),.76f,h,A(Ink,.8f),-52);
            Stroke(P(x+.28f,0),P(x+.28f,h),.035f,A(tint,.46f),-51);
            for(int j=0;j<3;j++)
                Paint(bar,P(x,h-.18f*j),1.32f-.16f*j,.1f,A(tint,.5f),-49);
            Stroke(P(x,h),P(x-sign*3,h+3),.38f,A(Ink,.86f),-52);
            float drop = 1.1f + .7f*Mathf.Sin(i*9+(int)g.room);
            Vector2 lamp = P(x-sign*.95f,h-drop);
            Stroke(P(lamp.x,h+1),lamp,.025f,tint,-48);
            Paint(bar,lamp,.23f,.23f,Gold,-45,45);
            Glow(lamp,1.55f,A(tint,.68f),-46);
        }
        for(int i=0;i<54;i++)
        {
            float x = Mathf.Repeat(i*9.71f+Mathf.Sin(time*.38f+i)*.45f,32)-16;
            float y = Mathf.Repeat(i*3.43f+time*(.24f+i%5*.065f),11);
            float w = .028f+i%4*.014f;
            Paint(bar,P(x,y),w,w,A(tint,.5f+.38f*Mathf.Sin(time*2+i)),-20,45);
        }
        Stroke(P(-15,0),P(15,0),.07f,tint,-10);
        for(int i=-14;i<=14;i++)
            Stroke(P(i,0),P(i,i%3==0?-.37f:-.16f),.04f,A(Gold,.72f),-9);
    }
    void Beacon(float x, Color c)
    {
        Vector2 p = P(x,1.85f+.16f*Mathf.Sin(time*2+x));
        Glow(p,2.3f,A(c,.65f),-7);
        Paint(bar,p,.44f,.44f,c,-5,45);
        Circle(p,.58f,c,-5);
        Stroke(P(x,0),p,.024f,c,-6);
    }

    void Details()
    {
        bool forge = g.room == HourRoom.Foundry || g.room == HourRoom.Bell;
        bool library = g.room == HourRoom.Archive;
        bool ice = g.room == HourRoom.Crypt || g.room == HourRoom.Mirror;
        for(int side=-1;side<=1;side+=2)
        {
            if(forge)
            {
                for(int i=0;i<3;i++)
                {
                    float x=side*(5.5f+i*3.4f);
                    float y=4.55f+i*.8f+Mathf.Sin(time*1.7f+i)*.37f;
                    Stroke(P(x,y),P(x,13),.12f,Ink,-32);
                    Paint(g.dial.sprite,P(x,y),3.1f,3.1f,A(Gold,.68f),-31,side*time*28);
                    Glow(P(x,.4f),3.6f,A(Rose,.63f),-27);
                }
            }
            if(library)
            {
                for(int level=0;level<5;level++)
                {
                    float y=1.7f+level*1.26f;
                    Paint(bar,P(9*side,y),8,.16f,Gold,-33);
                    for(int j=0;j<15;j++)
                    {
                        float h=.62f+.4f*Mathf.Abs(Mathf.Sin(level*5+j*2));
                        Paint(bar,P(side*(5.42f+j*.5f),y+h*.5f),.43f,h,
                            Color.Lerp(Ink,tint,.16f+.22f*Mathf.Abs(Mathf.Cos(level+j))),-34);
                    }
                }
            }
            if(ice)
            {
                for(int j=0;j<12;j++)
                {
                    float x=side*(2+j*1.22f);
                    float h=1.8f+3.4f*Mathf.Abs(Mathf.Cos(j*7));
                    Paint(bar,P(x,h*.35f),.64f,h,A(tint,.22f),-33,side*(15+j));
                    Stroke(P(x,0),P(x-side*h*.37f,h*.78f),.04f,A(Mint,.46f),-32);
                }
            }
            if(g.room==HourRoom.Atrium)
            {
                bool lit = side<0 ? g.bell : g.mirror;
                Vector2 p=P(side*1.85f,3.25f);
                Circle(p,.43f,lit?Gold:tint,1);
                Paint(bar,p,.42f,.42f,lit?Gold:Ink,2,45);
                if(lit) Glow(p,1.75f,Gold,0);
            }
            if(g.room==HourRoom.Midnight)
            {
                for(int j=0;j<12;j++)
                {
                    float angle=time*.33f+j*2.4f;
                    Vector2 p=P(side*(3+j*.9f)+Mathf.Sin(angle),4.5f+Mathf.Cos(angle*2)*3.5f);
                    Paint(bar,p,.24f,.74f,A(Rose,.47f),-29,angle*90);
                }
            }
        }
    }

    public void ClearCombat() { age = 99; }

    void District(float cx,float cy,float extent)
    {
        if(!g.map.Wide) return;
        float edge=g.map.edge;
        for(int i=-10;i<=10;i++)
        {
            float x=i*8;
            if(Mathf.Abs(x-cx)>extent+9 || Mathf.Abs(x)>edge+3) continue;
            float h=8+3*Mathf.Sin(i*19.3f);
            float px=x+(cx-x)*.22f;
            Paint(bar,P(px,h/2),2.4f,h,A(Ink,.65f),-57);
            Circle(P(px,h),1.19f,A(tint,.34f),-56);
            for(int j=1;j<6;j++)
                Paint(bar,P(px+.49f*Mathf.Cos(j*3.14f),j*h/6),.12f,.51f,A(Gold,.52f),-55);
            Stroke(P(x,0),P(x+8,0),.075f,tint,-6);
            for(int j=0;j<7;j++)
            {
                Vector2 p=P(x+j,cy+Mathf.Repeat(time*.44f+i*21+j*3.7f,16)-8);
                Paint(bar,p,.045f,.045f,A(tint,.58f),-16,45);
            }
        }
        foreach(var s in g.map.shelves)
        {
            if(Mathf.Abs(s.x-cx)>extent+4) continue;
            Vector2 p=P(s.x,s.y);
            Paint(bar,p-P(0,.28f),s.width,.54f,Ink,-5);
            Paint(bar,p-P(0,.1f),s.width,.17f,A(tint,.9f),-4);
            Paint(bar,p-P(0,.46f),s.width-.6f,.05f,Gold,-3);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Vector2 end=p+P(sign*(s.width/2-.3f),-.3f);
                Paint(bar,end,.36f,.36f,Gold,-2,45);
                Stroke(end,p-P(0,1.12f),.11f,Ink,-5);
            }
            if(s.y>13)
            {
                bool prize=!g.map.Collected && Mathf.Abs(g.map.relicX-s.x)<1;
                Circle(p+P(0,1.8f),1.69f,tint,-4);
                Circle(p+P(0,1.8f),1.45f,A(Gold,.62f),-4);
                Glow(p+P(0,1.8f),2,prize?Gold:tint,-5);
                Paint(bar,p+P(0,1.8f),.53f,.53f,prize?Gold:Mint,1,45+time*35);
            }
        }
        foreach(var w in g.map.patrol)
        {
            if(w.life<=0 || Mathf.Abs(w.x-cx)>extent+3) continue;
            Vector2 p=P(w.x,w.elevation);
            if(w.timer<.68f)
            {
                Paint(bar,P(w.mark,.95f),3.6f,1.9f,A(Rose,.24f),4);
                Stroke(p,P(w.mark,.15f),.052f,Rose,5);
                Circle(p,.72f+w.timer*1.9f,Rose,7);
            }
            Glow(p,1.45f,A(Rose,.54f),2);
            Paint(orb,p,1.14f,1.14f,Ink,5);
            Circle(p,.59f,w.flash>0?Color.white:Gold,6);
            for(int i=0;i<6;i++)
            {
                float a=i*Mathf.PI/3+time*1.8f;
                Paint(bar,p+P(Mathf.Cos(a),Mathf.Sin(a))*.76f,.48f,.13f,tint,6,a*Mathf.Rad2Deg+44);
            }
            Paint(orb,p,.25f,.63f,Rose,7);
        }
    }

    void Cast()
    {
        var room = g.room;
        bool story = g.mode == HourMode.Story;
        bool boss = room == HourRoom.Crown || room == HourRoom.Midnight;
        g.glass.enabled = room == HourRoom.Atrium || room == HourRoom.Archive;
        g.glass.transform.position = P(0,2+.13f*Mathf.Sin(time));
        g.glass.transform.localScale = Vector3.one*.64f;
        g.glass.color = g.bell && g.mirror ? Gold : tint;
        Vector2 enemyPos = g.Fighting ? g.fight.pos : P(4,1.8f);
        if (boss) Glow(enemyPos,3.4f,A(tint,.47f),1);
        if (g.Fighting && !boss)
        {
            Glow(enemyPos,3,tint,2);
            Paint(orb,enemyPos,2.8f,2.8f,Ink,3);
            bool keeper = room == HourRoom.Crypt;
            var mask = keeper ? g.glass.sprite : g.dial.sprite;
            Paint(mask,enemyPos,2.7f,2.7f,g.fight.flash>0?Rose:tint,4,keeper ? -time*26 : time*45);
            for (int i=0;i<4;i++)
            {
                float a = time*2+i*Mathf.PI/2;
                Paint(bar,enemyPos+P(Mathf.Cos(a),Mathf.Sin(a))*1.56f,.33f,.33f,Gold,6,45);
            }
            Paint(orb,enemyPos,.7f,.7f,Ink,6);
            Paint(orb,enemyPos,.23f,.5f,Rose,7);
        }
        if (story || g.Fighting || boss) return;
        if (room!=HourRoom.Bell) Beacon(1-g.map.edge,tint);
        if (room!=HourRoom.Crypt && room!=HourRoom.Mirror) Beacon(g.map.edge-1,tint);
        if (room==HourRoom.Foundry)
        {
            Beacon(-4,Gold);
            if(g.pulse>0) Circle(g.hero.pos+Vector2.up,1+g.pulse*2,Rose,27);
        }
        if (room==HourRoom.Archive) Beacon(6,Gold);
        if (room==HourRoom.Mirror)
            for(int i=-1;i<=1;i+=2)
            {
                Vector2 pad=P(i*6,.12f);
                Paint(bar,pad,2.6f,.22f,g.mirror?Gold:Mint,2);
                Glow(pad,2+g.seal,Mint,1);
                Circle(pad+Vector2.up*2,1.2f,A(tint,.6f),2);
            }
    }

    void Telegraph()
    {
        if(g.fight.echoTime>0)
        {
            Color LilacMark=new Color(.81f,.55f,1);
            Vector2 mark=g.fight.echo;
            Circle(mark,2.3f,LilacMark,14);
            // Gold means the same as on a direct strike: a parry pressed now lands.
            Circle(mark,2.3f*g.fight.echoTime/1.05f,g.fight.echoTime<=.22f?Gold:LilacMark,13);
            Paint(orb,mark,4.6f,4.6f,A(LilacMark,.22f),10);
        }
        CorenState c = g.fight.cue;
        float t = c.Progress;
        Color red = A(Rose,.2f+.36f*t);
        Vector2 center = P(c.x,c.y);
        switch(c.move)
        {
            case HourMove.Low:
            case HourMove.High:
                float y = c.move==HourMove.Low ? .55f : 3.1f;
                Paint(bar,P(0,y),29,1.1f,red,12);
                Paint(bar,P(0,y),29*t,.11f,Gold,13);
                break;
            case HourMove.Storm:
            case HourMove.Dive:
            case HourMove.Cut:
                int n = c.move==HourMove.Storm ? 4 : 0;
                float h = c.move==HourMove.Cut ? 2.1f : 9;
                for(int i=-n;i<=n;i++)
                {
                    float x = c.x+i*6;
                    if (Mathf.Abs(x)>15) continue;
                    Paint(bar,P(x,h/2),c.radius*2,h,red,11);
                    Paint(bar,P(x,.16f),c.radius*2*t,.23f,Gold,13);
                }
                break;
            case HourMove.Return:
            case HourMove.Pulse:
                Paint(orb,center,c.radius*2,c.radius*2,red,11);
                Circle(center,c.radius,Rose,12);
                Circle(center,c.radius*t,Gold,13);
                break;
            case HourMove.Needles:
                Stroke(g.fight.pos,g.hero.pos+Vector2.up,.075f,Rose,13);
                break;
        }
        if(c.move!=HourMove.Rest)
            Circle(g.fight.pos,1.35f+(1-t)*1.6f,t>.78f?Gold:Rose,14);
        foreach(var b in g.fight.bolts)
        {
            Color color=b.reflected ? Mint : Rose;
            Glow(b.position,.97f,color,25);
            Paint(bar,b.position,.4f,.4f,color,26,45);
        }
    }

    public void Render(float dt)
    {
        used=0;
        time+=dt;
        age+=dt;
        var hero=g.hero;
        bool story=g.mode==HourMode.Story;
        float aspect=Mathf.Max(.1f,cam.aspect);
        float desired=Mathf.Max(7.25f,15.2f/aspect);
        float pan=hero.pos.x*.055f;
        bool roam = g.map.Wide || g.room==HourRoom.Mirror;
        float track=0, height=3.7f;
        if(roam)
        {
            desired=Mathf.Max(6.8f,9/aspect);
            float limit=Mathf.Max(0,g.map.edge-desired*aspect+3.6f);
            track=Mathf.Clamp(hero.pos.x+hero.Speed*.092f,-limit,limit);
            height=3.25f+Mathf.Max(0,hero.pos.y-1.2f);
        }
        if(story)
        {
            bool duel = g.room==HourRoom.Crown || g.room==HourRoom.Midnight;
            float other=duel ? 5 : g.room==HourRoom.Foundry || g.room==HourRoom.Bell ? 3 : -5;
            bool replying = g.lines[g.line].StartsWith("ATREUS");
            float push = Mathf.SmoothStep(0,.45f,Mathf.Min(1,g.lineTime*.62f));
            desired=Mathf.Max(4.65f-push,(Mathf.Abs(hero.pos.x-other)*.5f+3.6f)/aspect);
            pan=(hero.pos.x+other)*.5f + Mathf.Sign(other-hero.pos.x)*(replying ? -push : push);
        }
        float follow = lens == 0 || Mathf.Abs(cameraX-track)>9 && !story || Mathf.Abs(cameraY-height)>7 && !story ? 1 : 1 - Mathf.Exp(-(story?5:10)*dt);
        lens = Mathf.Lerp(lens,desired,follow);
        cameraX = Mathf.Lerp(cameraX,story ? pan : track,follow);
        cameraY = Mathf.Lerp(cameraY,story ? 1.55f : height,follow);
        float cx = cameraX, cy = cameraY;
        desired = cam.orthographicSize = lens;
        cam.transform.position=new Vector3(cx+g.shake*Mathf.Sin(time*135),cy+g.shake*Mathf.Cos(time*156),-10);
        float width=Mathf.Max(36,desired*aspect*2+4);
        Fit(g.sky,width,Mathf.Max(21,desired*2+3),P(cx*.99f,cy));
        g.sky.color=Color.Lerp(Ink,tint,.46f);
        Fit(g.floor,width,3,P(cx,-1.5f));
        g.floor.color=Color.Lerp(Color.white,tint,.38f);
        Paint(bar,P(cx,-3-desired),width,desired*2+.02f,Ink,-12);
        Architecture(pan);
        if(!story) District(cx,cy,lens*aspect);
        Details();
        Cast();
        players.Draw(g,time);
        if(g.Fighting) Telegraph();
        Vector2 p=hero.pos+Vector2.up*1.2f;
        Paint(orb,P(hero.pos.x,.04f),2.3f,.22f,A(Ink,.65f),-2);
        if(!story && hero.guard>0) Circle(p,1.5f,Mint,27);
        if(!story && hero.anchorLife>0)
        {
            Circle(hero.anchor+Vector2.up*1.3f,1.65f,Mint,9);
            Glow(hero.anchor,1.8f,Mint,8);
        }
        if(!story && age<.4f)
        {
            float u=age/.4f;
            Circle(burst,2*u,A(spark,1-u),28);
            if(g.auraFrames!=null && g.auraFrames.Length>0)
                Paint(g.auraFrames[Mathf.Min((int)(u*g.auraFrames.Length),g.auraFrames.Length-1)],
                    burst,3.4f,3.4f,A(spark,1-u),27);
            for(int i=0;i<14;i++)
            {
                Vector2 d=P(Mathf.Cos(i*2.4f),Mathf.Sin(i*2.4f));
                Stroke(burst+d*u*2,burst+d*u*(2.4f+i%4*.3f),.065f,A(spark,1-u),29);
            }
        }
        for(int i=used;i<pool.Count;i++) pool[i].enabled=false;
    }
}
