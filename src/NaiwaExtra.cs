using System;

// Additional poses use the existing joint rig and the exact same materials.
// In particular, keep both hands at different heights, even while suspended.
internal static partial class Naiwa {
    sealed partial class Pose {
        double extraSway, hang;
        void ExtraPose(int i) {
            if(i<=223) {
                hang=i==223?.46:1;
                double sway=i==223?0:(i-215)/7.0;
                extraSway=10*sway;
                headShift=-2*sway;headRise=2.5*hang;
                press=-5*hang;lift=6.5*hang;
                gy=.9*hang;gx=-sway*.67;
                mouth=1-.27*hang;
                return;
            }
            if(i<232) {
                // Compress at contact. Rebound rapidly before coming to rest.
                press=Pick(k,5,14,23,9,-5,0,4,1);
                lift=Pick(k,0,0,0,0,4,2,0,0);
                headRise=Pick(k,-2,-5,-6,-2,3,2,-1,0);
                blink=Pick(k,.16,.67,1,.84,.3,0,0,0);
                gy=Pick(k,.7,.65,.35,0,-.24,0,.2,.06);
                return;
            }
            if(i<240) {
                double a=Pick(k,.10,.23,.44,.70,.88,.92,.97,1);
                gx=-a*.87;gy=-a*.34;
                headShift=-a*5.3;headRise=a*2;
                lean=-a*2.5;press=4*a;
                blink=Pick(k,0,0,0,.02,.03,.14,.22,.32);
                mouth=1-.25*a;
                return;
            }
            // A slow nod, then a quiet breathing loop. No accessory or text.
            double d=i<248?Pick(k,.05,.15,.28,.42,.55,.70,.88,1):1;
            double breath=i<248?0:.5-.5*Math.Cos(k*Pi/4);
            seat=d*.71;
            blink=i<248?Pick(k,.12,.26,.48,.21,.43,.69,.93,1):1;
            lean=2*d;
            gy=.74*d;
            press=31*d-3.5*breath;
            headRise=-8*d+1.5*breath;headShift=-6*d;
            mouth=1-.28*d;
        }
        P ExtraFoot(int s) {
            if(hang==0)return new P();
            return new P((-12*s+1.7)*hang+extraSway*.21,(s<0?7:10)*hang);
        }
        void ExtraHand(int s,ref double x,ref double y,ref double a,ref double b) {
            if(hang==0)return;
            x+=((s<0?68:62)-x)*hang+extraSway*.18*s;
            y+=(s<0?19:16)*hang;
            a+=(s<0?-.08-a:-.21-a)*hang;
            b=Math.Sqrt(Math.Max(0,1-a*a));
        }
    }
}
