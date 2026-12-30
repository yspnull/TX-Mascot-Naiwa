using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Drawing;

internal static class Native
{
    internal static readonly string AsusPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"ASUS\TX Mascot\TX Mascot.exe");
    const string Tag = "DoulongTX.Clip.v1.3D8AE7";
    internal static readonly IntPtr TopMost = new IntPtr(-1), NotTopMost = new IntPtr(-2);
    [StructLayout(LayoutKind.Sequential)] internal struct R {
        public int x,y,right,bottom;
        public int Width { get {return right-x;} }
        public int Height { get {return bottom-y;} }
    }
    [StructLayout(LayoutKind.Sequential, Pack=1)] internal struct Blend {
        public byte op,flags,alpha,format;
    }
    internal delegate bool WindowEnum(IntPtr h, IntPtr p);
    [DllImport("user32")] static extern bool EnumWindows(WindowEnum f, IntPtr p);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
    [DllImport("user32")] internal static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
    [DllImport("user32")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] internal static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] internal static extern bool GetWindowRect(IntPtr h,out R rect);
    [DllImport("user32")] internal static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32")] internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int hgt,uint flags);
    [DllImport("user32")] internal static extern bool GetCursorPos(out Point p);
    [DllImport("user32")] static extern int GetWindowRgn(IntPtr h, IntPtr region);
    [DllImport("user32")] static extern int SetWindowRgn(IntPtr h, IntPtr region,bool redraw);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool SetProp(IntPtr h,string k,IntPtr v);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h,string k);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h,string k);
    [DllImport("gdi32")] static extern IntPtr CreateRectRgn(int x,int y,int right,int bottom);
    [DllImport("gdi32")] internal static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32")] internal static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32")] internal static extern bool DeleteDC(IntPtr h);
    [DllImport("gdi32")] internal static extern IntPtr SelectObject(IntPtr h,IntPtr obj);
    [DllImport("user32",SetLastError=true)] internal static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dest, ref Point pos, ref Size size,IntPtr src,ref Point start,uint key,ref Blend blend,uint flags);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h,int a,out int v,int size);
    [DllImport("user32")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr c);
    [DllImport("user32")] internal static extern bool SetProcessDPIAware();
    [DllImport("user32")] internal static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
    internal static bool Same(IntPtr h,uint id) {
        uint other; return h!=IntPtr.Zero && GetWindowThreadProcessId(h,out other)!=0 && other==id;
    }
    internal static bool Cloaked(IntPtr h) {
        int val; return DwmGetWindowAttribute(h,14,out val,4)==0 && val!=0;
    }
    internal static IntPtr Find(out uint pid) {
        IntPtr result=IntPtr.Zero;
        uint target=0;
        // Never act on an arbitrary window with a similar caption. Require the installed
        // vendor executable, our logon session, and the exact mascot window.
        int session;
        using(var mine=Process.GetCurrentProcess()) session=mine.SessionId;
        foreach(var proc in Process.GetProcessesByName("TX Mascot")) using(proc) {
            if(result!=IntPtr.Zero) continue;
            try {
                if(proc.SessionId!=session || !String.Equals(proc.MainModule.FileName,AsusPath,StringComparison.OrdinalIgnoreCase)) continue;
                uint id=(uint)proc.Id;
                EnumWindows(delegate(IntPtr h,IntPtr _){
                    if(!Same(h,id)) return true;
                    var s=new StringBuilder(256);
                    GetWindowText(h,s,256);
                    if(s.ToString()!="ASUSMascot") return true;
                    GetClassName(h,s,256);
                    if(!s.ToString().StartsWith("HwndWrapper[TX Mascot.exe;",StringComparison.OrdinalIgnoreCase)) return true;
                    result=h;target=id;
                    return false;
                },IntPtr.Zero);
            } catch(InvalidOperationException){} catch(System.ComponentModel.Win32Exception){}
        }
        pid=target; return result;
    }
    internal static int RegionKind(IntPtr h) {
        IntPtr r=CreateRectRgn(0,0,1,1);
        if(r==IntPtr.Zero) return -1;
        try { return GetWindowRgn(h,r); } finally { DeleteObject(r); }
    }
    internal static bool Tagged(IntPtr h) { return GetProp(h,Tag)==(IntPtr)1; }
    // Clip only the original character. An existing non-default window region belongs
    // to the host, so in that case leave it alone. Windows owns a successful region.
    internal static bool Mask(IntPtr h,uint id) {
        if(!Same(h,id)) return false;
        int before=RegionKind(h);
        if(before==1 && Tagged(h)) return true;
        if(before!=0) return false;
        IntPtr r=CreateRectRgn(0,0,0,0);
        if(r==IntPtr.Zero) return false;
        if(!SetProp(h,Tag,(IntPtr)1) || SetWindowRgn(h,r,true)==0) {
            DeleteObject(r);RemoveProp(h,Tag);return false;
        }
        return true;
    }
    internal static bool Restore(IntPtr h,uint id) {
        if(!Same(h,id) || !Tagged(h)) return true;
        int kind=RegionKind(h);
        if(kind<0 || (kind==1 && SetWindowRgn(h,IntPtr.Zero,true)==0)) return false;
        RemoveProp(h,Tag);
        return true;
    }
}
