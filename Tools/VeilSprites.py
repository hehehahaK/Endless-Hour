"""Generate the Level 5 Veil pixel animation set. No input images or external art."""
from math import sin,cos,pi,sqrt,radians
from pathlib import Path
from PIL import Image,ImageDraw
import sys
dest=Path(sys.argv[1])
dest.mkdir(parents=True,exist_ok=True)
palette="090c1d 14152b 20203d 323455 494f77 7889b3 b3d3ed e7f8ff 392548 995834 e4983d ffda70 fff4b9 073249 005a6a 008f99 08cfc6 69fff4 45324d 8a5060 e0936f fbc18c ffe4b4 655879 a399b4 e3daeb fffff5 373172 6654ad 5ee4ff".split()
C=['#'+v for v in palette]
V=complex
X=1+0j
Y=1j
def rot(deg):return V(cos(radians(deg)),sin(radians(deg)))
def unit(v):return v/max(.0001,abs(v))
def xy(p):return (round(p.real)+96,round(p.imag)+128)
def pg(n,*p):d.polygon([xy(v) for v in p],fill=C[n])
def ln(n,*p,w=1):d.line([xy(v) for v in p],fill=C[n],width=w)
def local(o,a=1):
 def shape(c,*pts):
  (ln if c<0 else pg)(abs(c),*[o+V(x,y)*a for x,y in zip(pts[::2],pts[1::2])])
 return shape
def dot(c,p,r):
 x,y=xy(p);d.ellipse((x-r,y-r,x+r,y+r),fill=C[c])
def ik(a,b,L,side):
 v=b-a
 return (a+b)/2+unit(v)*Y*side*sqrt(max(1,L*L-abs(v)**2*.25))
def limb(a,b,r,s,back=False,metal=False):
 v=unit(b-a);n=Y*v
 base,mid,light,shine=(1,2,3,4) if back else (2,3,4,5)
 if metal and not back:mid,light,shine=4,5,6
 dot(0,a,r);dot(0,b,s)
 pg(0,a-n*r,a+n*r,b+n*s,b-n*s)
 pg(base,a-n*(r-1),a+n*(r-1),b+n*(s-1),b-n*(s-1))
 pg(mid,a-n*(r-1),a+n*.5,b+n*(s*.25),b-n*(s-1))
 pg(light,a-n*(r-1),a-n*(r*.4),(a+b)/2-n*.4,b-n*(s-1))
 ln(shine,a-n*(r-1),a*.4+b*.6-n*(s-1))
 if metal:
  pg(0,a-n*r-v*2,a+n*r-v*2,a+n*(r+1)+v*3,a+v*6,a-n*(r+1)+v*3)
  pg(mid,a-n*r-v,a+n*(r-1)-v,a+n*r+v*2,a+v*5,a-n*r+v*2)
  pg(shine,a-n*r,a-v,a+v*4)
  ln(9 if back else 11,a-n*r-v,a-v*2,a+n*(r-1)-v)
  ln(light,b-n*s-v*2,b+n*s-v*2)
def leg(h,ank,tilt,back):
 k=ik(h,ank,20,-1)
 limb(h,k,7,5,back)
 limb(k,ank,5,3,back,True)
 q=local(k,unit(ank-k)*-Y)
 q(0,-5,-3,1,-6,6,-3,5,2,0,6,-5,2)
 q(3 if back else 4,-4,-3,1,-5,5,-3,4,1,0,4,-4,1)
 q(4 if back else 6,1,-5,5,-3,0,2,-2,-2)
 q(-9 if back else -11,-4,-3,1,-5,5,-3)
 q=local(ank,rot(tilt))
 q(0,-4,-4,3,-4,5,0,11,2,11,5,-5,5)
 q(1,-3,-3,3,-3,5,1,10,3,10,4,-4,4)
 q(2 if back else 4,1,-1,4,0,9,2,3,3,-1,2)
 q(-3 if back else -5,4,1,8,2,9,2)
 q(-4 if back else -6,-3,-3,0,-2,3,-3)
 q(-3,-4,4,1,4,3,3,9,3)
def arm(s,h,back,bend):
 e=ik(s,h,14,bend)
 limb(s,e,5,4,back)
 limb(e,h,5,3,back,True)
 q=local(s,unit(e-s)*-Y)
 q(0,-8,4,-7,-4,-3,-7,3,-7,7,-3,8,4,3,4,0,7,-5,4)
 q(2 if back else 3,-7,3,-6,-3,-2,-6,3,-6,6,-3,7,3,3,3,0,5,-4,3)
 q(3 if back else 4,-6,2,-5,-3,-2,-6,3,-6,5,-3,1,-2,-2,3)
 q(4 if back else 5,-5,-2,-2,-6,3,-6,-2,-3,-4,1)
 q(-5 if back else -7,-6,-2,-3,-6,2,-6)
 q(-9 if back else -11,-7,3,-3,3,0,6,3,3,7,3)
 dot(0,h,4);dot(2,h,3);ln(4,h-2-1j,h-2j,h+2-1j);ln(3,h-1,h+1)
def sword(h,a,l,glint):
 q=local(h,rot(a))
 q(0,-11,0,-8,-3,5,-2,10,-4,l-6,-2,l+1,0,l-6,2,10,4,5,2,-8,3)
 q(9,-10,0,-8,-2,8,-1,8,1,-8,2)
 q(11,-10,0,-8,-2,-6,0,-8,2)
 q(5,6,0,10,-3,l-6,-1,l,0,l-6,1,10,3)
 q(7,7,0,10,-3,l-6,-1,l,0)
 q(29 if glint else 15,9,0,12,-1,l-4,0,12,1)
 q(-7,10,3,l-6,1,l,0)
 for side in [-1,1]:
  g=local(h,rot(a))
  g(0,3,0,2,6*side,0,10*side,7,7*side,10,3*side,7,0)
  g(10,4,0,3,6*side,2,8*side,7,6*side,9,3*side,6,0)
  g(12,4,0,3,6*side,2,8*side,6,5*side)
  g(-11,6,6*side,9,3*side)
 q(11,3,0,6,-3,9,0,6,3)
 q(14,4,0,6,-2,8,0,6,2)
 q(17,5,0,6,-1,7,0,6,1)
 q(1,-4,-2,-1,-4,3,-3,3,3,0,4,-4,2)
 q(4,-3,-2,0,-3,2,-2,2,0,-2,1)
 q(-6,-3,-2,0,-3,2,-2)
def face(o,angle,wind,blink):
 q=local(o,rot(angle))
 q(0,-12,4,-10,-2,-17,-5,-10,-6,-12,-10,-6,-9,-3,-13,5,-12,11,-8,12,-3,9,0,10,4,8,11,0,9,-4,5,-10,10)
 q(20,-6,0,0,-8,8,-6,9,4,3,9,-4,8)
 q(22,1,-4,8,-4,8,3,5,5,1,2)
 q(0,0,1,4,4,10,2,10,5,7,11,0,8,-2,3)
 q(3,0,2,4,5,9,3,9,5,7,9,1,7)
 q(-5,1,3,4,5,9,3)
 q(-1,4,6,4,8);q(-1,7,5,6,8)
 q(0,1,-3,9,-1,8,2,6,2)
 if not blink:q(-17,5,0,7,1,8,0)
 q(-18,2,-3,8,-1)
 q(0,-5,1,-3,-4,1,-1,-1,4,-4,3)
 q(21,-4,0,-2,-2,-1,0,-2,3)
 q(-19,-3,0,-2,1)
 # swept white locks
 q(23,-16,-5,-9,-5,-11,-9,-6,-8,-3,-12,5,-11,10,-8,11,-3,9,0,8,-5,5,-2,6,-6,1,-1,0,5,-2,-4,-5,0,-10,8,-9,3,-15,4,-10,0)
 q(24,-14,-4,-9,-5,-11,-9,-4,-7,-3,-11,4,-11,9,-8,11,-4,8,-6,6,-3,7,-8,0,2,1,-5,-5,-1,-8,4,-7,0,-13,3,-7,-3)
 q(25,-12,-5,-4,-5,-10,-9,-4,-8,0,-12,6,-10,10,-6,7,-8,6,-5,6,-9,0,0,1,-5,-6,-1,-3,-5)
 q(26,-7,-8,0,-9,4,-11,8,-8,5,-9,-1,-4,1,-7,-4,-6)
 q(-26,2,-11,0,-13,-1,-12)
 q(-6,-12,2,-8,0,-6,-2)
 q(-7,-10,-6,-6,-6,-4,-5)
 q(-5,-10,6,-8,3)
def cloth(s,t,v):
 # mantle and two flowing tails, each joint samples a delayed travelling wave
 def strip(L,down,w,k,colors,offset):
  arr=[]
  for i in range(23):
   u=i/22
   p=s+offset+V(-L*u,down*u+sin(u*6-t+k)*u*6+sin(u*10-t*2+k)*u*2)
   arr.append((p,(1-u**3)*w*(.85+.18*sin(u*7+k-t))))
  def band(c,a,b):
   pg(c,*[p+r*Y*a for p,r in arr],*[p+r*Y*b for p,r in arr[::-1]])
  band(0,-1.12,1.16);band(colors[0],-1,1);band(colors[1],-1,.25);band(colors[2],-.91,-.56)
  ln(colors[3],*[p-Y*r for p,r in arr[:18]])
  if w>8:ln(10,*[p+Y*(r-2) for p,r in arr[6:]])
 strip(27+34*v,40-26*v,14,0,(1,2,27,5),-4+9j)
 strip(37+24*v,25-25*v,8,1,(2,27,28,5),-2+8j)
 strip(39+24*v,13-14*v,3,1.6,(13,14,15,16),-3+3j)
 strip(48+23*v,6-13*v,4,.2,(13,15,16,17),-2-1j)
def body(o,a):
 q=local(o,a)
 q(0,-10,5,-9,-14,-12,-23,-6,-28,7,-28,13,-20,9,-7,12,5)
 q(2,-8,3,-8,-15,-10,-22,-6,-27,7,-26,11,-20,8,-8,10,4)
 for y in [-8,-14,-21]:
  q(1,-8,y-3,11,y-3,9,y+2,4,y+6,-6,y+2)
  q(4,-7,y-3,11,y-3,9,y+1,4,y+5,-5,y+1)
  q(3,-7,y-3,3,y-3,4,y+4,-6,y)
  q(5,4,y-2,9,y-2,8,y+1,4,y+4)
  q(-6,4,y+4,9,y+1)
 q(1,-10,-4,-16,10,-6,8,1,12,5,6,16,9,9,-5)
 q(3,-8,-3,-14,8,-6,6,0,10,4,4,14,7,9,-3)
 q(4,-5,-1,-7,5,0,10,2,-2)
 q(-11,-13,8,-6,6,0,10,4,4,14,7)
 q(0,-10,-6,10,-4,10,0,-10,-1)
 q(18,-9,-5,9,-3,9,-1,-9,-2)
 q(11,1,-5,7,-5,7,0,1,0)
 q(9,3,-4,6,-4,6,-1,3,-1)
 q(1,-10,-31,0,-30,11,-26,13,-20,9,-16,-5,-22,-12,-24)
 q(14,-10,-30,0,-29,10,-25,12,-21,9,-18,-5,-23,-11,-25)
 q(16,-9,-30,-1,-29,9,-25,11,-24,4,-24)
 q(-16,-5,-24,8,-20,10,-21)
 q(-17,-8,-30,-1,-29,4,-27)
 q(10,-3,-26,3,-26,0,-23,3,-20,-3,-20,0,-23)
 q(-12,-2,-26,2,-26);q(-12,-2,-20,2,-20)
def track(u,keys):
 for i,(t,*end) in enumerate(keys[1:]):
  if u<=t:
   prev,*start=keys[i]
   f=(u-prev)/(t-prev)
   return [a+(b-a)*f for a,b in zip(start,end)]
 return keys[-1][1:]
def render(kind,i,N):
 global d
 im=Image.new('RGBA',(192,160));d=ImageDraw.Draw(im)
 u=i/(N-1); t=2*pi*i/N; b=sin(t)
 hip=-42j;lean=6;v=.07;lift=b*.9
 near=-14-5j;far=13-5j;nt=ft=0
 hand=-7+V(1.2*b,1+b); off=17-6j;angle=39-1.2*b;length=41;tilt=0
 if kind in ('Walk','Run'):
  run=kind=='Run'
  stride=24 if run else 16
  def gait(x):
   p=x%1
   if p<.5:return V(stride*(1-4*p),-5),0
   f=2*p-1
   return V(-stride*cos(f*pi),-5-(19 if run else 9)*sin(f*pi)),(53 if run else 30)*sin(f*pi)
  near,nt=gait(i/N);far,ft=gait(i/N+.5)
  hip=V(0,(-35 if run else -39)+(3.3 if run else 1.9)*sin(2*t))
  lean=(26 if run else 11)+2*sin(2*t);lift=0
  v=.99 if run else .45
  hand=V(-4-(12 if run else 12)*cos(t),-6-(8 if run else 5)*cos(t)**2)
  off=V(11+(18 if run else 13)*cos(t),-11-8*cos(t)**2)
  angle=(162 if run else 31)+(10 if run else 13)*cos(t)
  tilt=6 if run else 1
 elif kind in ('Jump','Fall'):
  f=u if kind=='Jump' else 1-u
  hip=V(0,-39-2*f);lift=0;v=.6
  lean=12+7*f;tilt=-9*f if kind=='Jump' else 9*(1-f)
  near=V(-11-16*f,-4-14*f);nt=25+30*f
  far=V(13+6*f,-5-20*f);ft=15*f
  hand=V(-10-7*f,-5-11*f)
  off=V(22+8*f,-20-14*f)
  angle=143+30*f if kind=='Jump' else 173+25*u
  t=(u+(kind=='Fall'))*4
 elif kind in ('Attack','Air'):
  air=kind=='Air'
  x,h,lean,hx,hy,angle=track(u,[(0,0,-42,6,-7,0,39),(.14,-4,-39,-9,-15,-10,5),(.24,-6,-37,-12,-15,-29,-52),(.33,0,-37,12,11,-41,-39),(.43,5,-35,25,31,-21,-10),(.54,6,-34,27,33,-13,0),(.65,5,-35,24,31,-8,12),(.76,3,-37,16,19,-4,39),(.87,1,-39,9,5,0,50),(1,0,-42,6,-7,0,39)])
  z=sin(pi*u)
  if air:
   hx-=10*z;hy+=3*z;angle+=12*z
   near=V(-20,-11)
  hip=V(x,h);hand=V(hx-x,hy);v=.18+.78*z;lift=0
  off=V(17-29*z,-6-5*z)
  near=V(-14-10*z,-5-(14 if air else 0)*z)
  far=V(13+12*z,-5-(19 if air else 0)*z)
  nt=36*z if air else 0;ft=20*z if air else 0
  if .36<u<.69:length=((63 if air else 74)-hx)/cos(radians(angle))
  if .28<u<.7:
   # tightly cropped tapered blade streak
   for j,c in enumerate([14,16,17]):
    trail=[hip+hand+rot(angle-(1-k/14)*((28-j*6)*z))*(length-4-j-k*.06) for k in range(15)]
    ln(c,*trail,w=2)
 elif kind=='Dodge':
  f=.28+.72*sin(pi*u)**.68; v=.25+.75*f;lift=0
  hip=V(0,-42+20*f);lean=6+57*f;tilt=17*f
  near=V(-14-20*f,-5-4*f);far=V(13+9*f,-5-5*f)
  nt=32*f;hand=V(-7+6*f,1-10*f);off=V(17+19*f,-6-7*f);angle=138+36*f
  if f>.5:
   for j in range(5):
    p=V(-25-j*4,-13-j*6);ln(15 if j%2 else 29,p,p-7-int(24*f+7*sin(t+j)))
 axis=rot(lean);sh=hip+axis*(-24j)+Y*lift
 cloth(sh,t,v)
 leg(hip+4,far,ft,True);leg(hip-4,near,nt,False)
 arm(sh+6,hip+off,True,1)
 body(hip+Y*lift,axis)
 face(sh+axis*(-14j)+2,tilt+lean*.15,v,False)
 arm(sh-6,hip+hand,False,1)
 sword(hip+hand,angle,length,kind in ('Attack','Air'))
 return im
names=dict(Idle=16,Walk=16,Run=16,Jump=18,Fall=16,Attack=22,Air=22,Dodge=16)
proof=Image.new('RGB',(192*5,160*8),'#363146')
for row,(name,count) in enumerate(names.items()):
 frames=[]
 for i in range(count):
  im=render(name,i,count)
  x,y,r,b=im.getbbox()
  if min(x,y,192-r,160-b)<1:print('clipped',name,i+1,im.getbbox())
  im.save(dest/f'{name}{i+1:02d}.png')
  frames.append(im)
 for col,k in enumerate((0,.2,.4,.53,.75)):
  f=frames[round(k*(count-1))]
  proof.paste(f,(192*col,row*160),f)
proof.save(dest.parent/'VeilProof.png')

