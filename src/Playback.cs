using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Windows.Forms;

internal sealed class Playback
{
    static readonly int[] Rows = { 3, 4, 6, 7, 8, 5 };
    readonly string path;
    readonly bool hasDragon, hasSound;
    Settings current = new Settings();
    public int Milliseconds(int row) { return row >= 3 && row <= 8 ? current.Ms[row] : 0; }
    public int Count(int row) { return row >= 3 && row <= 8 ? current.Times[row] : 1; }
    public bool Ambient { get { return current.Ambient; } }
    public bool Touch { get { return current.Touch; } }
    public bool HideFullscreen { get { return current.HideFullscreen; } }
    public int LaughVolume { get { return current.LaughVolume; } }
    public int LaughCount { get { return current.LaughCount; } }
    // Preserve the user's choice while Touch is off. A double tap needs both flags.
    public bool DoubleLaugh { get { return current.DoubleLaugh; } }

    sealed class Settings {
        internal int[] Ms = new int[9], Times = new int[9];
        internal bool Ambient = true, Touch = true, HideFullscreen = true;
        internal int LaughVolume = 45, LaughCount = 1;
        internal bool DoubleLaugh = true;
        internal Settings() {
            foreach (int r in Rows) { Ms[r] = Motion.MenuDuration(r); Times[r] = 1; }
        }
        internal void Parse(string line) {
            string[] pair = line.Split('=');
            if (pair.Length != 2) return;
            string key = pair[0].Trim(), value = pair[1].Trim();
            int row, ms, times;
            if (int.TryParse(key, out row) && row >= 3 && row <= 8) {
                string[] fields = value.Split(',');
                if (fields.Length == 2 && int.TryParse(fields[0], out ms) &&
                    ms >= 800 && ms <= 30000 && ms % 10 == 0 &&
                    int.TryParse(fields[1], out times) && times >= 0 && times <= 99) {
                    Ms[row] = ms;
                    Times[row] = times;
                }
                return;
            }
            int number;
            if (key == "LaughVolume" || key == "LaughCount") {
                if (!int.TryParse(value, out number) || number < 0) return;
                if (key == "LaughVolume" && number <= 100) LaughVolume = number;
                if (key == "LaughCount" && number <= 99) LaughCount = number;
                return;
            }
            bool on;
            if (!bool.TryParse(value, out on)) return;
            if (key == "Ambient") Ambient = on;
            if (key == "Touch") Touch = on;
            if (key == "HideFullscreen") HideFullscreen = on;
            if (key == "DoubleLaugh") DoubleLaugh = on;
        }
        internal void Write(TextWriter output) {
            foreach (int row in Rows)
                output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0}={1},{2}",
                    row, Ms[row], Times[row]));
            output.WriteLine("Ambient=" + Ambient);
            output.WriteLine("Touch=" + Touch);
            output.WriteLine("HideFullscreen=" + HideFullscreen);
            output.WriteLine("LaughVolume=" + LaughVolume.ToString(CultureInfo.InvariantCulture));
            output.WriteLine("LaughCount=" + LaughCount.ToString(CultureInfo.InvariantCulture));
            output.WriteLine("DoubleLaugh=" + DoubleLaugh);
        }
    }

    public Playback(string path, bool hasDragon=false, bool hasSound=false) {
        this.path = path;
        this.hasDragon = hasDragon;
        this.hasSound = hasSound;
        try {
            if (!File.Exists(path) || new FileInfo(path).Length > 16384) return;
            foreach (string line in File.ReadAllLines(path)) current.Parse(line);
        } catch (IOException) {} catch (UnauthorizedAccessException) {} catch (SecurityException) {}
          catch (ArgumentException) {} catch (NotSupportedException) {}
    }
    void Save(Settings next) {
        string file = Path.GetFullPath(path), dir = Path.GetDirectoryName(file);
        Directory.CreateDirectory(dir);
        string temp = Path.Combine(dir, Path.GetRandomFileName());
        bool created = false;
        try {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                created = true;
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) {
                    next.Write(writer);
                    writer.Flush();
                    stream.Flush(true);
                }
            }
            if (File.Exists(file)) File.Replace(temp, file, null);
            else File.Move(temp, file);
            created = false;
            current = next;
        } finally {
            if (created) {
                try { File.Delete(temp); }
                catch (IOException) {} catch (UnauthorizedAccessException) {} catch (SecurityException) {}
            }
        }
    }
    public bool Edit(bool frog, Rectangle pet) {
        if (pet.Width <= 0 || pet.Height <= 0) pet = new Rectangle(Cursor.Position, new Size(1, 1));
        using (var dialog = new Editor(this, frog, pet, Screen.FromRectangle(pet).WorkingArea, Dpi(pet)))
            return dialog.ShowDialog() == DialogResult.OK;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern IntPtr MonitorFromRect(ref NativeRect rect, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    static float Dpi(Rectangle pet) {
        try {
            uint x, y;
            var bounds = new NativeRect { Left = pet.Left, Top = pet.Top, Right = pet.Right, Bottom = pet.Bottom };
            if (GetDpiForMonitor(MonitorFromRect(ref bounds, 2), 0, out x, out y) == 0 && x > 0)
                return x / 96f;
        } catch (DllNotFoundException) {} catch (EntryPointNotFoundException) {}
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
    }

    sealed class Editor : Form {
        readonly Playback owner;
        readonly NumericUpDown[] seconds = new NumericUpDown[9], times = new NumericUpDown[9];
        readonly CheckBox[] loop = new CheckBox[9];
        readonly CheckBox ambient, touch, hide, doubleLaugh, laughLoop;
        readonly NumericUpDown laughVolume, laughCount;
        readonly Font normal, bold, small;
        readonly float scale;
        readonly Panel body = new Panel();
        static readonly Color Ink = Color.FromArgb(31, 47, 59), Muted = Color.FromArgb(76, 96, 109);
        static readonly Color Tint = Color.FromArgb(239, 246, 246), Teal = Color.FromArgb(0, 111, 103);
        int Px(int n) { return (int)Math.Round(n * scale); }
        Rectangle Box(int x, int y, int w, int h) { return new Rectangle(Px(x), Px(y), Px(w), Px(h)); }
        void LabelAt(string text, int x, int y, int w, int h, Font font, Color color) {
            body.Controls.Add(new Label { Text = text, Font = font, ForeColor = color,
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
                Bounds = Box(x, y, w, h), AutoSize = false, UseMnemonic = false });
        }
        NumericUpDown Number(string name, int x, int y, int w, bool duration) {
            var n = new NumericUpDown { AccessibleName = name, Bounds = Box(x, y, w, 27),
                DecimalPlaces = duration ? 2 : 0, Minimum = duration ? .80m : 1m,
                Maximum = duration ? 30m : 99m, Increment = duration ? .10m : 1m,
                TextAlign = HorizontalAlignment.Center };
            n.Enter += delegate { n.Select(0, n.Text.Length); };
            body.Controls.Add(n);
            return n;
        }
        CheckBox Option(string label, int y) {
            var c = new CheckBox { Bounds = Box(20, y, 408, 27), Text = label,
                FlatStyle = FlatStyle.System, AutoSize = false };
            body.Controls.Add(c);
            return c;
        }
        Button ActionButton(Control parent, string text, int x, int width) {
            var b = new Button { Text = text, Bounds = Box(x, 12, width, 33),
                FlatStyle = FlatStyle.Flat, BackColor = Color.White };
            b.FlatAppearance.BorderColor = Color.FromArgb(189, 205, 208);
            parent.Controls.Add(b);
            return b;
        }
        internal Editor(Playback owner, bool frog, Rectangle pet, Rectangle work, float dpi) {
            this.owner = owner;
            frog = frog || !owner.hasDragon;
            // Leave room for both native scrollbars, even on a portrait display.
            scale = Math.Min(dpi, Math.Max(1f, (work.Width - 50) / 448f));
            normal = new Font("Microsoft YaHei UI", 13.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            bold = new Font("Microsoft YaHei UI", 14f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            small = new Font("Microsoft YaHei UI", 12.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            AutoScaleMode = AutoScaleMode.None;
            Font = normal;
            Text = owner.hasDragon ? "动作设置 · 奶蛙和豆龙" : "动作设置 · 奶蛙";
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ShowIcon = MinimizeBox = MaximizeBox = false;
            BackColor = Color.White;
            ForeColor = Ink;
            SuspendLayout();
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var footer = new Panel { Dock = DockStyle.Bottom, Height = Px(57), BackColor = Tint };
            Controls.Add(scroll);
            Controls.Add(footer);
            body.Size = new Size(Px(448), Px(558));
            scroll.Controls.Add(body);
            LabelAt(owner.hasDragon ? "奶蛙和豆龙的通用动作" : "奶蛙的互动动作", 20, 9, 410, 26, bold, Ink);
            LabelAt("每轮 0.80 至 30.00 秒，可播放 1 至 99 轮或一直循环。", 20, 35, 412, 22, small, Muted);
            LabelAt("动作", 20, 63, 90, 24, small, Muted);
            LabelAt("每轮（秒）", 128, 63, 100, 24, small, Muted);
            LabelAt("轮数", 266, 63, 64, 24, small, Muted);
            LabelAt("一直循环", 355, 63, 80, 24, small, Muted);
            string[] names = { frog ? "挥挥手" : "挥挥爪", "跳一跳", "抬头看看", "认真工作",
                "检查一下", frog ? "坐下休息" : "趴下休息" };
            for (int i = 0; i < Rows.Length; ++i) {
                int r = Rows[i], y = 92 + i * 34;
                LabelAt(names[i], 20, y, 92, 25, normal, Ink);
                seconds[r] = Number(names[i] + "每轮秒数", 109, y, 109, true);
                times[r] = Number(names[i] + "轮数", 241, y, 82, false);
                loop[r] = new CheckBox { AccessibleName = names[i] + "一直循环",
                    CheckAlign = ContentAlignment.MiddleCenter, Bounds = Box(350, y, 66, 25) };
                loop[r].CheckedChanged += delegate { times[r].Enabled = !loop[r].Checked; };
                body.Controls.Add(loop[r]);
            }
            LabelAt("右键点击桌宠，选择「停止动作」可随时结束播放。", 20, 298, 410, 23, small, Teal);
            hide = Option("桌宠所在屏幕全屏时自动隐藏", 322);
            body.Controls.Add(new Panel { BackColor = Tint, Bounds = Box(20, 357, 408, 2) });
            LabelAt(owner.hasDragon ? "奶蛙专属  ·  雷霆捧腹大笑" : "雷霆捧腹大笑", 20, 366, 408, 26, bold, Ink);
            LabelAt(owner.hasSound ? "动作跟随录音节奏，音量设为 0 即可静音。" :
                "当前静音。将原版笑声.wav 放到程序旁，退出并重新启动。", 20, 392, 408, 22, small, Muted);
            LabelAt("音量（%）", 20, 422, 80, 25, normal, Ink);
            laughVolume = Number("大笑音量百分比", 100, 422, 80, false);
            laughVolume.Minimum = 0;
            laughVolume.Maximum = 100;
            laughVolume.Enabled = owner.hasSound;
            LabelAt("轮数", 196, 422, 44, 25, normal, Ink);
            laughCount = Number("大笑轮数", 241, 422, 82, false);
            laughLoop = Option("一直循环", 421);
            laughLoop.Bounds = Box(340, 421, 98, 27);
            laughLoop.AccessibleName = "大笑一直循环";
            laughLoop.CheckedChanged += delegate { laughCount.Enabled = !laughLoop.Checked; };
            touch = Option("分区点击和连点反应（关闭后单击跳一下）", 459);
            doubleLaugh = Option("双击肚皮大笑（关闭分区点击后停用）", 489);
            doubleLaugh.Bounds = Box(41, 489, 387, 27);
            touch.CheckedChanged += delegate { doubleLaugh.Enabled = touch.Checked; };
            ambient = Option("空闲时自动发呆、打瞌睡", 519);
            var reset = ActionButton(footer, "恢复默认", 20, 97);
            var cancel = ActionButton(footer, "取消", 248, 84);
            var save = ActionButton(footer, "保存", 344, 84);
            save.BackColor = save.FlatAppearance.BorderColor = Teal;
            save.ForeColor = Color.White;
            reset.Click += delegate { Populate(new Settings()); };
            cancel.DialogResult = DialogResult.Cancel;
            cancel.CausesValidation = false;
            save.Click += delegate { Commit(); };
            AcceptButton = save;
            CancelButton = cancel;
            Populate(owner.current);
            // Query the real non-client dimensions on the pet's monitor.
            Location = work.Location;
            int fullHeight = body.Height + footer.Height;
            ClientSize = new Size(body.Width, fullHeight);
            // A hidden form's CreateControl() may defer creating its native window.
            var window = Handle;
            int extraH = Height - ClientSize.Height, extraW = Width - ClientSize.Width;
            int h = Math.Min(fullHeight, work.Height - extraH - Px(12));
            int w = body.Width + (h < fullHeight ? Math.Max(SystemInformation.VerticalScrollBarWidth, Px(19)) : 0);
            ClientSize = new Size(Math.Min(w, work.Width - extraW), Math.Max(Px(95), h));
            int gap = Px(10), x = pet.Right + gap, y0 = pet.Top + (pet.Height - Height) / 2;
            if (x + Width > work.Right) x = pet.Left - gap - Width;
            if (x < work.Left) {
                x = pet.Left + (pet.Width - Width) / 2;
                if (pet.Top - work.Top >= Height + gap) y0 = pet.Top - gap - Height;
                else if (work.Bottom - pet.Bottom >= Height + gap) y0 = pet.Bottom + gap;
            }
            Location = new Point(Math.Max(work.Left, Math.Min(x, work.Right - Width)),
                Math.Max(work.Top, Math.Min(y0, work.Bottom - Height)));
            ResumeLayout(true);
        }
        void Populate(Settings data) {
            foreach (int row in Rows) {
                seconds[row].Value = data.Ms[row] / 1000m;
                times[row].Value = Math.Max(1, data.Times[row]);
                loop[row].Checked = data.Times[row] == 0;
            }
            ambient.Checked = data.Ambient;
            touch.Checked = data.Touch;
            hide.Checked = data.HideFullscreen;
            laughVolume.Value = data.LaughVolume;
            laughCount.Value = Math.Max(1, data.LaughCount);
            laughLoop.Checked = data.LaughCount == 0;
            doubleLaugh.Checked = data.DoubleLaugh;
            doubleLaugh.Enabled = touch.Checked;
        }
        void Commit() {
            var next = new Settings { Ambient = ambient.Checked, Touch = touch.Checked,
                HideFullscreen = hide.Checked, LaughVolume = (int)laughVolume.Value,
                LaughCount = laughLoop.Checked ? 0 : (int)laughCount.Value,
                DoubleLaugh = doubleLaugh.Checked };
            foreach (int row in Rows) {
                next.Ms[row] = (int)(Math.Round(seconds[row].Value, 2) * 1000m);
                next.Times[row] = loop[row].Checked ? 0 : (int)times[row].Value;
            }
            try { owner.Save(next); }
            catch (Exception error) {
                if (!(error is IOException || error is UnauthorizedAccessException ||
                    error is ArgumentException || error is SecurityException || error is NotSupportedException)) throw;
                MessageBox.Show(this, "保存失败，请检查设置文件是否可写。\r\n" + error.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
        }
        protected override void Dispose(bool disposing) {
            base.Dispose(disposing);
            if (disposing) { normal.Dispose(); bold.Dispose(); small.Dispose(); }
        }
    }
}
