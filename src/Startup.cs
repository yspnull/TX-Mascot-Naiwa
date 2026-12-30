using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;

internal static class Startup
{
    internal const string StopName=@"Local\DoulongTX.Stop.7DE03B6B";
    internal const string ShowName=@"Local\DoulongTX.Show.7DE03B6B";
    internal const string LockName=@"Local\DoulongTX.Live.7DE03B6B";
    internal static readonly string Installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\DoulongTX\DoulongTX.exe");
    // Keep v1.5's install location and existing shortcut. A new installation
    // gets the new name without registering a second copy at login.
    internal static string Link {
        get {
            string folder=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            string legacy=Path.Combine(folder,"豆龙 · 天选姬换装.lnk");
            return File.Exists(legacy) ? legacy : Path.Combine(folder,"奶蛙 · 天选姬换装.lnk");
        }
    }
    static readonly string Skin = Path.Combine(Path.GetDirectoryName(Installed),"character.txt");
    internal static bool Frog {
        get {
            try {return !File.Exists(Skin) || File.ReadAllText(Skin).Trim()!="doulong";}
            catch(IOException){return true;}catch(UnauthorizedAccessException){return true;}
        }
        set {
            Directory.CreateDirectory(Path.GetDirectoryName(Installed));
            File.WriteAllText(Skin,value?"naiwa":"doulong");
        }
    }
    internal static bool Enabled {get {return File.Exists(Link);} }
    internal static void Set(bool on) {
        string link=Link;
        if(!File.Exists(link) && !on)return;
        if(on && !File.Exists(Installed))throw new IOException("请先将 DoulongTX.exe 安装到 "+Path.GetDirectoryName(Installed)+"。");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        try {
            dynamic obj=shell.CreateShortcut(link);
            try {
                if(File.Exists(link)) {
                    if(!string.Equals((string)obj.TargetPath,Installed,StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals((string)obj.Arguments,"--login",StringComparison.Ordinal))
                        throw new IOException("启动目录中存在同名的其他快捷方式，已保留原文件。");
                    if(!on)File.Delete(link);
                } else if(on) {
                    obj.TargetPath=Installed;
                    obj.Arguments="--login";
                    obj.WorkingDirectory=Path.GetDirectoryName(Installed);
                    obj.Description="登录后自动换装，右击桌宠可恢复天选姬。";
                    obj.IconLocation=Installed+",0";
                    obj.Save();
                }
            } finally {Marshal.FinalReleaseComObject(obj);}
        } finally {Marshal.FinalReleaseComObject(shell);}
    }
    internal static bool Signal(string name) {
        EventWaitHandle ev;
        if(!EventWaitHandle.TryOpenExisting(name,out ev))return false;
        using(ev) return ev.Set();
    }
    internal static bool Reset() {
        string error=null;
        try { Set(false); } catch(Exception e){error=e.Message;}
        Signal(StopName);
        using(var gate=new Mutex(false,LockName)) {
            bool got=false;
            try {
                try {got=gate.WaitOne(4500);}catch(AbandonedMutexException){got=true;}
                if(!got) throw new TimeoutException("换装窗口仍在关闭，请稍后重试。");
                uint pid;IntPtr h=Native.Find(out pid);
                if(!Native.Restore(h,pid)) throw new InvalidOperationException("请从华硕托盘菜单重启天选姬。");
            }catch(Exception ex){error=ex.Message;}
            finally {if(got)gate.ReleaseMutex();}
        }
        if(error!=null) MessageBox.Show(error,"天选姬换装 · 恢复提示",MessageBoxButtons.OK,MessageBoxIcon.Information);
        return error==null;
    }
}
internal static class RestoreEntry
{
    [STAThread] static int Main(){ return Startup.Reset()?0:1; }
}
