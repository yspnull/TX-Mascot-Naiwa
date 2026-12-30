using System;

// Doulong V2. Indices 0..87 are source cells. 88..151 are the head rig's
// four intermediate poses per direction. The same poses play in reverse.
internal sealed class Motion
{
    private const int Neutral = 6;
    private const int FirstLook = 9 * 8;
    private static readonly int[][] Durations = {
        new[] { 280, 110, 110, 140, 140, 320 },
        new[] { 120, 120, 120, 120, 120, 120, 120, 220 },
        new[] { 120, 120, 120, 120, 120, 120, 120, 220 },
        new[] { 140, 140, 140, 280 },
        new[] { 140, 140, 140, 140, 280 },
        new[] { 140, 140, 140, 140, 140, 140, 140, 240 },
        new[] { 150, 150, 150, 150, 150, 260 },
        new[] { 120, 120, 120, 120, 120, 220 },
        new[] { 150, 150, 150, 150, 150, 280 },
        new[] { 170, 170, 170, 170, 170, 170, 170, 170 },
        new[] { 170, 170, 170, 170, 170, 170, 170, 170 }
    };
    private static readonly int[] IdleChoices = { 6, 6, 7, 8, 3 };
    // Menu actions have their own keyframes and holds (column, milliseconds).
    // Repeat only the moving part, so the pet does not reset its pose each cycle.
    private static readonly int[][] MenuClips = {
        null, null, null,
        new[]{0,160, 1,190,2,240, 1,190,2,240, 1,190,2,240, 1,180,3,240},
        new[]{0,170,1,150,2,210,3,150,4,230, 0,170,1,150,2,210,3,150,4,230},
        new[]{0,150,1,180,2,200,3,240,4,1900,5,230,6,200,7,200},
        new[]{0,160,1,210,2,400,3,320,4,390,3,320,2,400,1,210,5,200},
        new[]{0,150, 1,180,2,200,3,190,4,220, 1,180,2,200,3,190,4,220, 1,180,2,200,3,190,4,220, 5,230},
        new[]{0,150, 1,220,2,250,3,270,4,260, 1,220,2,250,3,270,4,260, 5,230}
    };
    private int[] timeline;
    private int period, sourceLength;
    private bool menuClip, absolute, laughing;
    public const int LaughFirst=256, LaughStep=40, LaughFrames=353;
    public const int LaughDuration=LaughFrames*LaughStep;
    private long endAt;
    private readonly Random random = new Random();
    private int active = -1, look = -1, running;
    private long start, runStart, blinkAt, idleAt;
    private bool initialized, sampled;
    private int lastX, lastY;
    private long movedAt = -5000, lookChanged;
    private int reach;
    private long lostAt = -1;
    private enum Clip { Greeting, Automatic, Requested }
    private Clip kind;
    private const int RestAfterActionMs = 320;
    private long inputResumesAt;
    public bool InputPaused(long now) {
        return active >= 0 && kind == Clip.Requested && now < inputResumesAt;
    }
    public bool Turning { get { return look >= 0; } }
    private int Pose {
        get { return reach==5 ? FirstLook+look : 88+4*look+(reach-1); }
    }

    public void Play(int row, long now)
    {
        Begin(row, now, Clip.Requested);
    }

    static int Length(int[] sequence)
    {
        int sum=0;
        for(int i=1;i<sequence.Length;i+=2)sum+=sequence[i];
        return sum;
    }

    public static int MenuDuration(int row)
    {
        return row<3 || row>=MenuClips.Length ? 0 : Length(MenuClips[row]);
    }

    public void PlayMenu(int row, long now)
    {
        PlayMenu(row, now, MenuDuration(row), 1);
    }

    public void PlayMenu(int row, long now, int milliseconds, int count)
    {
        if (row<3 || row>=MenuClips.Length) return;
        if(milliseconds<=0 || count<0)return;
        Begin(row, now, Clip.Requested, MenuClips[row],milliseconds,count);
        menuClip=true;
    }
    public bool MenuActive(long now) {return menuClip && active>=0 && now<endAt;}
    // From the same clock as the sound. A round lasts 14.12 seconds, including
    // the clip's own leading silence and the return to a standing pose.
    public void Laugh(long now,int count) {
        if(count<0 || count>99)return;
        Begin(0,now,Clip.Requested,new[]{LaughFirst,LaughDuration},LaughDuration,count);
        laughing=menuClip=true;
    }
    public long LaughAge(long now) {
        return laughing && MenuActive(now) ? Math.Max(0,now-start) : -1;
    }
    public void React(int[] sequence, long now) {
        if(sequence==null || sequence.Length==0 || sequence.Length%2!=0)return;
        Begin(0,now,Clip.Requested,sequence);
        absolute=true;
    }
    public void Stop(long now){
        initialized=true;
        look=active=-1;running=reach=0;lostAt=-1;
        sampled=menuClip=absolute=laughing=false;timeline=null;
        movedAt=now-5000;
        inputResumesAt=endAt=now;
        blinkAt=now+random.Next(3500,6400);
        idleAt=now+random.Next(14500,30000);
    }

    public void Greet(long now)
    {
        Begin(3, now, Clip.Greeting);
    }

    private void Begin(int row, long now, Clip source, int[] sequence=null,int milliseconds=0,int count=1)
    {
        if (row < 0 || row >= Durations.Length) return;
        initialized = true;
        active = row;
        start = now;
        look = -1;
        reach = 0;
        kind = source;
        timeline = sequence;
        menuClip=absolute=laughing=false;
        sourceLength=timeline==null?0:Length(timeline);
        period=milliseconds>0?milliseconds:sourceLength;
        lostAt = -1;
        running=0;
        if (source == Clip.Requested) {
            // A menu choice or a click owns the whole clip. Forget both prior
            // movement and the position from which the cursor opened the menu.
            running = 0;
            sampled = false;
            movedAt = now - 5000;
            if (timeline == null) {
                foreach (int ms in Durations[row]) period += ms;
            }
            endAt=count==0?long.MaxValue:now+(long)period*count;
            inputResumesAt=count==0?long.MaxValue:endAt+RestAfterActionMs;
        }
        // An infinite loop always ends with a new explicit command, which
        // schedules its own idle timers. Avoid adding an offset to MaxValue.
        long idleStart=source==Clip.Requested && count!=0 ? inputResumesAt : now;
        blinkAt = idleStart + random.Next(3500, 6400);
        if (row != 0 || idleAt == 0 || sequence!=null) idleAt = idleStart + random.Next(14500, 30000);
    }

    private int ClipFrame(long now)
    {
        long age = Math.Max(0L, now-start);
        if (timeline!=null) {
            if(now>=endAt || period<=0)return -1;
            if(laughing)return LaughFirst+(int)(age%period)/LaughStep;
            // Map elapsed time to the original clip without accumulating
            // rounding errors at frame boundaries or after long loops.
            age=(age%period)*sourceLength/period;
            for(int i=0;i<timeline.Length;i+=2) {
                if(age<timeline[i+1])return (absolute?0:active*8)+timeline[i];
                age-=timeline[i+1];
            }
            return -1;
        }
        int[] lengths = Durations[active];
        for(int i=0;i<lengths.Length;i++) {
            if(age<lengths[i])return active*8+i;
            age-=lengths[i];
        }
        return -1;
    }

    public int Frame(long now, int dx, int dy, int size, int direction)
    {
        if (!initialized) Greet(now);
        // Resolve a requested pose before *any* cursor, run or idle handling.
        // Discard input through the final hold; the first unlocked sample is
        // just a new baseline, not a movement accumulated during playback.
        if (active >= 0 && kind == Clip.Requested) {
            if (InputPaused(now)) {
                int cel = ClipFrame(now);
                return cel < 0 ? Neutral : cel;
            }
            active = -1;
        }
        if (!sampled || Math.Abs((long)dx - lastX) + Math.Abs((long)dy - lastY) >= 3)
        {
            if (sampled) movedAt = now;
            lastX = dx;
            lastY = dy;
            sampled = true;
        }

        // Keep the phase when reversing, so the same paw stays planted.
        if (direction != 0)
        {
            if (running == 0) runStart = now;
            running = direction;
            look = active = -1;
            reach = 0;
            lostAt = -1;
            // Preview GIFs hold the final cel longer. Continuous runs use an even stride.
            return (direction > 0 ? 8 : 16) + (int)((now - runStart) / 120 % 8);
        }
        if (running != 0)
        {
            running = 0;
            movedAt = now - 5000;
            blinkAt = now + random.Next(1500, 3500);
            idleAt = now + random.Next(12000, 26000);
        }

        // Only follow nearby motion. Use different entry and exit radii and an
        // angular dead band, so slight pointer jitter cannot flicker between poses.
        double d2 = (double)dx * dx + (double)dy * dy;
        double radius = Math.Max(1, size);
        double near = radius * (look < 0 ? .13 : .09);
        double far = radius * (look < 0 ? 3.8 : 4.2);
        bool following = now - movedAt < 1050 && d2 >= near * near && d2 <= far * far;
        // Only ambient idle clips may yield to a new pointer movement.
        if (active >= 0)
        {
            if (!(kind == Clip.Automatic && following)) {
                int cel = ClipFrame(now);
                if(cel >= 0)return cel;
            }
            active = -1;
        }
        if (following)
        {
            lostAt = -1;
            double sector = Math.Atan2(dx, -(double)dy) * (8.0 / Math.PI);
            if (sector < 0) sector += 16;
            int target = (int)(sector + .5) & 15;
            if (look < 0)
            {
                lookChanged = now;
                look = target;
                reach = 1;
                return Pose;
            }
            double distance = Math.Abs(sector - look);
            double gap = Math.Min(distance, 16 - distance);
            if (now-lookChanged >= 27) {
                if (gap > 3.5) {
                    // A sudden reversal goes through centre, never all the way
                    // around the 16-direction ring. Reverse mid-turn if needed.
                    if (reach > 1) --reach;
                    else look=target;
                    lookChanged=now;
                } else if (reach < 5) {
                    if (gap > .67) look=target;
                    ++reach;
                    lookChanged=now;
                } else if (gap > .67 && now-lookChanged >= (gap>1.5?30:55)) {
                    int steps=(target+16-look)%16;
                    look=(look+(steps<=8?1:15))%16;
                    lookChanged=now;
                }
            }
            return Pose;
        }

        if (look >= 0)
        {
            // Briefly crossing a radius should not start a full return gesture.
            if (lostAt < 0) lostAt = now;
            if (now - lostAt < 65 && now - movedAt < 1050) return Pose;
            if (now - lookChanged < 30) return Pose;
            lookChanged = now;
            if (--reach > 0) return Pose;
            look = -1;
            lostAt = -1;
            blinkAt = now + random.Next(3800, 6700);
            idleAt = Math.Max(idleAt, now + 4000);
            return Neutral;
        }

        if (now >= blinkAt)
        {
            Begin(0, now, Clip.Automatic);
            return 0;
        }

        if (now >= idleAt)
        {
            Begin(IdleChoices[random.Next(IdleChoices.Length)], now, Clip.Automatic);
            return active * 8;
        }
        return Neutral;
    }
}
