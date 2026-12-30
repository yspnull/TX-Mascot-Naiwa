using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Windows.Forms;

internal sealed class DesktopState {
    [StructLayout(LayoutKind.Sequential)] struct LastInput {
        internal uint size,time;
    }
    [DllImport("user32")] static extern bool GetLastInputInfo(ref LastInput input);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern IntPtr GetShellWindow();
    [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h,uint flag);
    [DllImport("user32")] static extern bool GetClientRect(IntPtr h,out Native.R rect);
    [DllImport("user32")] static extern bool ClientToScreen(IntPtr h,ref Point client);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int size);
    IntPtr fullWindow;
    readonly Func<IntPtr> foreground;
    internal DesktopState():this(GetForegroundWindow){}
    internal DesktopState(Func<IntPtr> readForeground){foreground=readForeground;}
    Rectangle checkedMonitor;
    long nextCheck,readAt,elapsed;

    // Read only elapsed idle time in this session. TickCount wraps every 49.7 days.
    internal long Inactive(long now){
        if(now>=readAt){
            var li=new LastInput {size=(uint)Marshal.SizeOf(typeof(LastInput))};
            elapsed=GetLastInputInfo(ref li)?unchecked((uint)Environment.TickCount-li.time):0;
            readAt=now+160;
        }
        return elapsed;
    }
    internal static bool Covers(Rectangle screen,Rectangle content){
        return screen.Width>0 && screen.Height>0 &&
            content.Left<=screen.Left+2 && content.Top<=screen.Top+2 &&
            content.Right>=screen.Right-2 && content.Bottom>=screen.Bottom-2;
    }
    static bool Fills(IntPtr h,Rectangle screen){
        if(h==IntPtr.Zero || !Native.IsWindowVisible(h) || Native.IsIconic(h) ||
           h==GetShellWindow() || Native.Cloaked(h))return false;
        Native.R client;
        if(!GetClientRect(h,out client))return false;
        Point origin=Point.Empty;
        if(!ClientToScreen(h,ref origin) ||
           !Covers(screen,new Rectangle(origin.X,origin.Y,client.Width,client.Height)))return false;
        var name=new StringBuilder(128);
        if(GetClassName(h,name,name.Capacity)==0)return false;
        switch(name.ToString()){
            case "Progman":case "WorkerW":case "Shell_TrayWnd":
            case "Shell_SecondaryTrayWnd":case "SHELLDLL_DefView":
            case "#32768":return false;
        }
        return true;
    }
    internal void Reset(){nextCheck=0;fullWindow=IntPtr.Zero;}
    internal bool HideForFullscreen(long now,Rectangle display,IntPtr host,IntPtr sprite) {
        if(display!=checkedMonitor){Reset();checkedMonitor=display;}
        if(now<nextCheck)return fullWindow!=IntPtr.Zero;
        nextCheck=now+220;
        IntPtr front=foreground();
        IntPtr owner=GetAncestor(front,2);
        if(owner!=IntPtr.Zero)front=owner;
        if(front!=host && front!=sprite && Fills(front,display))fullWindow=front;
        else if(fullWindow!=IntPtr.Zero) {
            // Keep the pet hidden as long as the game still fills its display
            // when the user clicks a window on a different monitor.
            bool sameDisplay=front!=IntPtr.Zero && front!=sprite && front!=host &&
                Screen.FromHandle(front).Bounds==display;
            if(sameDisplay || !Fills(fullWindow,display))fullWindow=IntPtr.Zero;
        }
        return fullWindow!=IntPtr.Zero;
    }
}
