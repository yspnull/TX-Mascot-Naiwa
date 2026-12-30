using System;
using System.Collections.Generic;

// Console only. Compile with ManualBaseline.cs (--baseline) or ..\Motion.cs.
internal static class ActionRegression
{
    const int Start=1800, Idle=6, Right=76;
    static readonly int[][] Ms={
        null,null,null,
        new[]{140,140,140,280},
        new[]{140,140,140,140,280},
        new[]{140,140,140,140,140,140,140,240},
        new[]{150,150,150,150,150,260},
        new[]{120,120,120,120,120,220},
        new[]{150,150,150,150,150,280}
    };
    static readonly HashSet<string> fails=new HashSet<string>();
    static int checks,samples,clips;
    static void Check(bool ok,string id)
    {
        ++checks;
        if(!ok && fails.Add(id))Console.WriteLine("FAIL "+id);
    }
    static int Duration(int row)
    {
        int n=0;foreach(int x in Ms[row])n+=x;return n;
    }
    static int Expected(int row,int dt)
    {
        for(int i=0;i<Ms[row].Length;i++){
            if(dt<Ms[row][i])return row*8+i;
            dt-=Ms[row][i];
        }
        return Idle;
    }
    sealed class Probe
    {
        public readonly Motion m=new Motion();
        public readonly List<string> changes=new List<string>();
        int last=-1;
        public Probe(bool run)
        {
            for(int t=0;t<Start;t+=20) {
                int f=m.Frame(t,t<1320?600:160,0,100,(run&&t>=1600)?-1:0);++samples;
                last=f;
            }
            Check(run?(last>=16 && last<24):(last==Right),"setup prior gaze or run");
        }
        public int Sample(int dt,int x,int y,int dir)
        {
            int f=m.Frame(Start+dt,x,y,100,dir);++samples;
            if(f!=last){ changes.Add(f+"@"+dt); last=f; }
            return f;
        }
        public void Dump(string name){ Console.WriteLine(name+" | "+String.Join(" ",changes.ToArray())); }
    }
    // mode 0 cursor motion only; 1 short noisy direction; 2 sustained drag;
    // 3 click near the face with a previous movement timeout still in effect.
    static void Action(int row,int mode,int step,bool fresh)
    {
        Probe p=new Probe(mode>=2); int duration=Duration(row),mask=0;
        p.m.Play(row,Start);int x=0,y=0;
        bool exact=true,neutral=true,reacquired=false,locked=true;
        for(int dt=0;dt<duration+(fresh?1000:1760);dt+=step){
            int dir=0;
            if(dt<duration) {
                x=mode==3?24+(dt/step)%3:124+((dt/step)*7%60);
                y=mode==3?18:((dt/step)%4)*4;
                if(mode==1 && dt>=160 && dt<332)dir=dt<240?1:-1;
                if(mode==2)dir=((dt/200)%2==0)?-1:1;
                if(mode==3 && dt<165)dir=1;
            } else if(fresh && dt-duration<260) {
                // A last bit of motion while settling must not survive release.
                x=90+dt/step%5*4;y=18;
            } else if(fresh && dt-duration>=352) {
                x=205;y=0;
            }
            int f=p.Sample(dt,x,y,dir);
            if(dt<duration){
                if(f!=Expected(row,dt))exact=false;
                if(f/8==row)mask|=1<<(f%8);
            } else if(!fresh || dt-duration<352) {
                if(f!=Idle)neutral=false;
                if(dt-duration<300 && f!=Idle)locked=false;
            } else if(f==Right && dt-duration<=700) reacquired=true;
        }
        if(step==16 && !fresh && ((row==3&&mode==0)||(row==4&&mode==3)||(row==5&&mode==1)))
            p.Dump("row "+row+" mode "+mode);
        ++clips;
        Check(exact,mode==0?"cursor alone interrupted action":"direction interrupted action");
        Check(mask==(1<<Ms[row].Length)-1,"action missing source frames");
        Check(locked,"post-action settle interrupted");
        if(!fresh)Check(neutral,"stale motion followed");
        if(fresh)Check(reacquired,"fresh post-settle input ignored");
    }
    static void Switch(int before,int after)
    {
        var p=new Probe(false);
        const int replace=320;
        p.m.Play(before,Start);
        bool ok=true;
        for(int dt=0;dt<replace+Duration(after)+976;dt+=16) {
            if(dt==replace)p.m.Play(after,Start+dt);
            int age=dt-replace;
            bool moving=age<Duration(after);
            int f=p.Sample(dt,moving?100+(dt/16)%5*8:168,0,moving&&dt>100?(dt%112==0?1:-1):0);
            if(f!=(dt<replace?Expected(before,dt):Expected(after,age)))ok=false;
        }
        Check(ok,"explicit switch lost priority");
        ++clips;
    }
    static void Repeat(int row)
    {
        Probe p=new Probe(false);
        p.m.Play(row,Start);
        int duration=Duration(row);
        bool interrupted=false,sawLast=false;
        for(int dt=0;dt<duration+1360;dt+=16) {
            if(dt==80 || dt==160 || dt==240 || dt==320) p.m.Play(row,Start+dt);
            int dir=dt<duration && dt>=48?(dt%64==0?1:-1):0;
            int f=p.Sample(dt,dt<duration?80+(dt/16%5)*8:112,0,dir);
            if(dt<duration && f/8!=row)interrupted=true;
            if(f==row*8+Ms[row].Length-1)sawLast=true;
            if(f!=Idle && f/8!=row)interrupted=true;
            if(dt>=duration+352 && f!=Idle)interrupted=true;
        }
        Check(!interrupted && sawLast,"repeat click released action");
        ++clips;
    }
    static void AfterRelease(int row)
    {
        // Movement entirely within the cool-down must also be consumed.
        var p=new Probe(false);p.m.Play(row,Start);
        int duration=Duration(row),x=75;bool stale=false;
        for(int dt=0;dt<duration+1440;dt+=16) {
            if(dt>=duration && dt-duration<245)x+=4;
            int f=p.Sample(dt,x,0,0);
            if(dt>=duration && f!=Idle)stale=true;
        }
        Check(!stale,"motion within cooldown survived");
        ++clips;
    }
    public static int Main(string[] args)
    {
        for(int row=3;row<=8;row++) {
            foreach(int step in new[]{16,40}){
                for(int mode=0;mode<3;mode++){Action(row,mode,step,false);Action(row,mode,step,true);}
                if(row==4){Action(row,3,step,false);Action(row,3,step,true);}
            }
            for(int to=3;to<=8;to++)if(to!=row)Switch(row,to);
            Repeat(row);AfterRelease(row);
        }
        Console.WriteLine("Scenarios "+clips+" samples "+samples+" checks "+checks+" distinct failures "+fails.Count);
        if(args.Length==1 && args[0]=="--baseline"){
            bool reproduced=fails.Contains("direction interrupted action") && fails.Contains("stale motion followed")
                            && fails.Contains("repeat click released action");
            Console.WriteLine(reproduced?"Reproduced baseline":"Did not reproduce all baseline errors");
            return reproduced?0:2;
        }
        return fails.Count==0?0:1;
    }
}
