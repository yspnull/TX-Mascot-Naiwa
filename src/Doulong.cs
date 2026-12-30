using System;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;
using System.IO;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using ClockTimer=System.Windows.Forms.Timer;

[assembly: AssemblyTitle("奶蛙 · 天选姬换装")]
[assembly: AssemblyVersion("1.5.0.0")]
[assembly: AssemblyProduct("奶蛙 · 天选姬换装")]

internal sealed class Sprite : Form {
    internal Action<Point,Point> Down;
    internal Action<Point> Drag,Up;
    internal Action OpenMenu;
    internal Action CancelDrag;
    internal Sprite() {
        Text="奶蛙 · 天选姬换装";
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        ShowInTaskbar=false;
        Cursor=Cursors.Hand;
        Size=new Size(1,1);
        Location=new Point(-10000,-10000);
        SetStyle(ControlStyles.Selectable,false);
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get {var c=base.CreateParams;c.ExStyle|=0x80000|0x80|0x08000000;return c;}
    }
    static Point CursorPoint() {Point p;Native.GetCursorPos(out p);return p;}
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Left){Capture=true;Down(CursorPoint(),e.Location);}
        base.OnMouseDown(e);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(Capture && (e.Button&MouseButtons.Left)!=0)Drag(CursorPoint());
        base.OnMouseMove(e);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button==MouseButtons.Left){Up(CursorPoint());Capture=false;}
        else if(e.Button==MouseButtons.Right){Capture=false;OpenMenu();}
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture && CancelDrag!=null)CancelDrag();base.OnMouseCaptureChanged(e);}
    protected override void OnPaintBackground(PaintEventArgs e) {}
    protected override void OnPaint(PaintEventArgs e) {}
}

internal sealed class Companion : ApplicationContext {
    readonly Stopwatch watch=Stopwatch.StartNew();
    readonly EventWaitHandle stop,wake;
    readonly ClockTimer timer=new ClockTimer();
    readonly Sprite sprite=new Sprite();
    readonly FrameCache frames=new FrameCache();
    readonly Motion motion=new Motion();
    readonly LaughAudio laughSound=new LaughAudio();
    bool soundWarned;
    readonly Interaction taps=new Interaction();
    readonly Carry carry=new Carry();
    readonly IdleLife idle=new IdleLife();
    readonly DesktopState desktop=new DesktopState();
    readonly Playback options;
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly ToolStripMenuItem[] branches;
    bool besidePet;
    Rectangle menuPet,menuWork;
    int menuGap;
    readonly Icon dragonIcon, frogIcon;
    ToolStripMenuItem toggle,login,launch,header,actions,scales,dragonChoice,frogChoice;
    ToolStripMenuItem stopAction,laughAction;
    bool frog=true,editing,hiddenForFullscreen,wasBusy;
    Point pressLocal,dragPoint;
    Size pressSize;
    string NameOfPet {get{return frog?"奶蛙":"豆龙";}}
    [DllImport("user32")] static extern bool DestroyIcon(IntPtr iconHandle);
    // Build the notification icon from the actual pet, even for an executable
    // compiled without a Win32 application icon.
    static Icon PetIcon(Bitmap bmp){
        using(bmp)using(var mini=new Bitmap(bmp,48,48)){
            IntPtr h=mini.GetHicon();
            try {return (Icon)Icon.FromHandle(h).Clone();}
            finally {DestroyIcon(h);}
        }
    }
    readonly List<ToolStripMenuItem> zooms=new List<ToolStripMenuItem>();
    int zoom=175;
    readonly string scaleFile=Path.Combine(Path.GetDirectoryName(Startup.Installed),"size.txt");
    IntPtr host;
    uint pid;
    bool paused,closing,pressed,dragging,masked,top,notified,everFound;
    Point pressAt,origin,drawn;
    int prevFrame=-1,prevHeight,prevCenter,dir;
    long runUntil,checkAt,findAt,opacityAt,fadeUp,fadeDown=-1;
    byte alpha=255,priorAlpha;
    DateTime configWrite=DateTime.MinValue;
    readonly string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"ASUS\TX Mascot\Config.json");
    public Companion(EventWaitHandle exitEvent,EventWaitHandle bring) {
        stop=exitEvent;wake=bring;
        options=new Playback(Path.Combine(Path.GetDirectoryName(Startup.Installed),"playback.txt"),
                             frames.HasDragon,laughSound.Available);
        try {
            int saved;
            if(File.Exists(scaleFile) && int.TryParse(File.ReadAllText(scaleFile).Trim(),out saved)
                && saved>=75 && saved<=200 && saved%25==0)zoom=saved;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        frogIcon=PetIcon(Naiwa.Cell(6));
        if(frames.HasDragon)dragonIcon=PetIcon(frames.DragonThumbnail());
        tray.Icon=frogIcon;
        tray.Text="奶蛙 · 等待天选姬";
        menu.Font=new Font("Microsoft YaHei UI",9.5f);
        menu.ShowImageMargin=false;
        menu.ShowCheckMargin=true;
        menu.RenderMode=ToolStripRenderMode.System;
        header=Item("奶蛙  ·  天选姬换装",delegate {PlayAction(3,true);});
        header.Font=new Font(menu.Font,FontStyle.Bold);
        menu.Items.Add(new ToolStripSeparator());
        ToolStripMenuItem choose=null;
        if(frames.HasDragon){
            choose=Item("切换角色",null);
            frogChoice=new ToolStripMenuItem("奶蛙  ·  雷霆站姿",null,delegate{Choose(true,true);});
            dragonChoice=new ToolStripMenuItem("豆龙",null,delegate{Choose(false,true);});
            choose.DropDownItems.Add(frogChoice);
            choose.DropDownItems.Add(dragonChoice);
        }
        laughAction=Item("雷霆捧腹大笑",delegate{StartLaugh();});
        actions=Item("和奶蛙互动",null);
        AddAction(actions,"挥挥手",3);AddAction(actions,"跳一跳",4);AddAction(actions,"抬头看看",6);
        AddAction(actions,"认真工作",7);AddAction(actions,"检查一下",8);AddAction(actions,"坐下休息",5);
        stopAction=Item("停止动作",delegate {StopAction();});
        Item("动作设置…",delegate {EditPlayback();});
        scales=Item("奶蛙大小",null);
        foreach(int z in new[]{75,100,125,150,175,200}) {
            int v=z;
            var choice=new ToolStripMenuItem(z==100?"跟随天选姬":z+"%",null,delegate{
                zoom=v;prevFrame=-1;
                try {
                    Directory.CreateDirectory(Path.GetDirectoryName(scaleFile));
                    File.WriteAllText(scaleFile,zoom.ToString());
                } catch(IOException){Warn("当前大小生效了，但没有保存到下次登录。");}
                  catch(UnauthorizedAccessException){Warn("当前大小生效了，但没有保存到下次登录。");}
            });
            scales.DropDownItems.Add(choice);zooms.Add(choice);
        }
        launch=Item("启动天选姬",delegate {StartHost();});
        menu.Items.Add(new ToolStripSeparator());
        toggle=Item("切回天选姬",delegate {SetPause(!paused);});
        login=Item("登录时自动换装",delegate {
            try {Startup.Set(!Startup.Enabled);}
            catch(Exception e){Warn(e.Message);}
        });
        Item("关于桌宠",delegate {About();});
        menu.Items.Add(new ToolStripSeparator());
        Item("退出本次换装",delegate{Quit();});
        Item("恢复天选姬并关闭自启",delegate{
            try {Startup.Set(false);}catch(Exception e){Warn(e.Message);}
            Quit();
        });
        branches=choose==null ? new[]{actions,scales} : new[]{choose,actions,scales};
        menu.Opening+=delegate{Disturb();RefreshMenu();};
        menu.Opened+=delegate{
            if(!besidePet)return;
            // A monitor change or a hidden launch row can affect the final size.
            var rect=PlanMenu(menu.Size);
            if(menu.Location!=rect.Location)menu.Location=rect.Location;
            foreach(var item in branches) {
                var b=PlanSub(item,item.DropDown.GetPreferredSize(Size.Empty));
                item.DropDownDirection=b.Right<=menu.Left ? ToolStripDropDownDirection.Left : ToolStripDropDownDirection.Right;
            }
        };
        foreach(var branch in branches) {
            var item=branch;
            item.DropDownOpened+=delegate{
                if(!besidePet)return;
                var sub=item.DropDown;
                var target=PlanSub(item,sub.Size);
                if(sub.Location!=target.Location)sub.Location=target.Location;
            };
        }
        menu.Closed+=delegate{
            besidePet=false;
            foreach(var item in branches)item.DropDownDirection=ToolStripDropDownDirection.Default;
        };
        sprite.Down=BeginDrag;
        sprite.Drag=MoveDrag;
        sprite.Up=FinishDrag;
        sprite.CancelDrag=CancelDrag;
        sprite.OpenMenu=ShowPetMenu;
        sprite.FormClosed+=delegate{Quit();};
        tray.ContextMenuStrip=menu;
        tray.MouseDoubleClick+=delegate(object sender,MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            if(host==IntPtr.Zero)StartHost();else SetPause(!paused);
        };
        Choose(Startup.Frog,false);
        tray.Visible=true;
        timer.Interval=30;
        timer.Tick+=delegate{Tick();};
        timer.Start();
    }
    long Now {get{return watch.ElapsedMilliseconds;}}
    void RefreshMenu(){
        login.Checked=Startup.Enabled;
        laughAction.Visible=frog && motion.LaughAge(Now)<0;
        laughAction.Enabled=!paused && host!=IntPtr.Zero && !hiddenForFullscreen && sprite.Visible;
        laughAction.ShortcutKeyDisplayString=options.Touch && options.DoubleLaugh?"双击肚皮":"";
        stopAction.Visible=motion.MenuActive(Now) && !paused && host!=IntPtr.Zero;
        toggle.Text=paused?"换回"+NameOfPet:"切回天选姬，使用原菜单";
        launch.Visible=host==IntPtr.Zero;
        scales.Enabled=actions.Enabled=!paused && host!=IntPtr.Zero;
        foreach(var v in zooms)v.Checked=(v.Text==(zoom==100?"跟随天选姬":zoom+"%"));
    }
    Rectangle PlanMenu(Size size){
        Size reserve=Size.Empty;
        foreach(var item in branches){
            Size s=item.DropDown.GetPreferredSize(Size.Empty);
            reserve.Width=Math.Max(reserve.Width,s.Width);
            reserve.Height=Math.Max(reserve.Height,s.Height);
        }
        return MenuPlacement.Place(menuPet,menuWork,size,reserve,menuGap);
    }
    Rectangle PlanSub(ToolStripMenuItem item,Size size){
        int top=menu.PointToScreen(item.Bounds.Location).Y;
        return MenuPlacement.PlaceSub(menuPet,menuWork,menu.Bounds,top,size,menuGap);
    }
    void ShowPetMenu(){
        if(menu.Visible)menu.Close();
        Native.R r;
        menuPet=Native.GetWindowRect(sprite.Handle,out r)?new Rectangle(r.x,r.y,r.Width,r.Height):sprite.Bounds;
        menuWork=Screen.FromRectangle(menuPet).WorkingArea;
        menuGap=Math.Max(8,menu.Font.Height/2);
        RefreshMenu();
        besidePet=true;
        Rectangle target=PlanMenu(menu.GetPreferredSize(Size.Empty));
        menu.Show(target.Location,ToolStripDropDownDirection.BelowRight);
        if(!menu.Visible)besidePet=false;
    }
    void Choose(bool value,bool save){
        // Keep an old preference on disk so a later build can restore it.
        value=value || !frames.HasDragon;
        if(save){
            try{Startup.Frog=value;}
            catch(IOException e){Warn(e.Message);}
            catch(UnauthorizedAccessException e){Warn(e.Message);}
        }
        CancelDrag();StopAction();frog=value;
        frames.SelectPet(frog);
        tray.Icon=frog?frogIcon:dragonIcon;
        header.Text=NameOfPet+"  ·  天选姬换装";
        sprite.Text=NameOfPet+" · 天选姬换装";
        actions.Text="和"+NameOfPet+"互动";
        actions.DropDownItems[0].Text=frog?"挥挥手":"挥挥爪";
        actions.DropDownItems[5].Text=frog?"坐下休息":"趴下休息";
        scales.Text=NameOfPet+"大小";
        if(frames.HasDragon){frogChoice.Checked=frog;dragonChoice.Checked=!frog;}
        prevFrame=-1;runUntil=0;
        if(paused)SetPause(false);
        else {motion.Greet(Now);Status();}
    }
    ToolStripMenuItem Item(string title,EventHandler click){
        var item=new ToolStripMenuItem(title,null,click);
        menu.Items.Add(item);return item;
    }
    void AddAction(ToolStripMenuItem root,string text,int row){
        root.DropDownItems.Add(text,null,delegate{PlayAction(row,true);});
    }
    void Disturb(){
        long now=Now;
        if(idle.Active)motion.Stop(now);
        idle.Reset(now);taps.Reset();
    }
    void StopAction(){
        laughSound.Stop();
        Disturb();runUntil=0;motion.Stop(Now);
        timer.Interval=16;
    }
    void StartLaugh(){
        if(!frog || paused || hiddenForFullscreen || host==IntPtr.Zero || !sprite.Visible || motion.LaughAge(Now)>=0)return;
        Disturb();runUntil=0;
        motion.Laugh(Now,options.LaughCount);
        timer.Interval=16;
        SyncLaugh(Now);
    }
    void SyncLaugh(long now){
        if(!laughSound.Sync(motion.LaughAge(now),options.LaughVolume) && !soundWarned){
            soundWarned=true;
            tray.ShowBalloonTip(3500,"奶蛙","笑声暂时无法播放，请检查音频输出设备。动作会继续。",ToolTipIcon.Info);
        }
    }
    void EndLaugh(){
        laughSound.Stop();
        if(motion.LaughAge(Now)>=0)motion.Stop(Now);
    }
    void EditPlayback(){
        if(editing)return;
        editing=true;
        Disturb();
        try{
            Rectangle anchor=sprite.Visible?sprite.Bounds:new Rectangle(Cursor.Position,new Size(1,1));
            if(options.Edit(frog,anchor)){desktop.Reset();SyncLaugh(Now);}
        }finally{editing=false;}
    }
    void PlayAction(int row,bool fromMenu=false){
        laughSound.Stop();
        Disturb();
        runUntil=0;
        if(fromMenu)motion.PlayMenu(row,Now,options.Milliseconds(row),options.Count(row));
        else motion.Play(row,Now);
        timer.Interval=16;
    }
    void About(){
        string name=frames.HasDragon?"奶蛙和豆龙":"奶蛙";
        string audio=laughSound.Available?"在「动作设置」中可调节笑声音量。":"当前为静音版，大笑动作照常播放。";
        string dragon=frames.HasDragon?"豆龙图集  © 2026 Tequed232  ·  MIT\n":"";
        MessageBox.Show(name+"  ·  天选姬换装     1.5\n\n双击奶蛙肚皮，或右键选择「雷霆捧腹大笑」。\n"+
            "连点五下会让它背过身。按住左键即可拖动。\n双击托盘图标切换原版。\n"+
            "右键「动作设置」可调轮数和全屏隐藏。\n"+audio+"\n右键「停止动作」可结束播放。\n\n"+
            dragon+"奶蛙造型参考  Naiwa Hub  ·  naiwahub.com/zh/assets\n"+
            "随附笑声来源  yugh6（握石竹） · github.com/yugh6/Naiwa\n"+
            "PolyForm Noncommercial 1.0.0 · 见 LICENCE.txt 和 NOTICE.md\n本地换装工具，使用原版天选姬窗口。",
            "关于桌宠",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    void Warn(string s) {MessageBox.Show(s,NameOfPet+" · 天选姬换装",MessageBoxButtons.OK,MessageBoxIcon.Information);}
    void StartHost(){
        if(host!=IntPtr.Zero)return;
        try {
            uint other;if(Native.Find(out other)==IntPtr.Zero) {
                using(var app=Process.Start(new ProcessStartInfo(Native.AsusPath){WorkingDirectory=Path.GetDirectoryName(Native.AsusPath),UseShellExecute=true})){}
            }
            paused=false;findAt=0;
        }catch(Exception e){Warn(e.Message);}
    }
    void ClearDisplay(){
        EndLaugh();
        if(masked && !Native.Restore(host,pid))return;
        masked=false;
        if(sprite.Visible)sprite.Hide();
        prevFrame=-1;dragging=pressed=false;runUntil=0;
        hiddenForFullscreen=false;desktop.Reset();Disturb();
    }
    void SetPause(bool value){
        StopAction();CancelDrag();
        paused=value;
        if(value){
            if(masked && sprite.Visible && prevFrame>=0)fadeDown=Now;
            else ClearDisplay();
            tray.ShowBalloonTip(4500,"已切回天选姬","右击天选姬可使用原菜单。双击任务栏托盘里的"+NameOfPet+"即可换回。",ToolTipIcon.Info);
        }else {fadeDown=-1;fadeUp=Now;motion.Greet(Now);findAt=0;checkAt=0;}
        Status();
        timer.Interval=16;
    }
    private static double Ease(long age){
        double t=Math.Max(0,Math.Min(1,age/190.0));
        return t*t*(3-2*t);
    }
    void Status(){
        tray.Text=NameOfPet+(paused?" · 暂停中，双击换回":host==IntPtr.Zero?" · 等待天选姬":" · 双击切换天选姬");
    }
    void BeginDrag(Point p,Point local){
        Native.R r;
        if(!masked || !Native.Same(host,pid) || !Native.GetWindowRect(host,out r))return;
        if(idle.Active)motion.Stop(Now);
        idle.Reset(Now);
        pressLocal=local;pressSize=sprite.ClientSize;
        pressed=true;dragging=false;origin=new Point(r.x,r.y);pressAt=p;
    }
    void CancelDrag(){
        if(dragging && frog && !motion.MenuActive(Now))motion.Stop(Now);
        dragging=pressed=false;
    }
    void MoveDrag(Point p){
        if(!pressed || !Native.Same(host,pid))return;
        dragPoint=p;
        int x=p.X-pressAt.X,y=p.Y-pressAt.Y;
        if(!dragging && Math.Abs(x)+Math.Abs(y)<5)return;
        if(!dragging){
            dragging=true;taps.Reset();runUntil=0;
            if(frog && !motion.MenuActive(Now))motion.Stop(Now);
            carry.Start(pressAt.X,pressAt.Y,Now);
        }
        Native.R r;
        if(!Native.GetWindowRect(host,out r))return;
        Rectangle b=Screen.FromPoint(p).WorkingArea;
        int nx=Math.Min(b.Right-r.Width,Math.Max(b.Left,origin.X+x));
        int ny=Math.Min(b.Bottom-r.Height,Math.Max(b.Top,origin.Y+y));
        Native.SetWindowPos(host,IntPtr.Zero,nx,ny,0,0,0x4015);
    }
    void FinishDrag(Point p){
        if(!pressed)return;
        long now=Now;
        if(dragging){
            MoveDrag(p);
            if(frog && !motion.MenuActive(now)){
                carry.Pose(p.X,p.Y,prevHeight,now);
                motion.React(carry.Land(now),now);
            }
        }else if(motion.LaughAge(now)>=0){
            // More taps cannot spawn overlapping sounds. Use the menu to stop.
            taps.Reset();
        }else if(frog && options.Touch){
            int[] sequence=taps.Tap(pressLocal.X,pressLocal.Y,pressSize.Width,pressSize.Height,now,
                                    options.DoubleLaugh?SystemInformation.DoubleClickTime:0);
            if(sequence!=null)motion.React(sequence,now);
        }else PlayAction(4);
        idle.Reset(now);runUntil=0;timer.Interval=16;
        dragging=pressed=false;
    }
    void Opacity(long now) {
        if(now<opacityAt)return;
        opacityAt=now+3000;
        try{
            var t=File.GetLastWriteTimeUtc(config);if(t==configWrite)return;
            var s=File.ReadAllText(config);
            var m=System.Text.RegularExpressions.Regex.Match(s,"\"Opacity\"\\s*:\\s*([0-9.]+)");
            double a;
            if(m.Success && double.TryParse(m.Groups[1].Value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out a))
            {alpha=(byte)Math.Round(Math.Min(1,Math.Max(.05,a))*255);configWrite=t;}
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    bool EnsureMask(long now){
        if(masked && now<checkAt)return true;
        checkAt=now+1250;
        if(Native.Mask(host,pid)){masked=true;return true;}
        ClearDisplay();timer.Interval=500;
        if(!notified){
            notified=true;tray.ShowBalloonTip(3500,NameOfPet,"已保留天选姬原窗口。请让两个程序以同一用户的普通权限运行。",ToolTipIcon.Info);
        }
        return false;
    }
    void Tick(){
        if(closing)return;
        if(stop.WaitOne(0)){Quit();return;}
        if(wake.WaitOne(0)){Choose(Startup.Frog,false);if(host==IntPtr.Zero && !everFound)findAt=0;}
        long now=Now;
        if(!Native.Same(host,pid)){
            if(host!=IntPtr.Zero){ClearDisplay();host=IntPtr.Zero;Status();}
            if(now<findAt){timer.Interval=350;return;}
            host=Native.Find(out pid);
            if(host==IntPtr.Zero){findAt=now+(now<90000?800:3000);timer.Interval=350;return;}
            everFound=true;
            if(Native.Tagged(host))Native.Restore(host,pid);
            checkAt=0;notified=false;motion.Greet(now);Status();
        }
        if(paused){
            if(fadeDown>=0 && now-fadeDown<190 && prevFrame>=0 && sprite.Visible){
                priorAlpha=(byte)Math.Round(alpha*(1-Ease(now-fadeDown)));
                frames.Draw(sprite.Handle,drawn,prevHeight,prevFrame,priorAlpha);
                timer.Interval=16;
            }else{
                if(fadeDown>=0){ClearDisplay();fadeDown=-1;}
                timer.Interval=250;
            }
            return;
        }
        Native.R r;
        if(!Native.IsWindowVisible(host)||Native.IsIconic(host)||Native.Cloaked(host)||!Native.GetWindowRect(host,out r) ||
            r.Width<12 || r.Height<12 || r.Width>2400 || r.Height>2400 || r.x<=-30000 || r.y<=-30000) {
            ClearDisplay();timer.Interval=200;return;
        }
        var monitor=Screen.FromPoint(new Point(r.x+r.Width/2,r.y+r.Height/2));
        if(options.HideFullscreen && !pressed && desktop.HideForFullscreen(now,monitor.Bounds,host,sprite.Handle)){
            // Unlike a user-requested return to ASUS, hide BOTH characters.
            // Keep the original window's temporary mask and the tray controls.
            if(!EnsureMask(now))return;
            if(!hiddenForFullscreen){
                EndLaugh();
                if(besidePet && menu.Visible)menu.Close();
                hiddenForFullscreen=true;Disturb();runUntil=0;prevFrame=-1;
                if(sprite.Visible)sprite.Hide();
            }
            timer.Interval=125;return;
        }
        if(hiddenForFullscreen){
            hiddenForFullscreen=false;
            if(!motion.InputPaused(now))motion.Stop(now);
            idle.Reset(now);
        }
        Opacity(now);
        int height=Math.Max(44,Math.Min(720,(Math.Min(r.Height,r.Width)*zoom+50)/100));
        int width=Math.Max(1,(int)Math.Round(height*192.0/208));
        int center=r.x+r.Width/2;
        var pos=new Point(center-width/2,r.bottom-height);
        if(zoom>100){
            var bounds=monitor.WorkingArea;
            pos.X=Math.Max(bounds.Left,Math.Min(bounds.Right-width,pos.X));
            pos.Y=Math.Max(bounds.Top,Math.Min(bounds.Bottom-height,pos.Y));
        }
        if(frog && options.Touch && options.DoubleLaugh && !pressed && !editing && !menu.Visible && taps.TakeLaugh(now)){
            StartLaugh();now=Now;
        }
        SyncLaugh(now);
        bool action=motion.InputPaused(now);
        bool carrying=dragging && frog && !motion.MenuActive(now);
        if(wasBusy && !action)idle.Reset(now);
        wasBusy=action;
        if(action || carrying)runUntil=0;
        else if(prevFrame>=0 && height==prevHeight && center!=prevCenter && Math.Abs(center-prevCenter)<3*width) {
            dir=Math.Sign(center-prevCenter);runUntil=now+170;
        }
        prevCenter=center;
        Point mouse;
        int dx=0,dy=0;
        if(!action && !carrying && Native.GetCursorPos(out mouse)){
            dx=mouse.X-pos.X-(int)(width*(frog ? .529 : .36));
            dy=mouse.Y-pos.Y-(int)(height*(frog ? .269 : .49));
        }
        int f;
        if(carrying) {
            f=carry.Pose(dragPoint.X,dragPoint.Y,height,now);
        } else {
            bool ambient=frog && options.Ambient && !pressed && !action &&
                         now>=runUntil && !menu.Visible && !editing;
            bool wasActive=idle.Active;
            if(!ambient && wasActive)idle.Reset(now);
            int normal=ambient && idle.WakingOrSleeping ? 6 :
                motion.Frame(now,dx,dy,height,now<runUntil?dir:0);
            f=ambient?idle.Frame(now,desktop.Inactive(now),normal):normal;
            if(ambient && wasActive && !idle.Active && f==6)motion.Stop(now);
        }
        bool wantTop=(Native.GetWindowLong(host,-20)&8)!=0;
        bool initial=!sprite.Visible;
        if(initial)fadeUp=now;
        byte displayAlpha=(byte)Math.Max(1,Math.Round(alpha*Ease(now-fadeUp)));
        timer.Interval=action || pressed || motion.Turning || now-fadeUp<220 ? 16 : 40;
        if(initial || top!=wantTop) {
            top=wantTop;sprite.TopMost=wantTop;
        }
        // Prepare a fully drawn surface before clipping the host. Failures leave
        // the ASUS character available instead of a blank replacement.
        if(initial || f!=prevFrame || height!=prevHeight || displayAlpha!=priorAlpha) {
            frames.Draw(sprite.Handle,pos,height,f,displayAlpha);
            prevFrame=f;prevHeight=height;priorAlpha=displayAlpha;
        } else if(drawn!=pos) {
            Native.SetWindowPos(sprite.Handle,IntPtr.Zero,pos.X,pos.Y,0,0,0x15);
        }
        drawn=pos;
        if(initial){
            sprite.Show();
            Native.SetWindowPos(sprite.Handle,wantTop?Native.TopMost:Native.NotTopMost,pos.X,pos.Y,width,height,0x10);
        }
        EnsureMask(now);
    }
    internal void Quit(){
        if(closing)return;
        closing=true;
        timer.Stop();
        ClearDisplay();
        tray.Visible=false;
        ExitThread();
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            closing=true;timer.Stop();ClearDisplay();
            sprite.Dispose();frames.Dispose();laughSound.Dispose();tray.Dispose();
            if(dragonIcon!=null)dragonIcon.Dispose();
            frogIcon.Dispose();menu.Dispose();timer.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal static class Entry {
    [STAThread] static int Main(string[] args){
        try {Native.SetProcessDpiAwarenessContext((IntPtr)(-4));}catch(EntryPointNotFoundException){Native.SetProcessDPIAware();}
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        bool login=Array.IndexOf(args,"--login")>=0;
        if(Array.IndexOf(args,"--restore")>=0)return Startup.Reset()?0:1;
        if(Array.IndexOf(args,"--stop")>=0){Startup.Signal(Startup.StopName);return 0;}
        try {
            if(Array.IndexOf(args,"--naiwa")>=0)Startup.Frog=true;
            else if(Array.IndexOf(args,"--doulong")>=0 &&
                    typeof(Entry).Assembly.GetManifestResourceInfo("atlas.png")!=null)Startup.Frog=false;
        }catch(Exception e){MessageBox.Show(e.Message,"天选姬换装");return 1;}
        if(Array.IndexOf(args,"--enable-login")>=0){
            try {Startup.Set(true);}catch(Exception e){MessageBox.Show(e.Message,"天选姬换装");return 1;}
        }
        using(var gate=new Mutex(false,Startup.LockName)){
            bool own;
            try {own=gate.WaitOne(0);}catch(AbandonedMutexException){own=true;}
            if(!own){if(!login)Startup.Signal(Startup.ShowName);return 0;}
            try {
                using(var stop=new EventWaitHandle(false,EventResetMode.AutoReset,Startup.StopName))
                using(var bring=new EventWaitHandle(false,EventResetMode.AutoReset,Startup.ShowName)){
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    using(var app=new Companion(stop,bring)){
                        Application.Run(app);
                    }
                }
                return 0;
            }catch(Exception e){
                uint id;IntPtr h=Native.Find(out id);Native.Restore(h,id);
                MessageBox.Show("换装已停止。"+e.Message,"天选姬换装",MessageBoxButtons.OK,MessageBoxIcon.Information);
                return 1;
            }finally{gate.ReleaseMutex();}
        }
    }
}
