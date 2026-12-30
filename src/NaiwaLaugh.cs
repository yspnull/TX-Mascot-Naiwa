using System;
using System.Drawing;
using System.Drawing.Drawing2D;

// All times are measured on the installed WAV's clock. The hands stay planted
// on the abdomen while the shoulders and the jaw follow different phases.
internal static partial class Naiwa {
    sealed partial class Pose {
        double hug,grin,jaw,swelling,arch,kick,sway;
        static readonly int[] Bursts={
            490,650,910,1090,1270,1440,1640,1850,2040,2230,2430,2660,2880,3100,3320,3520,3730,3950,4170,
            4470,4690,4930,5110,5310,5520,5740,5930,6140,6340,6520,6740,6930,7130,7340,7550,7750,7950,
            8250,8450,8630,8830,9020,9180,9370,9570,9780,9970,10160,10350,
            10780,10990,11220,11400,11570,11750,11950,12160,12340,12540,12740
        };
        static double Smooth(double t,double start,double end){
            double p=Math.Max(0,Math.Min(1,(t-start)/(end-start)));
            return p*p*(3-2*p);
        }
        static double Gate(double t,double a,double b,double c,double d){
            return Smooth(t,a,b)*(1-Smooth(t,c,d));
        }
        static double Pulse(double t){
            double value=0;
            foreach(int at in Bursts){
                if(at>t+130)break;
                if(at<t-130)continue;
                double distance=Math.Abs(at-t);
                value=Math.Max(value,1-Smooth(distance,4,107));
            }
            return value;
        }
        // A broad throw back, fold at the waist and a short catch of breath.
        // Later phrases grow shorter and the final chuckles die down unevenly.
        void LaughPose(int ms){
            double t=ms;
            hug=Gate(t,0,435,13120,13980);
            if(hug<=0)return;
            double a=Gate(t,365,655,3780,4350);
            double b=Gate(t,4480,4810,7680,8130);
            double c=Gate(t,8170,8440,10110,10480);
            double d=Gate(t,10660,10980,12420,12960);
            double phrase=a+b+c+d*.78;
            double back=Gate(t,355,845,1460,2520)+Gate(t,4380,4910,5340,6230)
                       +Gate(t,8040,8540,8790,9480)+.72*Gate(t,10640,11150,11420,12140);
            double bow=Gate(t,1530,2720,3850,4650)+Gate(t,5510,6750,7810,8280)
                       +Gate(t,9090,9850,10290,10760)+.85*Gate(t,11550,12450,12900,13540);
            double inhale=Gate(t,4220,4440,4560,4800)+Gate(t,7890,8110,8270,8500)
                        +.6*Gate(t,10310,10590,10770,11040);
            double breath=Gate(t,190,395,490,650);
            double roll=Gate(t,180,720,12450,13630);
            double strength=a+b+c+d*.68;
            kick=Pulse(t-42)*strength;
            arch=back-bow;
            sway=roll*(Math.Sin(t*.0032+.58)*.82+.18*Math.Sin(t*.0094));
            grin=Gate(t,185,570,12930,13660);
            jaw=Math.Min(1,Math.Max(0,phrase*(.46+.45*Pulse(t+12)+.18*back)+.31*inhale+.16*breath));
            blink=Math.Min(1,phrase*1.28+breath*.48+.28*inhale+Gate(t,12980,13120,13210,13450));
            // Keep the two tiny pupils when the eyes open between bursts.
            gx=hug*(.56*Math.Cos(t*.0024)+.28*inhale);
            gy=.89*bow-.84*back-.27*breath;
            lean=10.5*sway;
            headShift=6.1*sway+gx*2;
            headRise=5.8*back-3.3*bow+1.6*inhale;
            press=8.3*breath-13.5*back+32.7*bow+11.8*kick-4.1*strength+4.7*inhale
                 +6*Gate(t,12900,13100,13170,13660);
            swelling=.048*inhale+.036*kick-.018*phrase+.018*back;
        }
        static P Mix(P a,P b,double by){return a+(b-a)*by;}
        void LaughHand(int s,ref double x,ref double y,ref double ax,ref double ay){
            // Avoid a straight line between the two wrists. One hand slips up
            // the belly as the opposite hand squeezes from underneath.
            double h=s<0?Smooth(hug,0,.90):Smooth(hug,.09,1);
            double targetX=(s<0?14.5:16)-kick*3+2.3*arch+s*sway*2;
            double targetY=(s<0?123:136)+kick*3+arch*3-s*sway*4;
            x+=(targetX-x)*h;y+=(targetY-y)*h+8*h*(1-h);
            double angle=Math.Atan2(-ax,ay);
            angle+=(1.66-.12*s+.07*kick-angle)*h;
            ax=-Math.Sin(angle);ay=Math.Cos(angle);
        }
        void LaughElbow(int s,P hand,P tangent,P normal,ref P a1,ref P a2,ref P b1,ref P b2,ref P joint){
            double h=s<0?Smooth(hug,0,.90):Smooth(hug,.09,1);
            double elbow=124+6*s+5*kick;
            a1=Mix(a1,B(71*s,80),h);
            a2=Mix(a2,B((103+kick*4)*s,elbow+31),h);
            b1=Mix(b1,hand-normal*9-tangent*31,h);
            b2=Mix(b2,B(62*s,elbow+3),h);
            joint=Mix(joint,B((s<0?49:57)*s,93+3*s),h);
        }
        void LaughMouth(P center){
            P lip=center+new P(.9+.6*gx,9.2-1.4*grin*blink-.7*jaw+2.2*grin*(1-blink));
            double w=11.35+grin*(2.3+2.8*blink)+6.8*jaw;
            double h=1.5+grin*3.9+24*jaw*Math.Max(.67,1+.26*Math.Min(0,arch));
            P left=lip+new P(-w,-.3-.6*sway),right=lip+new P(w,-1.1+.6*sway);
            using(var mouthPath=new GraphicsPath())
            using(var outline=PenOf(Smile,2.18f))
            using(var throat=new LinearGradientBrush(lip,lip+new P(0,h+3),C(57,45,42),C(116,59,51))){
                mouthPath.AddBezier(left,lip+new P(-w*.4,1.2+4*grin),lip+new P(w*.46,1.1+3.8*grin),right);
                mouthPath.AddBezier(right,lip+new P(w*.80,1.41*h),lip+new P(-w*.83,1.23*h),left);
                mouthPath.CloseFigure();
                g.FillPath(throat,mouthPath);
                if(jaw>.14){
                    var state=g.Save();
                    g.SetClip(mouthPath);
                    using(var tongue=new SolidBrush(C(201,110,89))){
                        g.FillEllipse(tongue,(float)(lip.x-.71*w),(float)(lip.y+h*.68),(float)(1.37*w),(float)(h*.79));
                    }
                    g.Restore(state);
                }
                g.DrawPath(outline,mouthPath);
            }
        }
    }
}
