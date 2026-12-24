using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Numerics;
using static System.MathF;

public class HourKnightBake
{
    static Color Hex(int rgb) => Color.FromArgb(255,Color.FromArgb(rgb));
    static Vector2 V(float x, float y) => new Vector2(x,y);
    static Vector2 Dir(float a) => V(Cos(a),Sin(a));
    Graphics g;
    float unit, cx, floor;
    PointF P(Vector2 p) => new PointF(cx+p.X*unit,floor-p.Y*unit);
    void Poly(Color color, params PointF[] points)
    {
        using var b = new SolidBrush(color);
        g.FillPolygon(b,points);
    }
    void Tip(Vector2 a, Vector2 b, Vector2 c, Color color) => Poly(color,P(a),P(b),P(c));
    void Link(Vector2 a, Vector2 b, float w, float end, Color color)
    {
        var d = Vector2.Normalize(b-a);
        var n = V(-d.Y,d.X)*.5f;
        Poly(color,P(a+n*w),P(a-n*w),P(b-n*end),P(b+n*end));
    }
    void Oval(Vector2 p, float w, float h, Color color)
    {
        var points = new PointF[16];
        for(int i=0;i<16;i++) points[i]=P(p+Dir(PI*i/8)*V(w,h));
        Poly(color,points);
    }
    static readonly Color Ink=Hex(0x0c0b1a), Night=Hex(0x201e39), Fold=Hex(0x403959),
        Jade=Hex(0x16868a), Teal=Hex(0x76fbee), Gold=Hex(0xffcf78), Bone=Hex(0xfff8df);
    // Local ink paths use 72 units per world unit, positive Y down.
    void Shape(Vector2 origin,Color fill,float border,params float[] points)
    {
        PointF At(int i)=>P(origin+V(points[i],-points[i+1])/72);
        using var path=new GraphicsPath();
        var a=At(0);
        for(int i=2;i<points.Length;i+=6)
        {
            path.AddBezier(a,At(i),At(i+2),At(i+4));
            a=At(i+4);
        }
        path.CloseFigure();
        using var brush=new SolidBrush(fill);
        g.FillPath(brush,path);
        if(border<=0)return;
        using var pen=new Pen(Ink,border*unit/72){LineJoin=LineJoin.Round};
        g.DrawPath(pen,path);
    }
    void Mask(Vector2 p)
    {
        var shade=Hex(0x9cb6cc);
        Shape(p,shade,4, -35,11, -44,-7,-41,-23,-65,-48, -48,-48,-34,-40,-22,-34,
            -35,-48,-33,-56,-39,-62, -18,-58,-9,-48,0,-40, 19,-42,30,-30,36,-18,
            43,-3,35,13,29,22, 24,30,22,34,18,40, -8,37,-29,28,-35,11);
        Shape(p,Bone,0, -31,9, -36,-18,-28,-21,-58,-45, -40,-42,-29,-32,-16,-31,
            -25,-39,-30,-49,-34,-58, -17,-52,-13,-47,0,-37, 35,-40,48,-5,27,21,
            23,27,20,32,18,37, 2,19,-21,31,-31,9);
        Shape(p,shade,0, -32,-12, -27,10,-21,11,-8,19, -18,16,-28,15,-32,-12);
        Shape(p,Ink,0, -17,-6, -12,-4,5,-5,9,4, 16,26,-13,21,-17,-6);
        Shape(p,Ink,0, 26,3, 28,-1,33,-4,36,-8, 36,10,25,21,26,13, 25,10,25,7,26,3);
        Oval(p+V(.044f,-.11f),.032f,.068f,Teal);
        Oval(p+V(.417f,-.091f),.018f,.052f,Teal);
        Shape(p,Hex(0xcb8946),0, 13,-30, 14,-25,17,-21,21,-19, 19,-16,17,-11,17,-7,
            15,-13,12,-16,8,-18, 12,-21,13,-26,13,-30);
        Oval(p+V(.206f,.26f),.022f,.044f,Gold);
    }
    void Cloak(Vector2 p,float wind,float wave)
    {
        float x=-67-53*wind,y=62-72*wind+wave*8;
        Shape(p,Night,4, 8,-7, -37,-10,x+37,y-6,x,y, x+11,y+5,x+15,y+6,x+26,y+5,
            x+22,y+15,x+9,y+19,x+5,y+20, x+45,y+28,-30,68,-9,69,
            4,68,23,62,31,57, 14,36,29,14,8,-7);
        Shape(p,Fold,0, -10,1, -34,4,x+31,y-1,x+8,y, x+40,y+12,-39,40,-10,1);
        Shape(p,Ink,0, 6,6, -24,32,-27,59,x+18,y+19, -27,75,14,67,28,57,
            13,35,19,22,6,6);
        Shape(p,Hex(0x645376),0, -15,8, -25,21,-40,37,-52,42, -31,31,-22,19,-15,8);
        Shape(p,Jade,3, -4,-4, -36,-4,-54,19-wave*8,x-5,y-17,
            x+23,y-8,-45,17,-12,11, -9,9,-4,0,-4,-4);
        Shape(p,Jade,3, -28,-9, -17,-16,13,-6,32,-10, 30,4,20,13,9,15,
            -7,13,-26,6,-28,-9);
        Shape(p,Teal,0, -24,-6, -14,1,12,4,27,-5, 19,6,-13,9,-24,-6);
        Oval(p+V(.2f,-.119f),.088f,.088f,Ink);
        Oval(p+V(.2f,-.119f),.059f,.059f,Gold);
    }
    void Leg(Vector2 hip,Vector2 foot,bool front)
    {
        var knee=(hip+foot)*.5f+V(.106f,0);
        Link(hip,knee,.36f,.215f,Ink);
        Oval(knee,.11f,.12f,Ink);
        Link(knee,foot,.21f,.148f,Ink);
        Shape(foot,Ink,0,-6,-6,-1,-14,6,-11,7,-3,10,1,16,3,15,9,8,12,-3,11,-6,10,-7,6,-8,0,-6,-6);
        if(front) Link(knee,foot,.085f,.043f,Fold);
    }
    static float Ease(float t) { t=Math.Clamp(t,0,1); return t*t*(3-2*t); }
    void Draw(string state,int frame,int count)
    {
        bool air = state == "Air";
        bool hit = state == "Attack" || air;
        bool dash = state == "Dodge";
        bool jump = state == "Jump";
        bool fall = state == "Fall";
        float run = state switch { "Run" => 1f, "Walk" => .55f, _ => 0f };
        float t = (float)frame / Math.Max(1, count - 1);
        float phase = 2 * PI * frame / count;
        float stride = Cos(phase);
        float thrust = hit ? Ease((frame-4)/5f) * (1-Ease((frame-14)/6f)) : 0;
        float rush = dash ? .58f + .42f * Sin(PI*t) : 0;
        float lean = .51f*rush + run*.19f + thrust*.115f;
        if (jump) lean += .09f * (1-t);
        if (fall) lean -= .06f * t;
        Vector2 hip = V(0, 1.025f - .31f*rush - run*.075f*stride*stride - .075f*thrust);
        Vector2 chest = hip + V(lean, .69f - lean*.43f + .018f*Sin(phase));

        for(int j=-1;j<=1;j+=2)
        {
            Vector2 foot=V(j*(.24f+.12f*thrust),.153f);
            if(run>0)
            {
                // Half a cycle in stance, covering half of the 64/96 legacy pixel stride.
                float u=((frame+(j<0?8:0))%16)/8f;
                float reach=(run==1?96:64)/144f;
                foot=V(reach*(u<=1?1-2*u:2*Ease(u-1)-1),
                    .153f+(u>1?Sin(PI*(u-1))*.38f*run:0));
            }
            if(jump || fall || air)
            {
                float tuck=jump?Ease(t):fall?1-Ease(t):1;
                foot=j>0?V(.25f+.09f*tuck,.18f+.41f*tuck):V(-.45f,.21f+.15f*(1-tuck));
            }
            if(dash) foot=j>0?V(.45f+.19f*rush,.15f):V(-.45f-.30f*rush,.17f);
            Leg(hip,foot,j>0);
        }
        var collar=chest+V(0,-.22f);
        float wind = air || jump || fall ? .68f : Math.Max(.08f, Math.Max(run, rush));
        Cloak(collar, wind, Sin(phase));
        Mask(collar+V(.08f+lean*.26f,.487f-.11f*rush));
        float angle=dash?3.49f+.1f*Cos(phase):-.56f+.055f*Sin(phase);
        if(hit)
        {
            float contact=air?-.36f:0;
            angle=-.56f+2.48f*Ease(frame/5f)+(contact-1.92f)*Ease((frame-5)/5f)
                +(-1.26f-contact)*Ease((frame-10)/5f)+.7f*Ease((frame-15)/6f);
        }
        Vector2 blade=Dir(angle);
        Vector2 hand=chest+V(.32f-.19f*run*stride,-.62f);
        float length=1.34f;
        if(hit)
        {
            // Keep the tip inside LV5's existing local reach at full extension.
            float extent=air?1.737f:2.046f;
            Vector2 grip=chest+V(.35f,-.17f)+blade*.19f;
            hand=Vector2.Lerp(hand,grip,Ease(frame/4f)*(1-Ease((frame-16)/5f)));
            length=extent-.115f-.35f-.19f-.22f;
            if(air) length=(extent-.115f-.35f)/Cos(.36f)-.41f;
            if (frame >= 7 && frame <= 15)
                Slash(hand, angle, length, frame);
        }
        DrawSword(chest, hand, blade, length);
    }

    void Slash(Vector2 hand, float angle, float length, int frame)
    {
        // A tapered crescent keeps the blade and the target visible.
        const int segments = 20;
        float opacity = Sin((frame - 6) * PI / 10);
        var points = new PointF[2 * segments + 2];
        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            var ray = Dir(angle + t * 1.18f);
            float radius = length + .17f - .22f * t;
            points[i] = P(hand + ray * radius);
            points[points.Length - 1 - i] = P(hand + ray * (radius - .26f * (1-t)));
        }
        Poly(Color.FromArgb((int)(175 * opacity), Teal), points);
    }

    void DrawSword(Vector2 chest, Vector2 hand, Vector2 blade, float length)
    {
        var n = V(-blade.Y, blade.X);
        Vector2 elbow=(chest+hand)*.5f+V(-.17f,-.135f);
        Vector2 start=hand+blade*.22f,end=start+blade*length;
        Link(chest-V(.09f,.48f),elbow,.27f,.21f,Ink);
        Link(elbow,hand,.23f,.16f,Ink);
        Oval(elbow,.124f,.12f,Ink);
        Link(elbow,hand,.13f,.105f,Fold);
        // Both edges taper into the same point along the curved blade.
        Vector2 mid = (start + end) / 2;
        using var sword = new GraphicsPath();
        sword.AddBezier(P(start+n*.092f), P(mid-n*.03f), P(mid-n*.03f), P(end));
        sword.AddBezier(P(end), P(mid-n*.19f), P(mid-n*.19f), P(start-n*.092f));
        sword.CloseFigure();
        using var steel = new SolidBrush(Bone);
        using var outline = new Pen(Ink,unit*.028f);
        g.FillPath(steel,sword);
        g.DrawPath(outline,sword);
        Tip(start,mid-n*.108f,end,Teal);
        Link(hand-blade*.23f,start,.094f,.094f,Ink);
        Link(start-n*.2f,start+n*.2f,.05f,.065f,Gold);
        Oval(start,.078f,.078f,Gold);
        Oval(start,.044f,.044f,Jade);
        Oval(hand,.121f,.121f,Ink);
        Oval(hand+n*.027f,.08f,.067f,Fold);
    }
    public void Render(string folder,string state,int count)
    {
        bool portrait=state=="Hero";
        int width=portrait?768:320;
        unit=portrait?224:72; cx=portrait?335:width*.5f; floor=portrait?width*.88f:256;
        for(int i=0;i<count;i++)
        {
            using var bmp=new Bitmap(width,width,PixelFormat.Format32bppArgb);
            using var graphics=Graphics.FromImage(bmp);
            g=graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Draw(state,i,count);
            for(int q=0;q<width;q++)
                if(bmp.GetPixel(0,q).A+ bmp.GetPixel(width-1,q).A + bmp.GetPixel(q,0).A + bmp.GetPixel(q,width-1).A>0)
                    throw new Exception("Clipped "+state+" "+i);
            bmp.Save(Path.Combine(folder,state+(i+1).ToString("D2")+".png"),ImageFormat.Png);
        }
    }
}
