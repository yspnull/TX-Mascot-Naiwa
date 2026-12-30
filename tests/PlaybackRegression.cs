// C# 5. Compile with Motion.cs and Playback.cs. No production app or user profile access.
using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal static class PlaybackRegression {
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static readonly int[] Ms = { 0, 0, 0, 1870, 1820, 3300, 2610, 2750, 2380 };
    static int checks;
    static void Check(bool ok, string rule) {
        ++checks;
        if (!ok) throw new Exception(rule);
    }
    static void Defaults(Playback p) {
        Check(p.Ambient && p.Touch && p.HideFullscreen, "default flags");
        Check(p.LaughVolume == 45 && p.LaughCount == 1 && p.DoubleLaugh, "default laugh settings");
        for (int row = 3; row <= 8; ++row)
            Check(p.Milliseconds(row) == Ms[row] && p.Count(row) == 1, "defaults " + row);
    }
    static T Get<T>(object src, string name) {
        return (T)src.GetType().GetField(name, Private).GetValue(src);
    }
    static Form Editor(Playback p, bool frog, Rectangle work, Rectangle pet, float dpi) {
        Type t = typeof(Playback).GetNestedType("Editor", BindingFlags.NonPublic);
        var f = (Form)Activator.CreateInstance(t, Private, null, new object[] { p, frog, pet, work, dpi }, null);
        var h = f.Handle;
        f.PerformLayout();
        return f;
    }
    static void Commit(Form f) {
        f.GetType().GetMethod("Commit", Private).Invoke(f, null);
        Check(f.DialogResult == DialogResult.OK, "commit");
    }
    static void CreateHandles(Control c) {
        var h = c.Handle;
        foreach (Control child in c.Controls) CreateHandles(child);
        c.PerformLayout();
    }
    static void Layout(Playback p, Rectangle work, float dpi, string file) {
        var pet = new Rectangle(work.Right - 210, work.Bottom - 240, 192, 208);
        using (var f = Editor(p, true, work, pet, dpi)) {
            var panel = Get<Panel>(f, "body");
            var footer = ((Button)f.AcceptButton).Parent;
            CreateHandles(f);
            Console.WriteLine("dpi={0} work={1} frame={2} body={3} footer={4}", dpi, work, f.Bounds, panel.Size, footer.Bounds);
            Check(work.Contains(f.Bounds), "work bounds");
            Check(!f.Bounds.IntersectsWith(pet), "adjacent");
            Check(footer.Top >= 64 && footer.Bottom == f.ClientSize.Height, "fixed footer");
            Check(panel.Parent.ClientSize.Width >= panel.Width, "no horizontal scrollbar");
            Check(panel.Height <= panel.Parent.ClientSize.Height || work.Height - f.Height <= dpi * 12 + 1,
                "scroll only when necessary");
            foreach (Control child in footer.Controls) Check(footer.ClientRectangle.Contains(child.Bounds), "button fits");
            foreach (Control child in panel.Controls) {
                Check(panel.ClientRectangle.Contains(child.Bounds), "control fits");
                if ((child is Label || child is CheckBox) && child.Text.Length != 0) {
                    Size textSize = TextRenderer.MeasureText(child.Text, child.Font, Size.Empty,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    int checkWidth = child is CheckBox ? (int)Math.Ceiling(20 * dpi) : 0;
                    Check(textSize.Width + checkWidth <= child.Width && textSize.Height <= child.Height,
                        "text fits " + child.Text);
                }
            }
            if (file != null) {
                using (var bitmap = new Bitmap(f.Width, f.Height)) {
                    f.DrawToBitmap(bitmap, new Rectangle(0, 0, f.Width, f.Height));
                    bitmap.Save(file);
                }
            }
        }
    }
    [STAThread] public static int Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid().ToString("N"));
        string file = Path.Combine(dir, "playback.txt");
        var p = new Playback(file,true,true);
        Defaults(p);
        Defaults(new Playback(null));
        Rectangle work = new Rectangle(0, 0, 1920, 1020), pet = new Rectangle(1520, 690, 192, 208);
        using (var f = Editor(new Playback(file), true, work, pet, 1f)) {
            Check(!Get<NumericUpDown>(f,"laughVolume").Enabled, "silent mode");
            Check(Get<NumericUpDown>(f,"laughCount").Enabled, "silent animation still enabled");
        }
        using (var f = Editor(p, true, work, pet, 1.5f)) {
            var loop = Get<CheckBox[]>(f, "loop");
            var seconds = Get<NumericUpDown[]>(f, "seconds");
            var times = Get<NumericUpDown[]>(f, "times");
            for (int row = 3; row <= 8; ++row) {
                Check(seconds[row].Value == Ms[row] / 1000m && times[row].Value == 1, "numeric defaults");
                seconds[row].Value = row == 3 ? .80m : row == 4 ? 30m : row + .12m;
                times[row].Value = row == 4 ? 99 : row;
            }
            loop[3].Checked = loop[5].Checked = true;
            Check(!times[3].Enabled && !times[5].Enabled && times[4].Enabled, "independent loop toggles");
            Get<CheckBox>(f,"hide").Checked = false;
            Get<CheckBox>(f,"ambient").Checked = false;
            var touch = Get<CheckBox>(f,"touch");
            var twice = Get<CheckBox>(f,"doubleLaugh");
            var volume = Get<NumericUpDown>(f,"laughVolume");
            var rounds = Get<NumericUpDown>(f,"laughCount");
            var forever = Get<CheckBox>(f,"laughLoop");
            Check(twice.Checked && twice.Enabled && volume.Value == 45 && rounds.Value == 1, "frog defaults");
            Check(volume.Minimum == 0 && volume.Maximum == 100 && volume.DecimalPlaces == 0, "volume limits");
            Check(rounds.Minimum == 1 && rounds.Maximum == 99 && rounds.DecimalPlaces == 0, "laugh limits");
            volume.Value = 0;
            rounds.Value = 12;
            forever.Checked = true;
            Check(!rounds.Enabled && times[4].Enabled && volume.Enabled, "independent laugh loop");
            forever.Checked = false;
            Check(rounds.Enabled && rounds.Value == 12, "retain rounds while editing");
            forever.Checked = true;
            touch.Checked = false;
            Check(!twice.Enabled && twice.Checked && volume.Enabled && forever.Enabled, "gesture disabled, manual available");
            touch.Checked = true;
            Check(twice.Enabled && twice.Checked, "restore double tap when touch returns");
            touch.Checked = false;
            Check(!File.Exists(file), "no autosave");
            Defaults(p);
            Commit(f);
        }
        Check(p.Milliseconds(3) == 800 && p.Count(3) == 0 && !p.HideFullscreen, "live update");
        var read = new Playback(file);
        Check(!read.Ambient && !read.Touch && !read.HideFullscreen, "all flags persisted");
        Check(read.LaughCount == 0 && read.LaughVolume == 0 && read.DoubleLaugh, "mute and loop persisted");
        Check(read.Milliseconds(4) == 30000 && read.Count(4) == 99, "upper limit");
        Check(read.Milliseconds(3) == 800 && read.Count(3) == 0 && read.Count(5) == 0, "lower limit and loop");
        for (int row = 5; row <= 8; ++row)
            Check(read.Milliseconds(row) == row * 1000 + 120, "independent round trip");
        using (var f = Editor(read, false, work, pet, 1)) {
            Check(Get<NumericUpDown[]>(f, "seconds")[4].Value == 30m, "shared between characters");
            Check(!Get<CheckBox>(f,"doubleLaugh").Enabled && Get<CheckBox>(f,"doubleLaugh").Checked, "saved touch gate");
            Check(Get<CheckBox>(f,"laughLoop").Checked && !Get<NumericUpDown>(f,"laughCount").Enabled, "saved infinite loop");
            Get<NumericUpDown>(f,"laughVolume").Value = 77;
            Get<CheckBox>(f,"laughLoop").Checked = false;
            Get<CheckBox>(f,"hide").Checked = true;
            f.DialogResult = DialogResult.Cancel;
        }
        Check(!read.HideFullscreen && !new Playback(file).HideFullscreen, "cancel");
        Check(read.LaughCount == 0 && new Playback(file).LaughVolume == 0, "cancel laugh changes");
        using (var f = Editor(read, false, work, pet, 1)) {
            Get<NumericUpDown[]>(f, "times")[6].Value = 25;
            Commit(f);
        }
        Check(read.LaughCount == 0 && read.LaughVolume == 0 && read.DoubleLaugh, "dragon save preserves frog settings");
        using (var f = Editor(read, true, work, pet, 1.5f)) {
            Get<CheckBox>(f,"touch").Checked = true;
            Get<CheckBox>(f,"doubleLaugh").Checked = false;
            Get<CheckBox>(f,"laughLoop").Checked = false;
            Get<NumericUpDown>(f,"laughVolume").Value = 100;
            Get<NumericUpDown>(f,"laughCount").Value = 99;
            Commit(f);
        }
        var upper = new Playback(file);
        Check(upper.Touch && !upper.DoubleLaugh && upper.LaughCount == 99 && upper.LaughVolume == 100, "laugh upper limits");
        Check(upper.Count(6) == 25 && upper.Count(3) == 0, "preserve common settings");
        using (var f = Editor(read, false, work, pet, 1)) {
            var def = typeof(Playback).GetNestedType("Settings", BindingFlags.NonPublic);
            f.GetType().GetMethod("Populate", Private).Invoke(f, new[] { Activator.CreateInstance(def, true) });
            Check(!read.HideFullscreen, "reset is staged");
            Check(read.LaughVolume == 100 && Get<NumericUpDown>(f,"laughVolume").Value == 45, "staged laugh default");
            Check(Get<CheckBox>(f,"doubleLaugh").Checked && Get<CheckBox>(f,"doubleLaugh").Enabled, "restore gesture");
            Commit(f);
        }
        Defaults(read);
        Defaults(new Playback(file));
        Check(Directory.GetFiles(dir).Length == 1, "atomic replace");
        bool rejected = false;
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read)) {
            try {
                typeof(Playback).GetMethod("Save", Private).Invoke(read, new[] { Get<object>(p, "current") });
            } catch (TargetInvocationException e) {
                if (!(e.InnerException is IOException || e.InnerException is UnauthorizedAccessException)) throw;
                rejected = true;
            }
        }
        Check(rejected && Directory.GetFiles(dir).Length == 1, "failed replace left no temporary file");
        Defaults(read);
        Defaults(new Playback(file));
        File.WriteAllText(file, "3=799,0\n4=30001,10\n5=3000,-1\n6=900,100\n7=xyz,0\n8=800,3\nAmbient=false\nTouch=x\nHideFullscreen=True\n");
        var broken = new Playback(file);
        for (int r = 3; r < 8; ++r) Check(broken.Milliseconds(r) == Ms[r] && broken.Count(r) == 1, "bad row");
        Check(broken.Count(8) == 3 && !broken.Ambient && broken.Touch && broken.HideFullscreen, "valid rows survive");
        Check(broken.LaughCount == 1 && broken.LaughVolume == 45 && broken.DoubleLaugh, "pre-laughter file defaults");
        File.WriteAllText(file, "3=2200,7\nTouch=False\nAmbient=True\nHideFullscreen=False\n");
        var old = new Playback(file);
        using (var f = Editor(old, true, work, pet, 1)) {
            Check(!Get<CheckBox>(f,"doubleLaugh").Enabled, "old touch disabled");
            Commit(f);
        }
        var upgraded = new Playback(file);
        Check(!upgraded.Touch && !upgraded.HideFullscreen && upgraded.Milliseconds(3) == 2200 && upgraded.Count(3) == 7,
            "old settings survive save");
        Check(upgraded.DoubleLaugh && upgraded.LaughVolume == 45 && upgraded.LaughCount == 1, "old settings upgraded");
        foreach (string bad in new[] { "-1", "101", "43.5", "", "999999999999999", "x" }) {
            File.WriteAllText(file, "LaughVolume=" + bad + "\nLaughCount=" + bad + "\nDoubleLaugh=x\n");
            Defaults(new Playback(file));
        }
        File.WriteAllText(file, "LaughVolume=16\nLaughCount=100\nDoubleLaugh=False\n");
        var partial = new Playback(file);
        Check(partial.LaughVolume == 16 && partial.LaughCount == 1 && !partial.DoubleLaugh, "recover bad laugh count only");
        File.Delete(file);
        Directory.Delete(dir);
        bool render = Array.IndexOf(args, "render") >= 0;
        Layout(p, new Rectangle(0, 0, 1280, 680), 1f, render ? "100.png" : null);
        Layout(p, new Rectangle(0, -768, 1366, 728), 1.25f, null);
        Layout(p, new Rectangle(-1920, -380, 1920, 1000), 1.5f, render ? "150.png" : null);
        Layout(p, new Rectangle(-2560, 0, 2560, 1392), 1.75f, null);
        Layout(p, new Rectangle(0, 0, 2560, 1392), 2f, render ? "200.png" : null);
        Layout(p, new Rectangle(50, 0, 1280, 672), 2f, render ? "scroll.png" : null);
        Console.WriteLine("Playback PASS checks={0}", checks);
        return 0;
    }
}
