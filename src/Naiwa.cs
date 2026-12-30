using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Naiwa. The head, shoulders, arms and feet have separate joints. A slight
// paper grain is fixed to the cell to avoid flicker between poses.
internal static partial class Naiwa
{
    const int W=192,H=208;
    static Color C(int r,int g,int b) { return Color.FromArgb(r,g,b); }
    static readonly Color Ink=C(122,131,122),
        Milk=C(255,251,239), Pupil=C(57,64,59),
        Smile=C(96,103,88), Digit=C(67,69,64);
    static readonly double[] Easing={.12,.37,.63,.88};
    const double Pi=Math.PI;

    struct P {
        internal float x,y;
        internal P(double a,double b){x=(float)a;y=(float)b;}
        public static implicit operator PointF(P a){return new PointF(a.x,a.y);}
        public static P operator+(P a,P b){return new P(a.x+b.x,a.y+b.y);}
        public static P operator-(P a,P b){return new P(a.x-b.x,a.y-b.y);}
        public static P operator*(P a,double b){return new P(a.x*b,a.y*b);}
    }
    static double Pick(int i,params double[] data){return data[Math.Min(i,data.Length-1)];}
    static Pen PenOf(Color c,float w){
        return new Pen(c,w){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
    }
    sealed partial class Pose {
        readonly Graphics g;
        readonly int frame, row, k;
        double gx,gy,headShift,headRise,lean,lift,press,seat,step,phase,blink,wave,spread,reading,writing;
        double headScale=1, mouth=1;
        int run;
        double pat,bellyPoke,footPoke,scowl;
        int tappedSide;
        internal Pose(Graphics surface,int i){
            g=surface;frame=i;row=i/8;k=i%8;
            if(frame>=Motion.LaughFirst){ LaughPose((frame-Motion.LaughFirst)*Motion.LaughStep); }
            else if(frame>=208){ ExtraPose(i); }
            else if(frame>=152){
                switch(row) {
                    case 19:
                        pat=Pick(k,0,.28,.78,1,.52,-.26,-.12,0);
                        press=pat*29;
                        headShift=pat*-5;
                        blink=Pick(k,0,.21,.86,1,.35,0,0,0);
                        gy=Pick(k,0,-.2,-.4,-.4,-.7,-1,-.7,0);
                        headRise=-pat*4;
                        gx=Pick(k,0,0,-.1,-.1,.05,.32,.17,0);
                        break;
                    case 20:
                        bellyPoke=Pick(k,0,.42,1,.81,-.5,-.15,.09,0);
                        gy=Pick(k,0,.43,.99,1,.9,.62,.18,0);
                        press=bellyPoke*8;
                        headRise=-gy*10;
                        headShift=-5*gy;
                        lean=bellyPoke*2;
                        break;
                    case 21: case 22:
                        tappedSide=row==21?-1:1;
                        footPoke=Pick(k,0,.32,.84,1,.83,.37,.06,0);
                        double aim=Pick(k,0,.58,.93,1,1,.76,.42,0);
                        lean=-tappedSide*13*footPoke;
                        gx=tappedSide*.64*aim;
                        gy=.82*aim;
                        headShift=gx*22;
                        headRise=-gy*7;
                        press=Pick(k,0,4,-2,-4,-3,2,5,0);
                        break;
                    case 23:
                        scowl=Pick(k,.05,.19,.35,.52,.69,.84,.95,1);
                        gx=scowl*.95;
                        gy=-.13*scowl;
                        lean=-2.7*scowl;
                        headShift=-scowl*6;
                        headRise=3*scowl;
                        break;
                }
            }
            else if(frame>=72){
                int sector=i<88?i-72:(i-88)/4;
                double theta=sector*Pi/8, amount=i<88?1:Easing[(i-88)%4];
                gx=amount*Math.Sin(theta);gy=-amount*Math.Cos(theta);
                headShift=5*gx;headRise=-2.8*gy;
                lean=gx*.9;
            }
            else if(row==0){
                blink=Pick(k,0,.26,1,1,.24,0,0);
                press=1.7*blink;
            }
            else if(row==1||row==2){
                run=row==1?1:-1;phase=k*Pi/4;
                step=Math.Cos(phase);
                lift=5*step*step;press=6*(1-Math.Abs(step));
                lean=run*8;headShift=4*run;gx=.92*run;gy=-.12;
                headRise=1.6*step;
            }
            else if(row==3){
                wave=Pick(k,0,.78,1,.23);
                headShift=-4.3*wave;lean=-3*wave;
                gy=-.34*wave;gx=.3*wave;mouth+=wave*.28;
            }
            else if(row==4){
                press=Pick(k,21,-2,23,-1,11);
                lift=Pick(k,0,8,33,9,0);
                spread=Pick(k,.06,.53,1,.54,.08);
                blink=Pick(k,.55,0,0,0,.64);
                gy=Pick(k,.36,-.58,-.7,-.1,.23);
                mouth=1+spread*.5;
            }
            else if(row==5){
                seat=Pick(k,0,.18,.58,.94,1,.82,.32,0);
                press=seat*35;blink=Pick(k,0,0,.35,.56,1,.85,.23,0);
                gy=seat*.63;headShift=-4*seat;mouth=1-.4*seat;
            }
            else if(row==6){
                gx=Pick(k,0,-.28,-.55,-.16,.46,0);
                gy=Pick(k,0,-.58,-1,-.93,-.57,0);
                headShift=7*gx;headRise=-5*gy;
                lean=2*gx;
            }
            else if(row==7) {
                writing=Pick(k,0,.86,1,1,.9,0);
                gy=.95*writing;gx=Pick(k,0,.15,.4,.1,.35,0);
                headRise=-writing*4;headShift=gx*5;
                mouth=1-.32*writing;
            }
            else if(row==8){
                reading=Pick(k,0,.65,1,1,.74,0);
                headShift=4*reading;headRise=-2.8*reading;
                gy=.75*reading;gx=Pick(k,0,.65,.75,-.03,.53,0);
                mouth=1-.42*reading;
            }
            headScale=1+seat*.015;
        }
        // Coordinates are in the relaxed, standing pose. Leg extension remains
        // independent of the compression of the chest.
        P B(double x,double y) {
            double u=Math.Max(0,Math.Min(1,(185-y)/150));
            double w=1+seat*.054+press*.001;
            double dx=0,dy=0;
            if(hug>0)dx+=x*swelling*Math.Max(0,1-Math.Abs(y-129)/59);
            if(bellyPoke!=0) {
                double mid=Math.Max(0,1-Math.Abs(y-131)/51);
                dx=-x*.17*mid*bellyPoke;
            }
            if(footPoke!=0) {
                double weight=Math.Max(0,Math.Min(1,(y-66)/88));
                double side=Math.Max(0,Math.Min(1,(x*tappedSide+53)/94));
                dx-=tappedSide*8*footPoke*weight;
                dy=-23*side*weight*footPoke;
            }
            return new P(96+x*w+lean*u+dx,y-lift+press*(.06+.94*u)+1.8*seat+dy)+new P(extraSway*(1-u),0);
        }
        P TapOffset(int s){
            return s==tappedSide?new P(-s*3*footPoke,-27*footPoke):new P();
        }
        P Head(double x,double y){
            return B(5.5,35)+new P(headShift+x*headScale,y*headScale-headRise);
        }
        P Shoulder(int s) {return B(5+42*s,66+s)+new P(headShift*.59,-headRise*.36);}
        GraphicsPath Side(int s) {
            var path=new GraphicsPath();
            P crown=Head(.5,0), neck=Shoulder(s), hip=B(-5+47*s,run==0?182:174);
            P tip=Head(s*36,21-s*1.2);
            path.AddBezier(crown,Head(19*s,-1.3*s),Head(31*s,6-s*2),tip);
            path.AddBezier(tip,Head(38*s,26),neck+new P(-s*4,-2),neck);
            path.AddBezier(neck,B(1+54*s,79),B(72*s,111),B(71*s,136));
            path.AddBezier(B(71*s,136),B(70*s,161),B(59*s-2,176),hip);
            P inner=B(-5+32*s,run==0?186:178);
            if(run!=0) {
                bool front=run*s>0;
                double stride=Math.Abs(step);
                double up=(front?2:11)*stride+Math.Max(0,s*run*Math.Sin(phase))*5;
                P foot=new P(92+s*(36+21*stride),199-lift-up);
                if(front) {
                    P ank=foot+new P(7*s,-12), toe=foot+new P(19*s,-7);
                    P basePt=foot+new P(-6*s,-1);
                    path.AddBezier(hip,hip+new P(0,5),ank+new P(-s*4,-6),ank);
                    path.AddBezier(ank,ank+new P(3*s,4),toe+new P(0,-6),toe);
                    path.AddBezier(toe,toe+new P(0,6),basePt+new P(4*s,4),basePt);
                    path.AddBezier(basePt,basePt+new P(-s*7,-4),inner+new P(3*s,9),inner);
                } else {
                    P back=foot+new P(9*s,-14),ball=foot+new P(1*s,0),toe=foot+new P(-16*s,-4);
                    path.AddBezier(hip,hip+new P(0,5),back+new P(-s*3,-3),back);
                    path.AddBezier(back,back+new P(s*3,6),ball+new P(6*s,0),ball);
                    path.AddBezier(ball,ball+new P(-10*s,0),toe+new P(-s,5),toe);
                    path.AddBezier(toe,toe+new P(s,-4),inner+new P(-2*s,5),inner);
                }
                return path;
            }
            double stance=45+seat*5+spread*4;
            P F=new P(91+s*stance,199.5-lift)+ExtraFoot(s)+TapOffset(s);
            P ankle=F+new P(6*s,-9+5*seat);
            P outer=F+new P(18*s,-3);
            P sole=F+new P(s*2,0);
            P heel=F+new P(-s*8,-4);
            if(seat>.49) {
                ankle=F+new P(s*5,-17);outer=F+new P(s*17,-8);
            }
            if(s==tappedSide&&footPoke>0) {
                outer+=new P(-s*2*footPoke,-8*footPoke);
                sole+=new P(0,-footPoke);
                ankle+=new P(-s*3*footPoke,-footPoke);
            }
            path.AddBezier(hip,hip+new P(-s*1,3),ankle+new P(-s*2,-3),ankle);
            path.AddBezier(ankle,ankle+new P(s*2,1),outer+new P(s*2,-3),outer);
            path.AddBezier(outer,outer+new P(0,3),sole+new P(s*8,1),sole);
            path.AddBezier(sole,sole+new P(-s*8,0),heel+new P(0,1),heel);
            path.AddBezier(heel,heel+new P(s,-4),inner+new P(s*4,4),inner);
            return path;
        }
        void Glow(P p,double rx,double ry,Color c,float focus){
            using(var mask=new GraphicsPath()){
                mask.AddEllipse((float)(p.x-rx),(float)(p.y-ry),(float)(2*rx),(float)(2*ry));
                using(var glow=new PathGradientBrush(mask)){
                    glow.CenterColor=c;
                    glow.SurroundColors=new[]{Color.FromArgb(0,c)};
                    glow.FocusScales=new PointF(focus,focus);
                    g.FillPath(glow,mask);
                }
            }
        }
        void Body() {
            using(var l=Side(-1))using(var r=Side(1))
            using(var pen=PenOf(Ink,3.35f))using(var fill=new LinearGradientBrush(new Point(0,0),new Point(0,208),
                    C(255,249,217),C(248,221,146))) {
                double belly=run==0?186:178;
                l.AddBezier(B(-37,belly),B(-14,belly+3),B(10,belly+2),B(27,belly));
                r.Reverse();l.AddPath(r,true);l.CloseFigure();
                g.FillPath(fill,l);
                GraphicsState state=g.Save();
                g.SetClip(l);
                Glow(B(-8,100),79,98,Color.FromArgb(214,255,242,191),.50f);
                Glow(Head(-9,17),40,31,Color.FromArgb(98,255,255,230),.10f);
                Glow(B(-6,174),67,20,Color.FromArgb(78,201,170,117),.12f);
                double floor=200-lift;
                using(var shadow=new LinearGradientBrush(new PointF(0,(float)(floor-14)),new PointF(0,(float)floor+3),
                    Color.FromArgb(0,184,149,120),Color.FromArgb(134,184,149,120))) {
                    shadow.WrapMode=WrapMode.TileFlipXY;
                    g.FillRectangle(shadow,0,(float)(floor-14),192,18);
                }
                using(var patch=new GraphicsPath())using(var b=new LinearGradientBrush(B(-6,85),B(6,183),Milk,C(246,235,206))){
                    b.WrapMode=WrapMode.TileFlipXY;
                    double top=86+Math.Max(0,-arch)*23;
                    patch.AddBezier(B(8,top),B(40,top),B(61,108+(top-86)*.46),B(61,136));
                    patch.AddBezier(B(61,136),B(63,164),B(33,178),B(0,177));
                    patch.AddBezier(B(0,177),B(-40,177),B(-62,160),B(-60,135));
                    patch.AddBezier(B(-60,135),B(-57,106+(top-86)*.46),B(-22,top),B(8,top));
                    g.FillPath(b,patch);
                    Glow(B(-5,127),59,46,Color.FromArgb(140,255,255,250),.42f);
                }
                for(int s=-1;s<=1;s+=2)
                    Glow(B(63*s,133),20,36,Color.FromArgb(63,184,146,89),.22f);
                if(bellyPoke>0) {
                    P d=B(-1,132);
                    double t=bellyPoke;
                    Glow(d,28*t,20*t,Color.FromArgb((int)(146*t),171,134,94),.1f);
                    Glow(d+new P(-1,-6*t),12*t,6*t,Color.FromArgb((int)(105*t),165,126,91),.1f);
                    Glow(d+new P(0,11*t),23*t,6*t,Color.FromArgb((int)(204*t),255,255,249),.31f);
                    using(var fold=PenOf(Color.FromArgb((int)(157*t),147,120,92),2.1f)){
                        g.DrawBezier(fold,d+new P(-12,-5)*t,d+new P(-4,1)*t,d+new P(4,2)*t,d+new P(12,-6)*t);
                    }
                }
                g.Restore(state);g.DrawPath(pen,l);
                if(seat>.55){
                    using(var toePen=PenOf(Color.FromArgb(150,128,112,96),1.7f))
                    for(int s=-1;s<=1;s+=2)
                        g.DrawBezier(toePen,new P(96+s*35,191),new P(96+s*39,185),new P(96+s*47,185),new P(96+s*50,189));
                } else if(run==0) {
                    using(var toePen=PenOf(Color.FromArgb(85,113,108,95),1.25f))
                    for(int s=-1;s<=1;s+=2) {
                        P f=new P(91+s*(45+seat*5+spread*4),199.5-lift)+ExtraFoot(s)+TapOffset(s);
                        for(int j=0;j<2;j++){
                            P basePt=f+new P(s*(9+5*j),-.8-j*.5);
                            if(s==tappedSide)basePt+=new P(-s*footPoke,-(4.2+2.3*j)*footPoke);
                            g.DrawLine(toePen,basePt,basePt+new P(-s*(1.5+j*.6),-2.5));
                        }
                    }
                }
            }
        }

        void Arm(int s) {
            // Upper and lower arm curves meet tangentially at the wrist.
            double waveAmount=(s==1?wave:0);
            double open=Math.Max(spread,waveAmount);
            double forward=writing+reading;
            double swing=run==0?0:-s*run*step;
            double reachX=s<0?76:69,reachY=s<0?149:161,ax=s<0?-.17:-.48,ay=s<0?.98:.88;
            if(open>0){
                double a=open*(waveAmount>0?2.52:1.91);
                reachX=59+21*Math.Sin(a)+3*open;
                reachY=141-51*(1-Math.Cos(a));
                ax=Math.Sin(a-.35);ay=Math.Cos(a-.35);
            } else if(seat>0){
                reachX-=41*seat;reachY-=21*seat;
                ax=-Math.Sin(.37+.97*seat);ay=Math.Cos(.37+.97*seat);
            } else if(run!=0) {
                reachX=67-40*Math.Max(0,swing)+10*Math.Max(0,-swing);
                reachY=149-Math.Abs(swing)*(swing<0?19:35);
                ax=-Math.Sin(.37+1.47*swing);ay=Math.Cos(.37+1.47*swing);
            } else if(forward>0){
                reachX+=(22-reachX)*forward;
                reachY+=((s==1?105:116)-reachY)*forward;
                if(writing>0 && s==1) {
                    reachX+=Pick(k,0,4,-4,1,6,0);
                    reachY+=Pick(k,0,0,2,5,3,0);
                }
                if(reading>0 && s==1){
                    reachX+=Pick(k,0,7,0,-10,1,0);
                    reachY-=7;
                }
                ax=-Math.Sin(.37+1.75*forward);ay=Math.Cos(.37+1.75*forward);
            }
            if(pat!=0){reachX+=4*pat;reachY-=3*pat;}
            if(bellyPoke!=0){reachX+=7*bellyPoke;reachY-=14*bellyPoke;}
            if(footPoke>0&&s==tappedSide){reachY-=9*footPoke;reachX+=5*footPoke;}
            if(footPoke>0&&s!=tappedSide)reachX-=5*footPoke;
            if(scowl>0){reachX+=scowl*(s<0?-2:3);reachY-=scowl*4;}
            ExtraHand(s,ref reachX,ref reachY,ref ax,ref ay);
            if(hug>0)LaughHand(s,ref reachX,ref reachY,ref ax,ref ay);
            P hand=B(s*reachX,reachY);
            if(open>0)hand=new P(96+s*reachX+lean*.5,reachY-lift*.42+press*.45);
            P t=new P(ax*s,ay),n=new P(s*ay,-ax);
            P root=Shoulder(s), joint=B(s<0?-48:56,s<0?93:102);
            P a1=B(s<0?-63:67,82), a2=hand+n*9-t*39+new P(s*1,0);
            P b1=hand-n*9-t*20, b2=B(62*s,112);
            double fold=Math.Max(Math.Max(seat,forward),Math.Max(0,swing));
            if(open>0){
                a1=B(s*(48+16*open),76-10*open);
                a2=hand+n*10-t*29;
                b1=hand-n*10-t*38;
                b2=B(s*(51+12*open),103+open*2);
            }
            if(fold>0){
                a1=B(66*s,83);a2=B((94-9*fold)*s,124+24*fold);
                b1=hand-n*10-t*22;
                b2=B(56*s,114);
            } else if(swing<0) {
                a1=B(52*s,75);a2=hand+n*10-t*30;
                b1=hand-n*10-t*34;b2=B(60*s,110);
            }
            if(hug>0)LaughElbow(s,hand,t,n,ref a1,ref a2,ref b1,ref b2,ref joint);
            P outside=hand+n*8.2, inside=hand-n*8.2, bottom=hand+t*8.5;
            using(var path=new GraphicsPath())using(var pen=PenOf(Ink,3.15f))
            using(var fill=new LinearGradientBrush(root,hand,C(255,244,201),C(249,222,148))) {
                fill.WrapMode=WrapMode.TileFlipXY;
                path.AddBezier(root,a1,a2,outside);
                path.AddBezier(outside,outside+t*6,bottom+n*6,bottom);
                path.AddBezier(bottom,bottom-n*6,inside+t*6,inside);
                path.AddBezier(inside,b1,b2,joint);
                g.FillPath(fill,path);
                GraphicsState restore=g.Save();
                g.SetClip(path);
                Glow((root+hand)*.5+new P(s*5,0),21,36,Color.FromArgb(144,255,243,196),.28f);
                Glow(hand+t*4,18,18,C(128,128,118),.34f);
                Glow(hand+t*5,13,13,C(94,99,95),.45f);
                g.Restore(restore);
                g.DrawPath(pen,path);
                using(var digit=PenOf(Digit,2.2f)){
                    g.DrawBezier(digit,hand-n*5+t*8,hand-n*3+t*6,hand-n*3+t*4,hand-n*4+t*2);
                    g.DrawBezier(digit,hand+n*2+t*9,hand+n*3+t*7,hand+n*3+t*6,hand+n*3+t*4);
                }
            }
            if(s==1 && writing>.46) Pencil(hand);
            if(s==1 && reading>.46) Lens(hand);
        }

        void Notebook(){
            GraphicsState state=g.Save();
            P p=B(0,117);
            g.TranslateTransform(p.x,p.y);g.RotateTransform(-7);
            using(var pen=PenOf(Ink,2.3f))
            using(var cover=new SolidBrush(C(166,207,192)))
            using(var paper=new SolidBrush(C(255,251,235))) {
                g.FillRectangle(cover,-22,-20,44,42);g.DrawRectangle(pen,-22,-20,44,42);
                g.FillRectangle(paper,-19,-18,36,36);
                using(var faint=PenOf(C(160,176,181),1.55f)) {
                    for(int j=0;j<3;j++)g.DrawLine(faint,-13,-6+j*7,12-j*3,-6+j*7);
                }
                for(int j=-2;j<=2;j++)g.DrawLine(pen,j*7,-22,j*7,-16);
            }
            g.Restore(state);
        }
        void Pencil(P hand){
            P a=hand+new P(-11,9),b=hand+new P(13,-12);
            using(var pen=PenOf(Ink,6.5f))using(var ochre=PenOf(C(241,165,70),3.9f)){
                g.DrawLine(pen,a,b);g.DrawLine(ochre,a,b);
                g.DrawLine(ochre,hand+new P(-1,1),hand);
            }
            using(var point=PenOf(C(100,85,69),2.5f))g.DrawLine(point,a,a+new P(-4,3));
        }
        void Lens(P hand){
            P p=hand+new P(-10,-14);
            using(var dark=PenOf(C(85,105,115),4.8f))
            using(var shine=PenOf(C(251,255,255),2.25f))
            using(var b=new SolidBrush(Color.FromArgb(204,171,221,229))){
                g.DrawLine(dark,hand+new P(-2,-1),hand+new P(-6,-8));
                g.FillEllipse(b,p.x-13,p.y-13,26,26);
                g.DrawEllipse(dark,p.x-13,p.y-13,26,26);
                g.DrawArc(shine,p.x-8,p.y-8,16,16,202,67);
            }
        }
        void Face(){
            double signroll=-.068+.035*gx+.023*wave;
            P center=Head(0,21)+new P(3.4*gx,3.1*gy);
            using(var eyes=new SolidBrush(Pupil))
            using(var mouthPen=PenOf(Smile,2.18f))using(var lids=PenOf(Pupil,2.2f))
            using(var ring=new SolidBrush(C(183,213,106))){
                for(int s=-1;s<=1;s+=2) {
                    P eye=center+new P((22.4-1.4*Math.Abs(gx))*s,22*s*signroll);
                    float open=(float)(1-.66*blink-.25*scowl);
                    g.FillEllipse(ring,eye.x-8.75f,eye.y-8.7f*open,17.5f,17.4f*open);
                    if(blink<.80){
                        P pupil=eye+new P(3.55*gx,3.55*gy*open);
                        float ry=(float)(3.93*(1-blink*.88));
                        g.FillEllipse(eyes,pupil.x-3.98f,pupil.y-ry,7.96f,2*ry);
                    } else {
                        double curve=1.2-3.9*grin;
                        g.DrawBezier(lids,eye+new P(-4.6,0),eye+new P(-2,curve),eye+new P(2,curve),eye+new P(4.6,0));
                    }
                    if(scowl>.01) {
                        using(var brow=PenOf(Color.FromArgb((int)(245*scowl),70,74,63),2.6f)){
                            double slant=scowl*(s<0?3.4:2.05);
                            P bridge=eye+new P(0,-10+scowl*(s<0?4:2));
                            g.DrawBezier(brow,bridge+new P(-s*8,slant),bridge+new P(-s*2,slant*.57),
                                bridge+new P(s*4,-slant*.65),bridge+new P(s*9,-slant));
                        }
                    }
                }
                if(grin>0){LaughMouth(center);return;}
                P lip=center+new P(.9+.6*gx,9.2-.4*Math.Abs(gy));
                double length=11.35+.8*(mouth-1);
                g.DrawBezier(mouthPen,lip+new P(-length,-.25+scowl*1.9),lip+new P(-4.6,1.25-3*scowl),lip+new P(7.4,1.16-3.5*scowl),lip+new P(length,-1.13+scowl*1.4));
            }
        }
        // The head leads a rightward pivot. Its yaw remains independent while
        // the near shoulder opens for a look back over the shoulder.
        void PaintTurn(){
            bool peek=frame>=200;
            double yaw=Pick(k,5,23,43,68,92,122,155,180);
            double face=Pick(k,9,31,54,78,98,137,166,180);
            if(peek){
                yaw=Pick(k,180,178,174,165,150,134,119,104);
                face=Pick(k,177,163,144,121,108,96,84,75);
            }
            double a=yaw*Pi/180, h=face*Pi/180;
            double c=Math.Cos(a), z=Math.Sin(a), hc=Math.Cos(h),hz=Math.Sin(h);
            double cx=96-2.5*c+2.5*z, rx=71-15*z*z;
            double hx=96+5.5*hc+14*hz;
            double y=35-3.5*Math.Abs(Math.Sin(a*2))-(peek?3.7*hz:0);
            double skull=42-3*hz*hz;
            P crown=new P(hx,y);
            P back=new P(hx-skull-6*hz,y+30);
            P front=new P(hx+skull,y+30);
            P right=new P(cx+rx,136),left=new P(cx-rx,135);
            P basePt=new P(cx-4*c,188);
            if(z>.38) TurnArm(1,c,z,hx,y);
            TurnLeg(1,c,z);
            TurnLeg(-1,c,z);
            using(var torso=new GraphicsPath())using(var pen=PenOf(Ink,3.3f))
            using(var skin=new LinearGradientBrush(new Point(0,0),new Point(0,208),C(255,249,217),C(248,221,146))){
                torso.AddBezier(crown,new P(hx+19,y-1.3*hc),new P(front.x-8+8*hz,y+11),front);
                torso.AddBezier(front,front+new P(8-8*hz,13),right+new P(2,-25),right);
                torso.AddBezier(right,right+new P(-2,36),basePt+new P(37,0),basePt);
                torso.AddBezier(basePt,basePt+new P(-37,0),left+new P(0,35),left);
                torso.AddBezier(left,left+new P(-1,-24),back+new P(-11,10),back);
                torso.AddBezier(back,back+new P(9,-16),crown+new P(-22,0),crown);
                torso.CloseFigure();
                g.FillPath(skin,torso);
                GraphicsState save=g.Save();
                g.SetClip(torso);
                Glow(new P(cx-8,100),rx+8,98,Color.FromArgb(214,255,242,191),.50f);
                Glow(new P(hx-9,y+17),40,31,Color.FromArgb(98,255,255,230),.10f);
                Glow(new P(cx-6,174),rx,20,Color.FromArgb(78,201,170,117),.12f);
                if(yaw<151) TurnBelly(a,cx,rx);
                if(face<129) TurnFace(h,hx,y,skull,peek);
                g.Restore(save);g.DrawPath(pen,torso);
            }
            if(z<=.38) TurnArm(1,c,z,hx,y);
            TurnArm(-1,c,z,hx,y);
        }
        void TurnBelly(double a,double cx,double rx){
            using(var patch=new GraphicsPath())using(var b=new LinearGradientBrush(new Point(90,84),new Point(102,184),Milk,C(246,235,206))){
                // Project the light front patch onto elliptical cross-sections
                // of the abdomen; only the visible arc belongs on this side.
                var edge=new PointF[66];
                for(int j=0;j<=32;j++){
                    double t=Pi*j/32.0, py=132-45*Math.Cos(t);
                    double r=rx*Math.Sqrt(Math.Max(.1,1-Math.Pow((py-134)/64,2)));
                    double span=Math.Asin(.86*Math.Sin(t))/(Math.Max(.76,r/rx));
                    double left=Math.Min(Pi/2,a-span), right=Math.Min(Pi/2,a+span);
                    edge[j]=new P(cx+r*Math.Sin(left),py);
                    edge[65-j]=new P(cx+r*Math.Sin(right),py);
                }
                patch.AddPolygon(edge);
                g.FillPath(b,patch);
                GraphicsState s=g.Save();
                g.SetClip(patch,CombineMode.Intersect);
                Glow(new P(cx+rx*Math.Sin(a)-5,127),59,46,Color.FromArgb(140,255,255,250),.42f);
                g.Restore(s);
            }
        }
        void TurnFace(double h,double x,double y,double r,bool peek){
            double c=Math.Cos(h),z=Math.Sin(h);
            using(var ring=new SolidBrush(C(183,213,106)))
            using(var pupil=new SolidBrush(Pupil))using(var pen=PenOf(Smile,2.15f)){
                for(int s=-1;s<=1;s+=2){
                    double angle=h+s*.63;
                    if(angle>=Pi*.53)continue;
                    double width=Math.Max(.14,Math.Min(1,(Pi*.53-angle)/.47));
                    float radius=(float)(8.75*width);
                    P eye=new P(x+(r-4.5)*Math.Sin(angle),y+21-1.5*s*c);
                    g.FillEllipse(ring,eye.x-radius,eye.y-8.65f,2*radius,17.3f);
                    P e=eye+new P((peek?-2.15:2.75)*z*width,peek?-.65:0);
                    float iris=(float)(3.95*width);
                    g.FillEllipse(pupil,e.x-iris,e.y-3.94f,2*iris,7.88f);
                }
                if(h<1.68) {
                    double near=Math.Min(h-.30,1.57);
                    P m=new P(x+r*Math.Sin(near),y+30.2);
                    P n=new P(x+r*Math.Sin(Math.Min(1.57,h+.30)),y+29.4);
                    if(n.x-m.x>1.3f)g.DrawBezier(pen,m,m+(n-m)*.32+new P(0,1.8),m+(n-m)*.69+new P(0,1.7),n);
                }
            }
        }
        void TurnLeg(int s,double c,double z){
            double u=s*c, f=91+5*(1-c)+s*(c>=0?1:-1)*Math.Sqrt(2025*c*c+196*z*z);
            double ground=199.5-(s==1?5.7:.3)*z-3.1*Math.Max(0,s*Math.Sin(4*Math.Atan2(z,c)));
            double toe=u+.88*z;
            P root=new P(f-3*u,165);
            P ankle=new P(f,ground-10);
            P outside=ankle+new P(7,-.3);
            P top=new P(f+9+Math.Max(0,9*toe),ground-3.3);
            P basePt=new P(f,ground);
            P bottom=new P(f-9+Math.Min(0,9*toe),ground-3.3);
            using(var path=new GraphicsPath())using(var foot=new LinearGradientBrush(new Point(0,170),new Point(0,204),
                s<0?C(247,220,147):C(245,214,139),C(227,203,156)))
            using(var pen=PenOf(Ink,3.15f)){
                path.AddBezier(root+new P(9,0),root+new P(10,10),outside+new P(0,-4),outside);
                path.AddBezier(outside,outside+new P(2,3),top+new P(2,-4),top);
                path.AddBezier(top,top+new P(0,3),basePt+new P(8,0),basePt);
                path.AddBezier(basePt,basePt+new P(-9,0),bottom+new P(0,3),bottom);
                path.AddBezier(bottom,bottom+new P(-2,-4),ankle+new P(-7,2),ankle+new P(-7,0));
                path.AddBezier(ankle+new P(-7,0),ankle+new P(-7,-3),root+new P(-10,10),root+new P(-9,0));
                g.FillPath(foot,path);g.DrawPath(pen,path);
            }
        }
        void TurnArm(int s,double c,double z,double hx,double top){
            double side=s*c, front=s<0?1:-1;
            double sign=side<0?-1:1, outer=side*42;
            double baseX=hx+outer-9*z*front;
            P root=new P(baseX,top+30+10*z);
            P hand=new P(96+side*(s<0?76:69)+11*z*front,(s<0?149:161)-3*z);
            double bend=(1-z)*.27;
            P t=new P(-sign*bend,1-.5*bend*bend),n=new P(sign*t.y,bend);
            P elbow=new P(baseX+25*side-6*z,101);
            P tip=hand+t*8.5, outside=hand+n*8.2, inside=hand-n*8.2;
            P start=root+new P(7*z*sign,0);
            P joint=new P(baseX+10*side-9*sign*z,top+62-18*z);
            if(z<.39) {
                start=new P(hx+side*(42-3*z*z)+((s==1)?0:-6*z)*front,top+30);
                if(c<0)start=new P(hx+side*(42-3*z*z)+((s==-1)?0:-6*z),top+30);
            }
            using(var path=new GraphicsPath())using(var pen=PenOf(Ink,3.15f))
            using(var fill=new LinearGradientBrush(root,hand,C(255,244,201),C(249,222,148))) {
                fill.WrapMode=WrapMode.TileFlipXY;
                path.AddBezier(start,elbow+new P(6*sign,-18),outside-t*34-new P(9*z,0),outside);
                path.AddBezier(outside,outside+t*6,tip+n*6,tip);
                path.AddBezier(tip,tip-n*6,inside+t*6,inside);
                path.AddBezier(inside,inside-t*32-new P(9*z,0),elbow-new P(12*sign,-7),joint);
                g.FillPath(fill,path);
                GraphicsState save=g.Save();g.SetClip(path);
                Glow((root+hand)*.5+new P(sign*5,0),21,36,Color.FromArgb(144,255,243,196),.28f);
                Glow(hand+t*4,18,18,C(128,128,118),.34f);
                Glow(hand+t*5,13,13,C(94,99,95),.45f);
                g.Restore(save);g.DrawPath(pen,path);
                using(var digit=PenOf(Digit,2.2f)){
                    g.DrawBezier(digit,hand-n*5+t*8,hand-n*3+t*6,hand-n*3+t*4,hand-n*4+t*2);
                    g.DrawBezier(digit,hand+n*2+t*9,hand+n*3+t*7,hand+n*3+t*6,hand+n*3+t*4);
                }
            }
        }
        internal void Paint(){
            if(frame>=192 && frame<208){PaintTurn();return;}
            Body();
            Face();
            if(writing>.45)Notebook();
            Arm(-1);Arm(1);
        }
    }

    // Ordered, fixed paper tooth at subpixel scale. Draw at 2x and average
    // only covered samples, so the transparent rim stays clean on dark desktops.
    static readonly int[] Samples=new int[W*H*4];
    static readonly int[] Grain=new int[W*H];
    static Naiwa(){
        var rng=new Random(1479);
        for(int y=0;y<H;y++)for(int x=0;x<W;x++){
            int idx=y*W+x;
            for(int k=0;k<4;k++) {
                int sx=2*x+(k&1), sy=2*y+(k>>1);
                if(x>0 && x<W-1 && y>0 && y<H-1 && rng.Next(3)==0) {
                    sx+=rng.Next(-1,2);sy+=rng.Next(-1,2);
                }
                Samples[4*idx+k]=sy*W*2+sx;
            }
            Grain[idx]=rng.Next(-3,4)+(rng.Next(16)==0?5:0);
        }
    }
    static int Clip(int x){return x<0?0:x>255?255:x;}
    // Avoid allocating two large arrays on every frame of a long laugh.
    // Each renderer has its own scratch space. Returned bitmaps own a copy.
    [ThreadStatic] static int[] scratch2x;
    [ThreadStatic] static int[] scratch;
    public static Bitmap Cell(int frame){
        if(frame<0||frame>=Motion.LaughFirst+Motion.LaughFrames)throw new ArgumentOutOfRangeException("frame");
        int[] src=scratch2x??(scratch2x=new int[W*H*4]);
        int[] dst=scratch??(scratch=new int[W*H]);
        using(var b=new Bitmap(2*W,2*H,PixelFormat.Format32bppPArgb)){
            using(var g=Graphics.FromImage(b)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.ScaleTransform(2,2);
                new Pose(g,frame).Paint();
            }
            var d=b.LockBits(new Rectangle(0,0,2*W,2*H),ImageLockMode.ReadOnly,b.PixelFormat);
            try {Marshal.Copy(d.Scan0,src,0,src.Length);}
            finally{b.UnlockBits(d);}
        }
        for(int n=0;n<dst.Length;n++){
            int a=0,r=0,g=0,b=0;
            for(int k=0;k<4;k++){
                int c=src[Samples[4*n+k]];
                a+=(int)((uint)c>>24);r+=(c>>16)&255;g+=(c>>8)&255;b+=c&255;
            }
            if(a<16){dst[n]=0;continue;}
            int v=Grain[n];
            int cr=r*255/a,cg=g*255/a,cb=b*255/a;
            dst[n]=((a+2)/4<<24)|(Clip(cr+v)<<16)|(Clip(cg+v)<<8)|Clip(cb+v);
        }
        var img=new Bitmap(W,H,PixelFormat.Format32bppArgb);
        var data=img.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,img.PixelFormat);
        try { Marshal.Copy(dst,0,data.Scan0,dst.Length); }
        finally{img.UnlockBits(data);}
        return img;
    }
}
