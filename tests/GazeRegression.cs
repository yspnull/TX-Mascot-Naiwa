using System;
using System.Collections.Generic;

// Compile beside either MotionBaseline.cs or the current ..\Motion.cs.
// Use --baseline to require the original faults. The default requires a clean run.
internal static class GazeRegression
{
    const int Eye=72, Right=76, Rest=6, Step=16, Start=960;
    static readonly HashSet<string> failures=new HashSet<string>();
    static int tests, samples;
    static void Test(bool ok,string id)
    {
        ++tests;
        if(!ok && failures.Add(id))Console.WriteLine("  FAIL "+id);
    }
    static bool Look(int f) { return f>=72 && f<88; }
    static bool Tween(int f) { return f>=88 && f<152; }
    static bool Extra(int f)
    {
        // Allow open-eye idle tweens and ordinary look cels. Exclude deliberate
        // blinking, waiting, review, running, bowing, waving and jumping.
        return f==2 || f==3 || (f>=7 && f<72);
    }
    static bool WrongSide(int f)
    {
        // Right gaze should not traverse straight down, or any left-facing sector.
        return Look(f) && f>=79 && f<=86;
    }
    sealed class Pet
    {
        public readonly Motion m=new Motion();
        public int t=0;
        public int f=-1;
        public readonly List<string> trace=new List<string>();
        public Pet()
        {
            while(t<Start)Tick(800,600);
            Test(f==Rest,"no neutral after greeting");
            trace.Clear(); trace.Add("6");
        }
        public int Tick(int x,int y)
        {
            int next=m.Frame(t,x,y,100,0);
            ++samples;
            Test(next>=0 && next!=7 && next<152,"invalid frame");
            if(next!=f)trace.Add(next+"@"+(t-Start));
            f=next;
            t+=Step;return f;
        }
        public void Dump(string id)
        {
            Console.WriteLine(id+" | "+String.Join(" ",trace.ToArray()));
        }
    }
    static void Path(int sector,bool outside)
    {
        var p=new Pet();
        int x=(int)Math.Round(200*Math.Sin(sector*Math.PI/8));
        int y=-(int)Math.Round(200*Math.Cos(sector*Math.PI/8));
        int reached=-1,home=-1; bool wrongIn=false,wrongBack=false,action=false,repeat=false;
        for(int elapsed=0;elapsed<3160;elapsed+=Step){
            bool exit=outside && elapsed>=768;
            int f=p.Tick(exit?640:x,exit?480:y);
            if(Tween(f))Test((f-88)/4==sector,"wrong tween sector "+sector);
            if(f==Eye+sector && reached<0) reached=elapsed;
            if(sector==4 && WrongSide(f)){
                if(reached<0)wrongIn=true;else wrongBack=true;
            }
            if(reached>=0 && (home<0 || elapsed-home<300) && Extra(f))action=true;
            if(reached>=0 && f==Rest && home<0)home=elapsed;
            if(home>=0 && Look(f))repeat=true;
        }
        if(sector==4 || (sector==2 && outside))p.Dump("sector "+sector+(outside?" exit":" stop"));
        Test(reached>=0 && reached<=560,"target "+sector);
        Test(home>=768 && home<=2850,"neutral "+sector);
        Test(!wrongIn,"right approach detour");
        Test(!wrongBack,"right return detour");
        Test(!action,"extra gesture returning");
        Test(!repeat,"static position reacquired");
    }
    static void Continuous()
    {
        var p=new Pet(); bool broken=false;int first=-1;
        for(int dt=0;dt<21200;dt+=Step){
            int f=p.Tick(180+(dt/Step%6)*4,0);
            if(dt>700 && f!=Right){broken=true;if(first<0)first=dt;}
        }
        p.Dump("continuous right (21.2 s)");
        if(broken)Console.WriteLine("  tracking interrupted at "+first+" ms");
        Test(!broken,"forced loss during continuous movement");
    }
    static void LastMove()
    {
        // Stop just as the old 8.5 s cap begins forcing a transition. If no
        // movement comes in after a return starts, the last sample is stale.
        var p=new Pet();int x=200;
        bool left=false,repeat=false;
        for(int dt=0;dt<11800;dt+=Step){
            if(dt<8600)x=180+(dt/Step%6)*4;
            int f=p.Tick(x,0);
            if(dt>8500 && !Look(f))left=true;
            if(left && Look(f))repeat=true;
        }
        p.Dump("stopped at 8.6 s");
        Test(left && !repeat,"reacquired from stale last move");
    }
    static void Quick()
    {
        foreach(int delay in new int[]{32,128,240,384}){
            var p=new Pet();bool late=false,borrowed=false;
            for(int dt=0;dt<768+delay+720;dt+=Step){
                bool outside=dt>=768 && dt<768+delay;
                int f=p.Tick(outside?700:200,0);
                if(dt>=768+delay+256 && f!=Right)late=true;
                if(dt>=768 && Extra(f))borrowed=true;
            }
            if(delay==240)p.Dump("brief 240 ms exit");
            Test(!late,"slow reentry "+delay);
            Test(!borrowed,"extra gesture on quick reentry "+delay);
        }
    }
    static void Boundaries()
    {
        var p=new Pet();bool flicker=false;
        for(int dt=0;dt<3100;dt+=Step) {
            int y=dt<720?0:((dt/Step)%2==0?38:42);
            int f=p.Tick(200,y);
            if(dt>=720 && f!=Right)flicker=true;
        }
        Test(!flicker,"sector hysteresis");
        p=new Pet();flicker=false;
        for(int dt=0;dt<3100;dt+=Step){
            int x=dt<720?200:((dt/Step)%2==0?375:387);
            int f=p.Tick(x,0);
            if(dt>=720 && f!=Right)flicker=true;
        }
        Test(!flicker,"radius hysteresis");
        p=new Pet();bool spurious=false;
        for(int dt=0;dt<2450;dt+=Step){
            int f=p.Tick((dt/Step)%2==0?1:5,0);if(Look(f))spurious=true;
        }
        Test(!spurious,"dead zone");
        p=new Pet();
        for(int dt=0;dt<2450;dt+=Step){
            int f=p.Tick((dt/Step)%2==0?610:630,0);if(Look(f))spurious=true;
        }
        Test(!spurious,"distant pointer");
    }
    static void StaticAfterRest()
    {
        var p=new Pet();bool repeated=false;
        for(int t=0;t<24000;t+=Step){
            int f=p.Tick(180,0);
            if(t>=3000 && Look(f))repeated=true;
        }
        Test(!repeated,"still cursor after idle or blink");
    }
    public static int Main(string[] args)
    {
        for(int i=0;i<16;i++) {Path(i,true);Path(i,false);}
        Continuous();LastMove();Quick();Boundaries();StaticAfterRest();
        Console.WriteLine("Samples "+samples+" checks "+tests+" distinct failures "+failures.Count);
        if(args.Length==1 && args[0]=="--baseline"){
            bool reproduced=failures.Contains("right approach detour") &&
                failures.Contains("extra gesture returning") &&
                failures.Contains("forced loss during continuous movement") &&
                failures.Contains("reacquired from stale last move");
            Console.WriteLine(reproduced?"Reproduced old regressions":"Unexpected baseline result");
            return reproduced?0:2;
        }
        return failures.Count==0?0:1;
    }
}
