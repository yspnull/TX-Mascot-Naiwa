// C# 5 console test. Compile alongside Motion.cs and Interaction.cs.
public static class InteractionRegression
{
    const long T = 2147483200L;
    const int Rest = 6, Cooldown = 320;
    static readonly int[] Duration = {0,0,0,1870,1820,3300,2610,2750,2380};
    static readonly int[] Last = {0,0,0,3,4,7,5,5,5};
    static int checks, failed, frames, scenarios;
    static void Assert(bool ok,string label,long detail)
    {
        ++checks;
        if(!ok && ++failed<=20) System.Console.WriteLine("FAIL {0} ({1})",label,detail);
    }
    static int Frame(Motion m,long now,int x,int y,int dir)
    {
        ++frames;
        return m.Frame(now,x,y,140,dir);
    }
    static int Noise(Motion m,long now)
    {
        return Frame(m,now,(int)(now%407)-180,(int)(now%131)-55,
                     now%175<80?-1:1);
    }
    static Motion Warm(bool running)
    {
        var m=new Motion();
        int f=0;
        for(int t=-1900;t<0;t+=20)
            f=Frame(m,T+t,t<-640?870:180,0,running&&t>=-480?1:0);
        Assert(running?(f>=8&&f<=15):f==76,"initial tracking or running",f);
        Assert(!m.MenuActive(T),"idle marked as menu",f);
        return m;
    }
    static void Recover(Motion m,long end)
    {
        for(int i=0;i<Cooldown;++i) {
            long now=end+i;
            Assert(!m.MenuActive(now),"menu includes cooldown",i);
            Assert(m.InputPaused(now),"input released early",i);
            Assert(Noise(m,now)==Rest && !m.Turning,"input during cooldown",i);
        }
        long resume=end+Cooldown;
        Assert(!m.InputPaused(resume),"input lock too long",resume);
        for(int i=0;i<608;i+=16) {
            int f=Frame(m,resume+i,155,0,0);
            Assert(f==Rest && !m.Turning && !m.MenuActive(resume+i),"stale input replay",f);
        }
        int last=0;
        for(int i=608;i<=864;i+=16) last=Frame(m,resume+i,210,0,0);
        Assert(last==76 && m.Turning,"fresh pointer movement ignored",last);
    }
    static void Stop(Motion m,long now)
    {
        m.Stop(now);
        Assert(!m.MenuActive(now) && !m.Turning,"stop did not cancel",now);
        for(int i=0;i<704;i+=16)
            Assert(Frame(m,now+i,180,0,0)==Rest && !m.Turning,"stale pose after stop",i);
        int f=0;
        for(int i=704;i<1024;i+=16)f=Frame(m,now+i,213,0,0);
        Assert(f==76,"no gaze after stop",f);
    }
    static void Menu(int row,int period,int count)
    {
        ++scenarios;
        Motion m=Warm(count!=1);
        m.PlayMenu(row,T,period,count);
        // Record the first loop independently, then verify exact frame equality
        // across successive cycles, including non-integral frame scaling ratios.
        int[] first=new int[period];
        int cycles=count==0?5:count;
        int mask=0;
        for(int n=0;n<cycles;n++)for(int k=0;k<period;k++) {
            long now=T+(long)n*period+k;
            Assert(m.MenuActive(now)&&m.InputPaused(now),"loop not active",now);
            int f=Noise(m,now);
            Assert(f>=row*8&&f<=row*8+Last[row] && !m.Turning,"movement replaced menu pose",f);
            if(n==0){first[k]=f;mask|=1<<(f%8);}
            else Assert(f==first[k],"cycle phase drift",k);
        }
        Assert(first[0]==row*8 && first[period-1]==row*8+Last[row],"first or last pose",row);
        Assert(mask==(1<<(Last[row]+1))-1,"missing source poses",row);
        if(count>0) Recover(m,T+(long)period*count);
        else {
            long elapsed=37L*24*60*60*1000+739;
            for(int k=0;k<256;k++){
                long now=T+elapsed+k;
                Assert(m.MenuActive(now) && m.InputPaused(now),"infinite loop expired",now);
                Assert(Noise(m,now)==first[(int)((elapsed+k)%period)],"long-running phase",row);
            }
            Stop(m,T+elapsed+256);
        }
    }
    static void Replace(int row,int next,bool infinite)
    {
        ++scenarios;
        Motion m=Warm(false);
        m.PlayMenu(row,T,2600,infinite?0:3);
        for(int t=0;t<3750;t+=30)Assert(Noise(m,T+t)/8==row,"old clip interrupted",t);
        long cut=T+3750;
        m.PlayMenu(next,cut,1900,2);
        for(int i=0;i<3800;i++) {
            int f=Noise(m,cut+i);
            Assert(m.MenuActive(cut+i)&&f/8==next,"selection not applied",f);
            if(i%1900==0)Assert(f==next*8,"replacement did not restart",f);
        }
        Recover(m,cut+3800);
    }
    static bool Has(int[] pairs,int first,int last)
    {
        if(pairs==null)return false;
        for(int i=0;i<pairs.Length;i+=2)
            if(pairs[i]>=first&&pairs[i]<=last)return true;
        return false;
    }
    static bool Valid(int[] pairs,int group)
    {
        bool valid=pairs!=null && pairs.Length>=2 && pairs.Length%2==0;
        Assert(valid,"invalid reaction pairs",group);
        if(!valid)return false;
        for(int i=0;i<pairs.Length;i+=2) {
            Assert(pairs[i]>=0 && pairs[i]<=207,"reaction pose out of range",pairs[i]);
            if(pairs[i+1]<=0 || pairs[i+1]>30000){
                Assert(false,"invalid hold length",pairs[i+1]);return false;
            }
        }
        Assert(Has(pairs,group,group+7),"missing gesture group",group);
        return true;
    }
    static void React(int[] pairs,int group)
    {
        ++scenarios;
        if(!Valid(pairs,group))return;
        var m=Warm(false);
        m.PlayMenu(5,T,2000,0);
        Noise(m,T+460);
        long now=T+480;
        m.React(pairs,now);
        for(int i=0;i<pairs.Length;i+=2){
            for(int dt=0;dt<pairs[i+1];dt++) {
                int f=Noise(m,now+dt);
                Assert(f==pairs[i] && !m.Turning,"reaction timing mismatch",f);
                Assert(m.InputPaused(now+dt)&&!m.MenuActive(now+dt),"reaction ownership",i);
            }
            now+=pairs[i+1];
        }
        Recover(m,now);
    }
    static void Zones()
    {
        var h=new Interaction();
        React(h.Tap(45,41,100,100,T),152);
        React(h.Tap(47,42,100,100,T+500),160);
        h.Reset();
        React(h.Tap(130,164,200,200,T+1000),160);
        h.Reset();
        int[] a=h.Tap(24,83,100,100,T+2000), b=h.Tap(75,92,100,100,T+2200);
        bool aLeft=Has(a,168,175), bLeft=Has(b,168,175);
        Assert(aLeft!=bLeft,"both feet use the same pose",0);
        React(a,aLeft?168:176);
        React(b,bLeft?168:176);
        h.Reset();
        Valid(h.Tap(40,25,100,100,T+3000),152);
        Valid(h.Tap(40,55,100,100,T+3850),160);
        Valid(h.Tap(40,24,100,100,T+4701),152);
        Valid(h.Tap(40,24,100,100,T+4850),152);
        Valid(h.Tap(40,24,100,100,T+5000),184);
        h.Reset();
        Valid(h.Tap(40,50,100,100,T+5100),160);
    }
    static void Burst(int gap)
    {
        ++scenarios;
        var h=new Interaction();
        var m=Warm(true);
        int[] groups={152,160,184,184,192};
        long now=T;
        for(int i=0;i<5;i++) {
            now=T+(long)i*gap;
            int[] seq=h.Tap(45,i%2==0?26:65,100,100,now);
            if(!Valid(seq,groups[i]))return;
            m.React(seq,now);
            Assert(Noise(m,now)==seq[0],"new tap did not preempt",i);
            if(i>=2)React(seq,groups[i]);
            if(i==4) {
                int back=-1,peek=-1,duration=0;
                for(int k=0;k<seq.Length;k+=2){
                    if(seq[k]>=192&&seq[k]<=199&&back<0)back=k;
                    if(seq[k]>=200&&seq[k]<=207&&peek<0)peek=k;
                    duration+=seq[k+1];
                }
                Assert(back>=0 && peek>back,"back and peek order",peek);
                Assert(h.Tap(48,23,100,100,now+64)==null,"repeat restarted back turn",64);
                Assert(h.Tap(48,60,100,100,now+System.Math.Min(550,duration/2))==null,
                       "back turn interrupted",duration);
                Valid(h.Tap(52,65,100,100,now+4500),160);
            }
        }
    }
    static void CancelAndReset()
    {
        var h=new Interaction();var m=Warm(false);
        Stop(m,T);
        m.PlayMenu(7,T+1200,2377,4);
        Noise(m,T+5000);
        Stop(m,T+5001);
        int[] last=null;
        for(int n=0;n<5;n++)last=h.Tap(51,40,100,100,T+6200+n*140);
        if(!Valid(last,192))return;
        m.React(last,T+6760);
        Stop(m,T+6850);
        h.Reset();
        int[] head=h.Tap(45,23,100,100,T+6950);
        if(!Valid(head,152))return;
        m.React(head,T+8000);
        m.PlayMenu(8,T+8030,2010,0);
        Assert(Noise(m,T+8030)==64&&m.MenuActive(T+8030),"menu cannot preempt tap",0);
        m.Play(4,T+8200);
        Assert(Noise(m,T+8200)==32&&!m.MenuActive(T+8200),"single jump cannot preempt menu",0);
        Assert(Noise(m,T+9039)==36,"single jump length changed",0);
        Recover(m,T+9040);
    }
    public static int Main()
    {
        checks=failed=frames=scenarios=0;
        for(int row=3;row<=8;row++) {
            Assert(Motion.MenuDuration(row)==Duration[row],"default duration",row);
            Menu(row,Duration[row],1);
            Menu(row,1729,3);
            Menu(row,4153,2);
            Menu(row,2917,0);
            for(int to=3;to<=8;to++){
                Replace(row,to,true);
                Replace(row,to,false);
            }
        }
        Zones();Burst(125);Burst(850);CancelAndReset();
        System.Console.WriteLine("Interaction: {0} scenarios, {1} samples, {2} assertions, {3} failures",
                                scenarios,frames,checks,failed);
        return failed==0?0:1;
    }
}
