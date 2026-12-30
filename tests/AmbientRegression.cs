using System;
using System.Drawing;

// Deterministic, headless checks. No operating-system state is queried.
public static class AmbientRegression
{
    const long T=2147483000L;
    static int checks,failed;
    static void Check(bool ok,string name,long detail)
    {
        checks++;
        if(!ok && ++failed<=15)Console.WriteLine("FAIL {0}: {1}",name,detail);
    }
    static int VerifyLanding(int[] pairs)
    {
        int mask=0,sum=0;
        Check(pairs.Length>=6&&pairs.Length%2==0,"landing pairs",pairs.Length);
        for(int i=0;i+1<pairs.Length;i+=2) {
            Check(pairs[i]>=223 && pairs[i]<=231,"landing frame",pairs[i]);
            Check(pairs[i+1]>0,"landing duration",pairs[i+1]);
            mask|=1<<(pairs[i]-223);sum+=pairs[i+1];
        }
        Check(pairs[pairs.Length-2]==231,"final landing frame",mask);
        Check(sum>0 && sum<1500,"landing length",sum);
        var m=new Motion();
        m.React(pairs,T);
        int age=0;
        for(int k=0;k+1<pairs.Length;k+=2){
            int f=m.Frame(T+age,80,80,135,1);
            Check(f==pairs[k],"landing preempted by motion",f);
            age+=pairs[k+1];
        }
        Check(m.Frame(T+sum,90,80,135,-1)==6,"settle after landing",sum);
        return mask;
    }
    static void CarryTest()
    {
        foreach(int h in new[]{44,91,208,520})foreach(int step in new[]{8,16,33,40}){
            var left=new Carry();var right=new Carry();
            left.Start(-900,-710,T);right.Start(-900,-710,T);
            double first=0,maxLater=0;
            bool rebound=false;
            for(int t=step;t<1700;t+=step){
                int d=(int)Math.Round(.8*h*Math.Min(1,t/100.0));
                int a=left.Pose(-900-d,-710,h,T+t);
                int b=right.Pose(-900+d,-710,h,T+t);
                if(t<55){Check(a==223&&b==223,"pickup",t);continue;}
                Check(a>=208&&a<=222 && b>=208&&b<=222,"carry bounds",a);
                Check(a+b==430,"symmetric motion",a+b);
                if(t>=55 && t<=125) {
                    Check(a>215 && b<215,"deflect opposite pointer",a);
                    first=Math.Max(first,a-215);
                }
                if(t>=180 && a<215)rebound=true;
                if(t>=400)maxLater=Math.Max(maxLater,Math.Abs(a-215));
                if(t>=1100)Check(a==215&&b==215,"settle at centre",t);
            }
            Check(rebound && first>maxLater,"damped rebound",step);
        }
        var c=new Carry();
        c.Start(0,0,T);
        c.Pose(0,0,140,T+64);
        int shortTap=VerifyLanding(c.Land(T+70));
        c.Start(0,0,T);
        c.Pose(0,-100,140,T+150);
        int normal=VerifyLanding(c.Land(T+150));
        c.Start(0,0,T);
        c.Pose(0,0,140,T+180);
        c.Pose(0,60,140,T+196);
        int strong=VerifyLanding(c.Land(T+196));
        Check(shortTap!=normal && normal!=strong && (strong&(1<<3))!=0,"impact variants",strong);
        for(int t=212;t<=1200;t+=16)c.Pose(0,60,140,T+t);
        Check(VerifyLanding(c.Land(T+1200))==normal,"impact decay",0);
        c.Start(-400,-240,T+2000);
        Check(c.Pose(-400,-240,90,T+2060)==215,"start resets momentum",0);
        var random=new Random(3127);
        long now=T+2060;
        for(int i=0;i<5000;i++) {
            now+=random.Next(0,280);
            int f=c.Pose(random.Next(-5000,5000),random.Next(-3000,3000),random.Next(20,560),now);
            Check(f>=208&&f<=222,"high velocity bounds",f);
        }
    }
    static IdleLife Ready()
    {
        var life=new IdleLife();life.Reset(T);return life;
    }
    static void SleepTest()
    {
        Check(IdleLife.SleepDelay==120000,"sleep delay",IdleLife.SleepDelay);
        var life=Ready();
        Check(life.Frame(T+5000,119999,6)==6 && !life.Sleeping,"before two minutes",0);
        long begin=T+5001;
        Check(life.Frame(begin,120000,6)==240 && life.Sleeping,"two minutes exact",0);
        for(int t=1;t<1560;t++) {
            int f=life.Frame(begin+t,120000+t,6);
            Check(f==240+t/195&&life.Sleeping,"nod sequence",f);
        }
        for(int t=0;t<10000;t+=20) {
            int f=life.Frame(begin+1560+t,121560+t,6);
            Check(f==248+(t/390)%8 && life.Sleeping,"sleep breathing loop",f);
        }
        for(int depth=0;depth<=8;depth++) {
            life=Ready();
            life.Frame(begin,120000,6);
            int ms=depth==8?1900:depth*195+44;
            life.Frame(begin+ms,120000+ms,6);
            long wake=begin+ms+1;
            int from=Math.Min(depth,7);
            for(int dt=0;dt<(from+1)*55;dt++) {
                int f=life.Frame(wake+dt,dt,6);
                Check(f==240+from-dt/55 && !life.Sleeping,"wake reverse",f);
            }
            Check(life.Frame(wake+(from+1)*55,500,6)==6 && !life.Active,"wake complete",depth);
        }
        foreach(int pose in new[]{0,2,8,18,25,36,40,50,59,69,76,105,152,218}){
            life=Ready();
            int f=life.Frame(T+40000,150000,pose);
            Check(f==pose&&!life.Sleeping,"non-standing sleep start",pose);
        }
        life=Ready();
        Check(life.Frame(T+40000,150000,6)==240 && life.Sleeping,"sleep before daydream",0);
    }
    static void DaydreamTest()
    {
        var life=Ready();
        Check(life.Frame(T+21000,1300,6)==6,"daydream early",0);
        int all=0,prior=232;
        for(int t=0;t<5500;t+=10) {
            int f=life.Frame(T+40000+t,1000+t,6);
            if(f==6){Check(!life.Active,"daydream exit",f);break;}
            Check(f>=232&&f<=239 && life.Active && !life.Sleeping,"daydream bounds",f);
            Check(Math.Abs(f-prior)<=1,"daydream continuity",f);
            prior=f;all|=1<<(f-232);
        }
        Check(all==255 && !life.Active,"complete daydream",all);
        foreach(int input in new[]{8,21,76,124,154,190,223}) {
            life=Ready();
            Check(life.Frame(T+40000,100,6)==232,"daydream start",0);
            int f=life.Frame(T+40240,0,input);
            Check(f==input&&!life.Active,"gesture preempts daydream",input);
        }
    }
    // Match the host's action and sleep priority without opening windows.
    static int Tick(IdleLife life,Motion motion,long now,int x,long inactive) {
        bool allow=!motion.InputPaused(now);
        bool was=life.Active;
        if(!allow && was)life.Reset(now);
        int normal=allow && life.WakingOrSleeping?6:motion.Frame(now,x,0,144,0);
        int f=allow?life.Frame(now,inactive,normal):normal;
        if(allow&&was&&!life.Active&&f==6)motion.Stop(now);
        return f;
    }
    static void PriorityTest()
    {
        var life=Ready();var m=new Motion();
        m.Stop(T+40000);
        Check(Tick(life,m,T+40000,800,110)==232,"start stare in host",0);
        m.PlayMenu(3,T+40240);
        int manual=Tick(life,m,T+40240,90,0);
        Check(manual==24&&!life.Active,"menu replaces stare immediately",manual);
        life=Ready();m.Stop(T+40000);
        Check(Tick(life,m,T+40000,800,134000)==240,"start nod in host",0);
        Check(Tick(life,m,T+42000,800,136000)==248,"start breathing in host",0);
        for(int t=0;t<440;t+=40){
            int f=Tick(life,m,T+42040+t,100+t%123,t);
            Check(f==247-t/55&&!m.Turning&&life.WakingOrSleeping,"near gaze skipped wake",f);
        }
        for(int t=440;t<940;t+=40) {
            int f=Tick(life,m,T+42040+t,154,t);
            Check(f==6&&!m.Turning&&!life.Active,"stale movement after waking",f);
        }
        int last=0;
        for(int t=960;t<1400;t+=40)last=Tick(life,m,T+42040+t,225,t-960);
        Check(last==76&&m.Turning,"no fresh gaze after wake",last);
        life=Ready();m.Stop(T+50000);
        Tick(life,m,T+50000,800,135000);
        m.PlayMenu(4,T+50500);
        int jump=Tick(life,m,T+50500,100,0);
        Check(jump==32&&!life.Active,"menu during nod",jump);
    }
    static void CoverageTest()
    {
        foreach(Rectangle s in new[]{new Rectangle(0,0,1920,1080),
                    new Rectangle(-2560,-360,2560,1440),new Rectangle(0,-2160,3840,2160),
                    new Rectangle(1440,80,1080,1920)}) {
            Check(DesktopState.Covers(s,s),"exact monitor",s.X);
            var larger=Rectangle.Inflate(s,9,8);
            Check(DesktopState.Covers(s,larger),"overscan",s.X);
            Check(DesktopState.Covers(s,Rectangle.Inflate(s,-2,-2)),"2 px tolerance",s.X);
            foreach(int inset in new[]{1,2,3,9,48}) {
                foreach(Rectangle c in new[]{
                    Rectangle.FromLTRB(s.Left+inset,s.Top,s.Right,s.Bottom),
                    Rectangle.FromLTRB(s.Left,s.Top+inset,s.Right,s.Bottom),
                    Rectangle.FromLTRB(s.Left,s.Top,s.Right-inset,s.Bottom),
                    Rectangle.FromLTRB(s.Left,s.Top,s.Right,s.Bottom-inset)})
                    Check(DesktopState.Covers(s,c)==(inset<=2),"single-edge tolerance",inset);
            }
            var max=Rectangle.FromLTRB(s.Left,s.Top+31,s.Right,s.Bottom-48);
            Check(!DesktopState.Covers(s,max),"ordinary maximized client",s.X);
            max=Rectangle.FromLTRB(s.Left,s.Top+32,s.Right,s.Bottom);
            Check(!DesktopState.Covers(s,max),"maximized auto-hide taskbar with caption",s.X);
            var other=new Rectangle(s.Right,s.Top,s.Width,s.Height);
            Check(!DesktopState.Covers(s,other),"adjacent display",s.X);
            Check(!DesktopState.Covers(s,Rectangle.Empty),"zero client",s.X);
            Check(!DesktopState.Covers(Rectangle.Empty,s),"zero display",s.X);
        }
    }
    public static int Main()
    {
        checks=failed=0;
        CarryTest();SleepTest();DaydreamTest();PriorityTest();CoverageTest();
        Console.WriteLine("Ambient: "+checks+" checks, "+failed+" failures");
        return failed==0?0:1;
    }
}
