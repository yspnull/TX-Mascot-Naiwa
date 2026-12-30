// C# 5. Compile together with Motion.cs. Does not use desktop or shell APIs.
public static class RepeatRegression
{
    const long Start = 2147485300L;
    const int Neutral = 6, Hold = 320;
    // Each pair is a relative atlas column and its own duration in ms.
    static readonly int[][] Menu = {
        null, null, null,
        new[] { 0,160, 1,190, 2,240, 1,190, 2,240, 1,190, 2,240, 1,180, 3,240 },
        new[] { 0,170, 1,150, 2,210, 3,150, 4,230,
                0,170, 1,150, 2,210, 3,150, 4,230 },
        new[] { 0,150, 1,180, 2,200, 3,240, 4,1900, 5,230, 6,200, 7,200 },
        new[] { 0,160, 1,210, 2,400, 3,320, 4,390, 3,320, 2,400, 1,210, 5,200 },
        new[] { 0,150, 1,180, 2,200, 3,190, 4,220,
                1,180, 2,200, 3,190, 4,220, 1,180, 2,200, 3,190, 4,220, 5,230 },
        new[] { 0,150, 1,220, 2,250, 3,270, 4,260,
                1,220, 2,250, 3,270, 4,260, 5,230 }
    };
    static readonly int[] SingleJump={ 0,140, 1,140, 2,140, 3,140, 4,280 };
    static int probes, checks, cases, failed;

    static int Duration(int[] pairs)
    {
        int ms=0;
        for(int k=1;k<pairs.Length;k+=2)ms+=pairs[k];
        return ms;
    }
    static int Expected(int row,int[] pairs,int age)
    {
        for(int k=0;k<pairs.Length;k+=2) {
            if(age<pairs[k+1]) return 8*row+pairs[k];
            age-=pairs[k+1];
        }
        return Neutral;
    }
    static void Check(bool ok, string name, int row, int age, int got, int want)
    {
        ++checks;
        if(ok)return;
        if(++failed<=12)
            System.Console.WriteLine("FAIL {0}: row={1} age={2} got={3} expected={4}",name,row,age,got,want);
    }
    static int Frame(Motion m,long now,int x,int y,int dir)
    {
        ++probes;return m.Frame(now,x,y,130,dir);
    }
    static Motion Warm(bool priorRun)
    {
        var m=new Motion();
        int f=0;
        for(int t=-1800;t<0;t+=20)
            f=Frame(m,Start+t,t<-500?900:175,0,priorRun && t>=-420?-1:0);
        Check(priorRun?(f>=16 && f<24):f==76,"prior run/gaze",0,0,f,priorRun?16:76);
        return m;
    }
    static void Active(Motion m,int row,int[] pairs,long begin,int age,int signal)
    {
        int x=(age*17%200)-100, y=55+(age*7%90);
        int f=Frame(m,begin+age,x,y,signal);
        Check(m.InputPaused(begin+age),"lost input lock",row,age,0,1);
        Check(!m.Turning,"turning during menu",row,age,f,Neutral);
        int expected=Expected(row,pairs,age);
        Check(f==expected,"wrong frame",row,age,f,expected);
    }
    static void Complete(Motion m,int row,int[] pairs,long begin,int step,bool fresh)
    {
        ++cases;
        int end=Duration(pairs)+Hold;
        for(int t=0;t<end;t+=step)
            Active(m,row,pairs,begin,t,(t%141<85?1:-1));
        if((end-1)%step!=0)Active(m,row,pairs,begin,end-1,1);
        Check(!m.InputPaused(begin+end),"late release",row,end,1,0);
        int last=0;
        for(int t=0;t<=1120;t+=16) {
            bool moved=fresh && t>=48;
            last=Frame(m,begin+end+t,moved?200:85,0,0);
            if(!moved) {
                // Ambient blinking later on is fine. It must not trigger a gaze.
                Check(last<72 && !m.Turning,"stale input followed",row,end+t,last,Neutral);
            } else if(t==336) {
                Check(last==76,"new motion not followed",row,end+t,last,76);
            }
        }
    }
    static void Switch(int previous,int row,bool rest,bool click)
    {
        Motion m=Warm(false);
        int cut=rest?Duration(Menu[previous])+142:563;
        m.PlayMenu(previous,Start);
        for(int t=0;t<cut;t+=16)Active(m,previous,Menu[previous],Start,t,1);
        long replace=Start+cut;
        if(click)m.Play(4,replace);
        else m.PlayMenu(row,replace);
        Complete(m,row,click?SingleJump:Menu[row],replace,16,true);
    }
    public static int Main()
    {
        checks=probes=cases=failed=0;
        for(int row=3;row<=8;++row) {
            System.Console.WriteLine("Menu row {0}, {1} segments, {2} ms + 320 ms rest",
                                     row,Menu[row].Length/2,Duration(Menu[row]));
            foreach(int step in new[]{1,16,40})
                foreach(bool run in new[]{false,true})
                    foreach(bool fresh in new[]{false,true}) {
                        Motion m=Warm(run);m.PlayMenu(row,Start);
                        Complete(m,row,Menu[row],Start,step,fresh);
                    }
            for(int next=3;next<=8;next++) {
                Switch(row,next,false,false);
                Switch(row,next,true,false);
            }
            Switch(row,4,false,true);
            Switch(row,4,true,true);
            var fromClick=Warm(true);
            fromClick.Play(4,Start);
            for(int t=0;t<400;t+=16)Active(fromClick,4,SingleJump,Start,t,-1);
            fromClick.PlayMenu(row,Start+400);
            Complete(fromClick,row,Menu[row],Start+400,16,false);
        }
        System.Console.WriteLine("Cases={0} frames={1} assertions={2} failures={3}",cases,probes,checks,failed);
        return failed==0?0:1;
    }
}
