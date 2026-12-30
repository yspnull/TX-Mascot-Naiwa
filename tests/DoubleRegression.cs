// Headless C# 5 regression. Compile alongside Interaction.cs.
public static class DoubleRegression
{
    const long T=2147483500L;
    static int checks,failed;
    static void Check(bool ok,string reason,long detail)
    {
        ++checks;
        if(!ok && ++failed<=12)System.Console.WriteLine("FAIL {0}: {1}",reason,detail);
    }
    static bool Starts(int[] p,int frame)
    {
        return p!=null && p.Length>=2 && p[0]==frame;
    }
    static int[] Tap(Interaction h,long now,int ms)
    {
        return h.Tap(100,60,200,100,now,ms);
    }
    static Interaction Pair(int gap,int ms)
    {
        var h=new Interaction();
        Check(Starts(Tap(h,T,ms),160),"first tap animation",gap);
        Check(!h.TakeLaugh(T+gap),"single tap laughed",gap);
        Check(Starts(Tap(h,T+gap,ms),160),"second tap animation",gap);
        return h;
    }
    static void Timing()
    {
        foreach(int limit in new[]{0,1,200,500,850,1000}) {
            for(int gap=0;gap<=1100;gap++) {
                var h=Pair(gap,limit);
                long at=T+gap;
                Check(!h.TakeLaugh(at) && !h.TakeLaugh(at+850),"early consumption",gap);
                Check(h.TakeLaugh(at+851)==(limit>0&&gap<=limit),"double click threshold",gap);
                Check(!h.TakeLaugh(at+851) && !h.TakeLaugh(at+900),"duplicate emission",gap);
            }
        }
        foreach(int delay in new[]{851,900,1200,2999,3000,3001,6000}){
            var h=Pair(230,500);
            Check(h.TakeLaugh(T+230+delay)==(delay<=3000),"expiry",delay);
            Check(!h.TakeLaugh(T+230+delay+5),"late repeat",delay);
        }
    }
    static void Zones()
    {
        foreach(int x in new[]{0,34,35,36,100,164,165,166,199})
        foreach(int y in new[]{0,41,42,43,64,82,83,90,99})
        foreach(bool first in new[]{true,false}){
            var h=new Interaction();
            h.Tap(first?x:100,first?y:55,200,100,T,500);
            h.Tap(first?100:x,first?55:y,200,100,T+300,500);
            bool expected=x>=35&&x<=165&&y>=42&&y<83;
            Check(h.TakeLaugh(T+1151)==expected,"zone",1000*x+y);
        }
        var scaled=new Interaction();
        scaled.Tap(98,134,192,208,T,500);
        scaled.Tap(39,52,84,91,T+120,500);
        Check(scaled.TakeLaugh(T+980),"rescaled hit area",0);
    }
    static void Escalation()
    {
        foreach(int gap in new[]{1,399,850})foreach(int count in new[]{3,4,5}) {
            var h=Pair(200,500);
            long now=T+200+gap;
            Check(Starts(h.Tap(90,20,200,100,now,500),184),"third tap squint",gap);
            if(count>=4) {
                now+=gap;
                Check(Starts(Tap(h,now,500),187),"fourth tap glare",gap);
            }
            if(count>=5) {
                now+=gap;
                Check(Starts(Tap(h,now,500),191),"fifth tap turn",gap);
                Check(Tap(h,now+50,500)==null,"interrupting turn",gap);
            }
            Check(!h.TakeLaugh(now+851),"extra laugh after escalation",count);
        }
        var third=new Interaction();
        third.Tap(110,20,200,100,T,500);
        Tap(third,T+204,500);
        Check(Starts(Tap(third,T+402,500),184),"belly taps two and three",0);
        Check(!third.TakeLaugh(T+1502),"late pair is not taps one and two",0);
    }
    static void Cancellation()
    {
        var h=Pair(180,500);
        h.Reset();
        Check(!h.TakeLaugh(T+1200),"reset pending",0);
        Tap(h,T+1300,500);h.Reset();Tap(h,T+1450,500);
        Check(!h.TakeLaugh(T+2450),"reset first tap",0);
        foreach(int mask in new[]{0,1,2}){
            h.Reset();
            if((mask&1)!=0)Tap(h,T,500);else h.Tap(100,60,200,100,T);
            if((mask&2)!=0)Tap(h,T+200,500);else h.Tap(100,60,200,100,T+200);
            Check(!h.TakeLaugh(T+1250),"legacy overload",mask);
        }
        h=Pair(120,500);
        Check(h.TakeLaugh(T+1000),"first pair",0);
        Tap(h,T+1200,500);Tap(h,T+1320,500);
        Check(h.TakeLaugh(T+2300),"next pair",0);
    }
    public static int Main()
    {
        checks=failed=0;
        Timing();Zones();Escalation();Cancellation();
        System.Console.WriteLine("Belly double tap: {0} checks, {1} failures",checks,failed);
        return failed==0?0:1;
    }
}
