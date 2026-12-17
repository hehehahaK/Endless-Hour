using UnityEngine;
using System.Collections.Generic;

public sealed class HourDistrict
{
    public struct Shelf
    {
        public float x, y, width;
        public Shelf(float center,float top,float span) { x=center; y=top; width=span; }
    }
    public sealed class Watcher
    {
        public float home, elevation, x, timer, mark, flash;
        public int life=36;
    }
    public readonly List<Shelf> shelves = new List<Shelf>();
    public readonly List<Watcher> patrol = new List<Watcher>();
    public int relics;
    public float edge, clock;
    public bool Wide => edge > 30;
    public int bit;
    public float relicX;
    public bool Collected => (relics & bit)!=0;
    public int Bonus => ((relics & 1)+((relics>>1)&1)+((relics>>2)&1))*8;

    public void Build(HourRoom room)
    {
        shelves.Clear();
        patrol.Clear();
        clock=0;
        edge=room==HourRoom.Atrium ? 55 : room==HourRoom.Archive ? 73 :
            room==HourRoom.Foundry ? 67 : room==HourRoom.Mirror ? 25 : 13;
        if(!Wide) return;
        bit=room==HourRoom.Atrium ? 1 : room==HourRoom.Foundry ? 2 : 4;
        relicX=room==HourRoom.Foundry ? -32 : 32;
        for(int side=-1;side<=1;side+=2)
        {
            float step=room==HourRoom.Archive ? 5.7f : room==HourRoom.Foundry ? 5 : 5.4f;
            for(int i=0;i<5;i++)
                shelves.Add(new Shelf(side*(32-(5-i)*step),2.32f*(i+1),4.5f));
            shelves.Add(new Shelf(side*32,13.92f,6));
            for(int i=1;i<=4;i++)
                shelves.Add(new Shelf(side*(32+i*5),13.92f-i*2.32f,4.3f));
            patrol.Add(new Watcher{home=side*24,x=side*24,timer=1.6f});
            patrol.Add(new Watcher{home=side*44,x=side*44,timer=1.1f});
            if(room!=HourRoom.Atrium)
                patrol.Add(new Watcher{home=side*59,x=side*59,timer=1.8f});
        }
        // High galleries connect the two climbs over the central district.
        for(int i=-3;i<=3;i++)
            shelves.Add(new Shelf(i*7.25f,11.6f-Mathf.Abs(i)*.25f,4.8f));
    }

    public float Land(Vector2 from,Vector2 to,bool drop)
    {
        float y=0;
        if(!drop && to.y<=from.y)
            foreach(var s in shelves)
                if(from.y>=s.y-.001f && to.y<=s.y && Mathf.Abs(to.x-s.x)<=s.width*.5f+.12f)
                    y=Mathf.Max(y,s.y);
        return y;
    }

    public void Tick(CorenBoss g,float dt,int power)
    {
        if(!Wide) return;
        clock+=dt;
        var p=g.hero;
        foreach(var w in patrol)
        {
            if(w.life<=0) continue;
            w.flash-=dt;
            w.elevation=1.45f+.38f*Mathf.Sin(clock*2+w.home);
            float dx=p.pos.x-w.x;
            if(Mathf.Abs(dx)<9 && p.pos.y<4)
            {
                w.timer-=dt;
                if(w.timer>.68f)
                {
                    w.x=Mathf.MoveTowards(w.x,p.pos.x,dt*2.75f);
                    w.mark=p.pos.x;
                }
                if(w.timer<=0)
                {
                    if(Mathf.Abs(p.pos.x-w.mark)<1.8f && p.pos.y<1.9f && g.Incoming(14,true))
                        w.life=0;
                    g.Burst(new Vector2(w.mark,1),HourArt.Rose);
                    w.timer=2.1f;
                }
            }
            else
            {
                w.timer=1.46f;
                w.x=Mathf.MoveTowards(w.x,w.home+Mathf.Sin(clock+w.home)*3,dt*2);
            }
            if(power>0 && Mathf.Abs(dx)<3.5f && dx*p.facing<.85f && p.pos.y<2.4f)
            {
                w.life-=power;
                w.flash=.15f;
                g.Impact(.035f);
                g.Burst(new Vector2(w.x,w.elevation),HourArt.Gold);
                p.aura=Mathf.Min(100,p.aura+10);
            }
        }
    }
}
