using System;

// The frame numbers below refer to the frog's articulated poses, never to the
// other character's atlas.  Timings include anticipation and follow-through.
internal sealed class Interaction {
    const int BurstMs=850;
    long lastTap=-5000,busyUntil;
    int streak;
    bool firstBelly,pendingLaugh;
    static readonly int[] Head={152,55,153,65,154,85,155,165,156,110,157,100,158,240,159,95};
    static readonly int[] Belly={160,55,161,65,162,100,163,110,164,165,165,145,166,125,167,100};
    static readonly int[] Left={168,65,169,65,170,90,171,105,172,235,173,115,174,90,175,85};
    static readonly int[] Right={176,65,177,65,178,90,179,105,180,235,181,115,182,90,183,85};
    static readonly int[] Squint={184,55,185,60,186,65,187,75,188,460,187,75,186,70,185,65,184,75};
    static readonly int[] Glare={187,60,188,60,189,65,190,65,191,710,190,85,188,90,186,80,184,90};
    static readonly int[] Sulk={
        191,205,192,65,193,55,194,60,195,55,196,60,197,60,198,65,199,1840,
        200,65,201,75,202,65,203,70,204,95,205,95,206,105,207,620,
        196,70,195,75,194,80,193,80,192,80,6,80
    };
    public void Reset(){streak=0;lastTap=-5000;busyUntil=0;firstBelly=pendingLaugh=false;}
    // Reserve the third tap for the normal escalating sequence. A delayed
    // tick after sleep or a long menu interaction must not replay old input.
    public bool TakeLaugh(long now) {
        if(!pendingLaugh || now-lastTap<=BurstMs)return false;
        pendingLaugh=false;
        return now-lastTap<=3000;
    }
    public int[] Tap(int x,int y,int width,int height,long now) {
        return Tap(x,y,width,height,now,0);
    }
    public int[] Tap(int x,int y,int width,int height,long now,int doubleMs) {
        if(now<busyUntil || width<1 || height<1)return null;
        long gap=now-lastTap;
        bool belly=doubleMs>0 && 40L*x>=7L*width && 40L*x<=33L*width &&
                   100L*y>=42L*height && 100L*y<83L*height;
        pendingLaugh=firstBelly && belly && gap>=0 && gap<=doubleMs;
        streak=(gap<=BurstMs || pendingLaugh) ? streak+1 : 1;
        firstBelly=streak==1 && belly;
        lastTap=now;
        if(streak>=5) {
            streak=0;
            busyUntil=now;
            for(int i=1;i<Sulk.Length;i+=2)busyUntil+=Sulk[i];
            return Sulk;
        }
        if(streak==4)return Glare;
        if(streak==3)return Squint;
        if(100L*y<42L*height)return Head;
        if(100L*y>=83L*height)return 2L*x<width?Left:Right;
        return Belly;
    }
}

// Lateral acceleration from pointer travel drives a damped pendulum; its
// equilibrium is below the hold point. Keep the actual Windows anchor fixed
// when the pointer stops, including near taskbars and monitor boundaries.
internal sealed class Carry {
    double deflection,velocity,impact;
    long start,updated;
    int lastX,lastY;
    static double Limit(double value,double bound){return Math.Max(-bound,Math.Min(bound,value));}
    public void Start(int x,int y,long now) {
        lastX=x;lastY=y;updated=start=now;deflection=velocity=impact=0;
    }
    public int Pose(int x,int y,int height,long now) {
        double dt=Math.Max(.001,Math.Min(.12,(now-updated)/1000.0));
        updated=now;
        double scale=Math.Max(44,height);
        double side=Limit((x-lastX)/scale,.6);
        impact=Math.Max(impact*Math.Exp(-9*dt),Math.Max(0,Limit((y-lastY)/(scale*dt*6),1)));
        lastX=x;lastY=y;
        deflection=Limit(deflection-1.75*side,1);
        velocity=Limit(velocity-4*side,10);
        while(dt>0) {
            double h=Math.Min(.008,dt);
            velocity+=(-142*deflection-10.7*velocity)*h;
            deflection=Limit(deflection+velocity*h,1);
            dt-=h;
        }
        if(now-start<55)return 223;
        return 215+(int)Math.Round(7*deflection);
    }
    public int[] Land(long now) {
        if(now-start<120 && impact<.35)return new[]{223,50,224,55,225,80,230,80,231,80};
        if(impact<.32)return new[]{223,55,224,55,225,80,227,65,228,90,229,75,230,80,231,80};
        return new[]{223,45,224,45,225,50,226,75,227,55,228,85,229,80,230,80,231,90};
    }
}

// Wall-clock idleness only. Keyboard contents and input events are never read.
internal sealed class IdleLife {
    enum Mood { Ready, Daydream, Nod, Asleep, Wake }
    Mood mode;
    long nextStare,since,wakeAfter,checkSleep;
    int wakeDepth;
    static readonly int[] Stare={232,110,233,120,234,140,235,190,236,830,237,230,238,200,239,1450,238,230,237,180,236,150,235,160,234,130,233,120,232,110};
    readonly Random random=new Random();
    public const int SleepDelay=120000;
    public bool Active {get{return mode!=Mood.Ready;}}
    public bool Sleeping {get{return mode==Mood.Asleep || mode==Mood.Nod;}}
    public bool WakingOrSleeping {get{return Sleeping || mode==Mood.Wake;}}
    public void Reset(long now){
        mode=Mood.Ready;
        nextStare=now+random.Next(22000,38001);
        checkSleep=now+3500;
    }
    public IdleLife(){Reset(0);}
    // normal is the standard Motion engine frame. A real gesture or gaze
    // preempts ambient poses. Only enter a new activity from a standing pose.
    public int Frame(long now,long inactiveMs,int normal) {
        if(normal>=72 || (normal>=8 && normal<24)){
            if(Active || nextStare<now+4000)Reset(now);
            return normal;
        }
        if(mode==Mood.Ready) {
            if(normal!=6)return normal;
            if(now>=checkSleep && inactiveMs>=SleepDelay){mode=Mood.Nod;since=now;}
            else if(now>=nextStare){mode=Mood.Daydream;since=now;}
            else return normal;
        }
        long elapsed=Math.Max(0,now-since);
        if(mode==Mood.Daydream){
            // Eyes drift to the side, lids sink, then attention returns.
            for(int i=0;i<Stare.Length;i+=2){
                if(elapsed<Stare[i+1])return Stare[i];
                elapsed-=Stare[i+1];
            }
            Reset(now);
            return 6;
        }
        if(Sleeping && inactiveMs<SleepDelay) {
            wakeDepth=mode==Mood.Nod?(int)Math.Min(7,elapsed/195):7;
            mode=Mood.Wake;since=now;wakeAfter=now+(wakeDepth+1)*55;
        }
        if(mode==Mood.Wake) {
            if(now>=wakeAfter){Reset(now);return 6;}
            return 240+wakeDepth-(int)((now-since)/55);
        }
        if(mode==Mood.Nod) {
            if(elapsed<1560)return 240+(int)(elapsed/195);
            mode=Mood.Asleep;since=now;elapsed=0;
        }
        return 248+(int)((elapsed/390)%8);
    }
}
