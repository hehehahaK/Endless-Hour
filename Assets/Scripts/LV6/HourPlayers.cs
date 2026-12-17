using System.Collections.Generic;
using UnityEngine;

// A single batched silhouette mesh. All joints are expressed in the same world units.
public sealed class HourPlayers
{
    readonly Mesh mesh = new Mesh { name = "Actors" };
    readonly List<Vector3> vertices = new List<Vector3>(4096);
    readonly List<Color32> colors = new List<Color32>(4096);
    readonly List<int> indices = new List<int>(8192);
    readonly Material ink;
    readonly GameObject root;
    Vector2 origin;
    float facing, scale, opacity, light;
    static readonly Color Black = Hex(0x0b0c1a), Shadow = Hex(0x181831), Steel = Hex(0x424661),
        Edge = Hex(0x9196b7), Ice = Hex(0xe6fbff), Skin = Hex(0xf4c3a7), Brass = Hex(0xd0985f),
        Purple = Hex(0x714779), Lilac = Hex(0xd1b1ff), Ocean = Hex(0x154c61),
        Teal = HourArt.Mint, Gold = HourArt.Gold;
    static Color Hex(int n) => new Color32((byte)(n>>16),(byte)(n>>8),(byte)n,255);
    static Vector2 V(float x,float y) => new Vector2(x,y);
    static Vector2 Dir(float angle) => V(Mathf.Cos(angle),Mathf.Sin(angle));

    public HourPlayers()
    {
        root = new GameObject("The four travellers");
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = root.AddComponent<MeshRenderer>();
        ink = new Material(Shader.Find("Sprites/Default"));
        ink.mainTexture = Texture2D.whiteTexture;
        renderer.sharedMaterial = ink;
        renderer.sortingOrder = 21;
        mesh.MarkDynamic();
    }

    public void Dispose()
    {
        Object.Destroy(root);
        Object.Destroy(ink);
        Object.Destroy(mesh);
    }

    void Begin(Vector2 feet,float sign,float size,float alpha=1,float flash=0)
    {
        origin=feet; facing=sign; scale=size; opacity=alpha; light=flash;
    }

    void Point(Vector2 p,Color c)
    {
        vertices.Add(origin+V(p.x*facing,p.y)*scale);
        Color color=Color.Lerp(c,Ice,light);
        color.a=c.a*opacity;
        colors.Add(color);
    }
    void Tri(int a,int b,int c) { indices.Add(a);indices.Add(b);indices.Add(c); }
    void Tip(Vector2 a,Vector2 b,Vector2 c,Color col)
    {
        int k=vertices.Count;
        Point(a,col);Point(b,col);Point(c,col);
        Tri(k,k+1,k+2);
    }
    void Link(Vector2 a,Vector2 b,float width,float end,Color col)
    {
        Vector2 d=(b-a).normalized;
        Vector2 n=V(-d.y,d.x)*.5f;
        int k=vertices.Count;
        Point(a+n*width,col);Point(a-n*width,col);
        Point(b-n*end,col);Point(b+n*end,col);
        Tri(k,k+1,k+2);Tri(k,k+2,k+3);
    }
    void Oval(Vector2 p,float w,float h,Color c)
    {
        int k=vertices.Count;
        for(int j=0;j<16;j++)
        {
            Vector2 n=Dir(j*Mathf.PI/8);
            Point(p+V(n.x*w,n.y*h),c);
            if(j>=2) Tri(k,k+j-1,k+j);
        }
    }
    void Jewel(Vector2 p,float r,Color c)
    {
        Link(p+V(0,r),p,0,r,c);
        Link(p,p-V(0,r),r,0,c);
    }

    void Head(Vector2 p,Color hair,Color mid,bool mask,bool beard=false)
    {
        Oval(p,.324f,.36f,Black);
        Oval(p+V(.06f,-.018f),.245f,.29f,Skin);
        Tip(p+V(.23f,.01f),p+V(.34f,-.052f),p+V(.21f,-.1f),Skin);
        Oval(p+V(-.055f,.116f),.314f,.266f,mid);
        if(mask || beard)
        {
            Link(p+V(.02f,-.085f),p+V(.04f,-.32f),.57f,.35f,mask?Black:mid);
            for(int i=0;i<4;i++)
            {
                float x=-.14f+i*.106f;
                Link(p+V(x,-.12f),p+V(x+.045f,beard?-.47f:-.26f),.06f,.01f,mask?Steel:hair);
            }
        }
        for(int i=0;i<8;i++)
        {
            float a=.23f+i*.39f;
            Vector2 n=Dir(a), tangent=V(-n.y,n.x);
            Vector2 r=p+V(-.045f,.057f);
            Vector2 tip=r+n*(.37f+.065f*Mathf.Sin(i*4)) + V(-.082f,-.07f);
            Tip(r+n*.14f+tangent*.17f,r+n*.19f-tangent*.16f,tip,i<5?hair:mid);
        }
        Oval(p+V(-.024f,.165f),.27f,.18f,hair);
        Tip(p+V(-.24f,.2f),p+V(.18f,.25f),p+V(-.09f,-.155f),hair);
        Tip(p+V(.05f,.26f),p+V(.269f,.195f),p+V(.05f,-.035f),hair);
        Link(p+V(.092f,.024f),p+V(.256f,.007f),.046f,.022f,Black);
        Oval(p+V(.191f,-.018f),.034f,.037f,Black);
        Oval(p+V(.202f,-.012f),.017f,.022f,Teal);
    }

    void Leg(Vector2 hip, Vector2 ankle,bool near)
    {
        // Two equal bones, with the knee always bending toward the facing direction.
        Vector2 d=ankle-hip;
        Vector2 knee=(hip+ankle)*.5f+V(-d.y,d.x).normalized*Mathf.Sqrt(Mathf.Max(0,.245f-d.sqrMagnitude*.25f));
        Link(hip,knee,.29f,.205f,Black);
        Link(knee,ankle,.22f,.147f,Black);
        Link(ankle-V(.085f,.06f),ankle+V(.245f,-.088f),.18f,.102f,Black);
        Link(knee,ankle,.167f,.105f,near?Steel:Shadow);
        Oval(knee,.124f,.128f,near?Steel:Shadow);
        if(near)
        {
            Link(knee+V(.1f,.04f),ankle+V(.066f,.02f),.032f,.009f,Edge);
            Link(ankle+V(-.071f,.08f),ankle+V(.07f,.11f),.037f,.03f,Brass);
        }
    }

    void Knight(Atreus6PlayerSuperclassa h,Vector2 feet,float time,bool still,float alpha)
    {
        bool dash=!still&&h.Dashing;
        bool air=!still&&h.Air;
        bool hit=!still&&h.swing>0;
        bool block=!still&&h.guard>0;
        float run=still?0:Mathf.Clamp01(Mathf.Abs(h.Speed)/8.5f);
        Begin(feet,h.facing,1,alpha,!still&&h.grace>0? .24f*(1+Mathf.Sin(37*time)):0);
        float s=Mathf.Sin(h.Stride);
        float lean=dash? .51f:run*.19f;
        Vector2 hip=V(0,1.025f-(dash? .31f:run*.075f*s*s));
        Vector2 chest=hip+V(lean,.69f-lean*.43f+.018f*Mathf.Sin(time*3));
        for(int i=0;i<6;i++)
        {
            float f=i/5f;
            Vector2 rootPos=chest+V(-.16f,.17f-.35f*f);
            Vector2 tip=rootPos+V(-.52f-.7f*f-run*.87f,-1.17f+.81f*f+run*.43f+.13f*Mathf.Sin(time*5+i));
            Vector2 fold=Vector2.Lerp(rootPos,tip,.48f)+V(-.08f,.14f*Mathf.Cos(time*4+i*.5f));
            Link(rootPos,fold,.39f,.45f,i%2==0?Black:Shadow);
            Link(fold,tip,.46f,0,i%2==0?Black:Shadow);
        }
        for(int j=-1;j<=1;j+=2)
        {
            float reach=run*s*j;
            Vector2 foot=V(j*.24f*(1-run)+reach*.64f,.145f+Mathf.Max(0,j*Mathf.Cos(h.Stride))*.38f*run);
            if(air) foot=j>0?V(.34f,.59f):V(-.45f,.21f);
            if(dash) foot=j>0?V(.64f,.15f):V(-.75f,.17f);
            Leg(hip,foot,j>0);
        }
        Link(hip-V(0,.04f),chest,.44f,.64f,Black);
        Link(hip+V(.014f,.13f),chest+V(.05f,.016f),.32f,.49f,Steel);
        Tip(chest+V(.24f,.055f),chest-V(.16f,.02f),hip+V(.115f,.17f),Shadow);
        Link(hip-V(.25f,0),hip+V(.26f,.083f),.125f,.112f,Brass);
        Jewel(hip+V(.11f,.06f),.082f,Gold);
        Head(chest+V(.05f,.448f),Ice,Edge,true);
        Link(chest+V(-.28f,.166f),chest+V(.265f,.135f),.20f,.128f,Black);
        Link(chest+V(-.2f,.104f),chest+V(.22f,.08f),.035f,.018f,Teal);
        float u=hit?h.SwingProgress:0;
        float angle=hit?Mathf.Lerp(1.92f,-1.26f,Mathf.SmoothStep(0,1,Mathf.Min(1,u*1.5f))):block?1.29f:dash?3.6f:-.56f;
        if(hit&&h.chain==2) angle=.45f-angle;
        Vector2 hand=chest+(hit?V(.47f,-.17f)+Dir(angle)*.36f:block?V(.51f,-.32f):V(.32f-.31f*run*s,-.62f));
        Vector2 elbow=(chest+hand)*.5f+V(-.17f,-.135f);
        Vector2 blade=Dir(angle), n=V(-blade.y,blade.x);
        float length=hit&&h.chain==3?2.78f:hit?2.34f:1.48f;
        Vector2 start=hand+blade*.22f, end=start+blade*length;
        if(hit)
        {
            for(int i=0;i<9;i++)
            {
                float trail=(h.chain==2?-1:1)*i*.118f;
                Color c=h.chain==3?Gold:Teal; c.a=(9-i)*.072f;
                Link(hand+Dir(angle+trail)*.75f,hand+Dir(angle+trail)*length,.028f,.29f,c);
            }
        }
        Tip(start+n*.096f,start-n*.096f,end,Edge);
        Tip(start,start+n*.096f,end,Ice);
        Link(start-n*.245f,start+n*.245f,.076f,.056f,Gold);
        Link(start,hand-blade*.19f,.09f,.065f,Brass);
        Link(chest,elbow,.22f,.184f,Shadow);
        Link(elbow,hand,.213f,.135f,Steel);
        Oval(chest,.254f,.182f,Black);
        Oval(chest+V(0,.04f),.239f,.149f,Steel);
        Link(chest-V(.19f,.016f),chest+V(.205f,-.026f),.032f,.027f,Edge);
        Oval(hand,.111f,.104f,Black);
    }
    void Angel(Vector2 feet,float t,float side,float cast,bool final)
    {
        Begin(feet,side,1);
        Vector2 p=V(0,2.06f);
        for(int i=-1;i<=1;i+=2)
        {
            Vector2 rootPos=p+V(i*.15f,-.19f);
            float flap=.22f*Mathf.Sin(t*3.2f)+cast*.61f;
            for(int j=0;j<13;j++)
            {
                float f=j/12f, angle=1.02f-1.64f*f+flap;
                Vector2 d=V(i*Mathf.Cos(angle),Mathf.Sin(angle));
                Vector2 quill=rootPos+V(i*(.22f+.62f*(1-f)),.68f-f*.75f);
                Vector2 tip=quill+d*(1.55f-f*.64f);
                Link(rootPos,quill,.33f,.46f,Edge);
                Link(quill,tip,.4f,0,Color.Lerp(Ice,final?Lilac:Edge,f));
                Link(quill,tip,.13f,0,Ice);
                Link(rootPos,quill+d*.59f,.255f,0,Ice);
            }
            Link(p+V(i*.12f,-.72f),V(i*.21f,.16f),.18f,.097f,Lilac);
            Link(V(i*.21f,.16f),V(i*.21f+.14f,.046f),.147f,.04f,Shadow);
        }
        for(int j=0;j<9;j++)
        {
            float x=(j-4)*.244f;
            Link(p-V(0,.48f),V(x,.59f+.24f*x*x+.096f*Mathf.Sin(t*3+j)),.27f,.32f,j%2==0?Shadow:Purple);
        }
        Link(p,p-V(0,.59f),.55f,.37f,Black);
        Link(p+V(-.19f,-.44f),p+V(.19f,-.44f),.052f,.052f,Gold);
        Jewel(p-V(0,.25f),.139f,final?HourArt.Rose:Lilac);
        for(int i=-1;i<=1;i+=2)
        {
            Vector2 hand=p+V(i*(.78f+cast*.27f),-.33f+.84f*cast);
            Link(p+V(i*.19f,0),hand,.19f,.093f,Purple);
            Oval(hand,.074f,.093f,Skin);
            if(cast>.1f) Jewel(hand+V(0,.19f),cast*.22f,Gold);
        }
        Head(p+V(0,.408f),Lilac,Purple,false);
        for(int i=-1;i<=1;i+=2)
            Link(p+V(.19f*i,.59f),p+V(.35f*i,-.31f),.183f,0,Lilac);
        Jewel(p+V(0,.97f),.15f,Gold);
    }

    void Guide(Vector2 feet,float side,bool smith,float time)
    {
        Begin(feet,side,smith?1.18f:1.04f);
        Vector2 p=V(0,1.76f+.027f*Mathf.Sin(time*2));
        Color cloth=smith?Hex(0x803f30):Ocean;
        float w=smith? .82f:.51f;
        Link(p,V(0,.06f),w,1.28f,Black);
        Link(p,V(0,.13f),w*.92f,1.11f,cloth);
        Tip(p,V(-.35f,.18f),V(.14f,.1f),Shadow);
        Link(p,V(.31f,.2f),.051f,.024f,Brass);
        if(!smith)
        {
            Link(p+V(-.1f,.63f),p+V(-.76f,-1.25f),.48f,.25f,Ocean);
            Link(p+V(-.16f,.59f),p+V(-.84f,-1.44f),.13f,0,Teal);
        }
        Head(p+V(.04f,.42f),smith?Brass:Ice,smith?Hex(0x5a322b):Ocean,false,smith);
        Oval(p-V(.25f,.05f),.28f,.21f,smith?Steel:Ocean);
        Link(p+V(-.32f,-.02f),p+V(.19f,-.28f),.105f,.074f,Gold);
        Jewel(p+V(.19f,-.28f),.113f,Teal);
        Vector2 hand=p+V(.58f,-.59f);
        Link(p-V(.19f,.16f),hand,.285f,.136f,cloth);
        Link(V(.83f,.02f),hand+V(-.17f,.82f),.079f,.057f,Brass);
        Oval(hand,.11f,.11f,Skin);
        if(smith)
        {
            Link(hand+V(-.51f,.72f),hand+V(.16f,.85f),.378f,.31f,Steel);
            Link(hand+V(-.47f,.73f),hand+V(.12f,.85f),.095f,.076f,Gold);
        }
        else
        {
            Jewel(hand+V(-.17f,.98f),.36f,Gold);
            Jewel(hand+V(-.17f,.98f),.27f,Teal);
            Link(p+V(-.21f,.62f),p+V(.27f,.54f),.055f,.041f,Gold);
        }
    }

    public void Draw(CorenBoss g,float t)
    {
        vertices.Clear(); colors.Clear(); indices.Clear();
        bool talk=g.mode==HourMode.Story || g.mode==HourMode.Ending;
        var h=g.hero;
        float pose=talk?0:t;
        if(g.room==HourRoom.Atrium || talk&&g.room==HourRoom.Mirror)
            Guide(V(-5,0),h.pos.x<-5?-1:1,false,pose);
        if(g.room==HourRoom.Foundry || talk&&g.room==HourRoom.Bell)
            Guide(V(3,0),h.pos.x<3?-1:1,true,pose);
        if(g.room==HourRoom.Crown || g.room==HourRoom.Midnight)
        {
            Vector2 center=g.Fighting?g.fight.pos:V(4,1.8f);
            float cast=g.Fighting&&g.fight.cue.move!=HourMove.Rest?g.fight.cue.Progress:0;
            Angel(center-V(0,1.51f),pose,h.pos.x<center.x?-1:1,cast,g.midnight);
        }
        if(!talk && h.anchorLife>0) Knight(h,h.anchor,0,true,.28f);
        if(!talk && h.Dashing)
            for(int j=3;j>0;j--) Knight(h,h.pos-V(h.facing*j*.57f,0),pose,false,.08f*(4-j));
        Knight(h,h.pos,pose,talk,1);
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices,0,true);
    }
}
