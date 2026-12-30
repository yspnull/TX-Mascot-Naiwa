// C# 5, console only. The expected timing is independent of Motion's constants.
public static class LaughRegression
{
    const long Start=2147483200L;
    const int First=256, Step=40, Count=353, Round=14120, Hold=320;
    static int checks, samples, failures;
    static void Check(bool ok,string label,long detail)
    {
        ++checks;
        if(!ok && ++failures<=12)
            System.Console.WriteLine("FAIL {0}: {1}",label,detail);
    }
    static int Input(Motion m,long now)
    {
        ++samples;
        return m.Frame(now,(int)(now%363)-180,(int)(now%127)-72,130,
            now%193<75 ? 1 : (now%193<152 ? -1 : 0));
    }
    static void Verify(Motion m,long origin,long elapsed)
    {
        long now=origin+elapsed;
        int expected=First+(int)((elapsed/Step)%Count);
        Check(m.MenuActive(now) && m.InputPaused(now),"lost ownership",elapsed);
        Check(m.LaughAge(now)==elapsed,"absolute audio clock",elapsed);
        int actual=Input(m,now);
        Check(actual==expected,"visual clock",elapsed);
        Check(!m.Turning && m.LaughAge(now)==elapsed,"cursor stole laugh",elapsed);
    }
    static Motion Ready(bool run)
    {
        Motion m=new Motion();
        Check(m.LaughAge(Start-2200)==-1,"uninitialized clock",0);
        int f=-1;
        for(int dt=-2000;dt<0;dt+=20)
            f=m.Frame(Start+dt,dt<-500?900:200,0,120,run && dt>=-320?-1:0);
        Check(run?(f>=16&&f<=23):f==76,"previous motion",f);
        return m;
    }
    static void FreshGaze(Motion m,long now)
    {
        for(int dt=0;dt<600;dt+=20) {
            int f=m.Frame(now+dt,140,0,120,0);
            Check(f==6 && !m.Turning && m.LaughAge(now+dt)==-1,"stale gaze or audio",dt);
        }
        int last=0;
        for(int dt=600;dt<1000;dt+=20)last=m.Frame(now+dt,214,0,120,0);
        Check(last==76 && m.Turning,"new gaze not restored",last);
    }
    static void Finish(Motion m,long end)
    {
        // The audio clock must stop at the precise boundary, even before Frame.
        Check(m.LaughAge(end)==-1 && !m.MenuActive(end),"audio overran last sample",end);
        for(int dt=0;dt<Hold;dt++){
            long now=end+dt;
            Check(m.InputPaused(now) && m.LaughAge(now)==-1,"incorrect rest ownership",dt);
            Check(Input(m,now)==6 && !m.Turning,"rest interrupted",dt);
        }
        Check(!m.InputPaused(end+Hold),"rest too long",end);
        FreshGaze(m,end+Hold);
    }
    static void Finite()
    {
        for(int n=1;n<=99;n++) {
            Motion m=Ready(n%2==0);m.Laugh(Start,n);
            // Both ends of every frame, including each 608 -> 256 boundary.
            for(int i=0;i<n*Count;i++) {
                long age=(long)i*Step;
                Verify(m,Start,age);Verify(m,Start,age+Step-1);
            }
            Finish(m,Start+(long)n*Round);
        }
    }
    static void Infinite()
    {
        var m=Ready(false);m.Laugh(Start,0);
        for(int ms=0;ms<Round*3;ms++)Verify(m,Start,ms);
        // Simulate pause/resume and sparse rendering, including signed and
        // unsigned 32-bit boundaries. The audio age must never wrap per round.
        foreach(long age in new long[]{2147483646L,2147483647L,2147483648L,
                 4294967295L,4294967296L,31536000000L,315360000000L})
            Verify(m,Start,age);
        long end=Start+315360000001L;
        m.Stop(end);
        Check(!m.MenuActive(end) && !m.InputPaused(end) && m.LaughAge(end)==-1,
              "stop infinite",end);
        FreshGaze(m,end);
    }
    static void Replacement()
    {
        foreach(int n in new[]{0,1,99})
        foreach(int offset in new[]{0,39,40,827,Round-1})
        foreach(int action in new[]{0,1,2,3,4,5,6}) {
            var m=Ready(false);
            m.Laugh(Start,n);
            Verify(m,Start,offset);
            long now=Start+offset;
            switch(action){
                case 0: m.Stop(now);break;
                case 1: m.PlayMenu(3,now,2170,0);break;
                case 2: m.Play(4,now);break;
                case 3: m.React(new[]{160,55,161,65,162,100},now);break;
                case 4: m.Greet(now);break;
                case 5: m.Laugh(now,1);Verify(m,now,0);Verify(m,now,Round-1);
                        Finish(m,now+Round);continue;
                default: m.Laugh(now,0);Verify(m,now,0);Verify(m,now,1000L*Round+223);
                         continue;
            }
            Check(m.LaughAge(now)==-1,"audio after replacement",action);
            int f=m.Frame(now,80,0,120,0);
            int expected=action==0?6:(action==2?32:(action==3?160:24));
            Check(f==expected && m.MenuActive(now)==(action==1),"replacement frame",f);
            int later=m.Frame(now+173,180,0,120,0);
            Check(later<First && m.LaughAge(now+173)==-1,"laugh returned",later);
            m.Laugh(now+180,2);
            Verify(m,now+180,0);Verify(m,now+180,Round);
        }
        var rest=Ready(false);
        rest.Laugh(Start,1);
        Check(Input(rest,Start+Round)==6,"enter cooldown",0);
        rest.Laugh(Start+Round+85,1);
        Verify(rest,Start+Round+85,0);
    }
    static void Invalid()
    {
        foreach(int count in new[]{-1,100,int.MinValue,int.MaxValue}){
            Motion m=Ready(false);
            m.Laugh(Start,count);
            Check(m.LaughAge(Start)==-1 && !m.MenuActive(Start),"invalid count accepted",count);
            m.Laugh(Start+100,2);
            m.Laugh(Start+160,count);
            Verify(m,Start+100,60);
            Verify(m,Start+100,Round+22);
        }
    }
    public static int Main()
    {
        checks=samples=failures=0;
        Check(Motion.LaughFirst==First && Motion.LaughFrames==Count &&
              Motion.LaughStep==Step && Motion.LaughDuration==Round,"clock constants",0);
        Finite();Infinite();Replacement();Invalid();
        System.Console.WriteLine("Laugh clock: {0} timed samples, {1} checks, {2} failures",
                                 samples,checks,failures);
        return failures==0?0:1;
    }
}
