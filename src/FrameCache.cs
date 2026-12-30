using System;
using System.IO;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// All calls run on the form's UI thread. The cache owns one memory DC and
// independent top-down premultiplied BGRA bitmaps for UpdateLayeredWindow.
internal sealed class FrameCache : IDisposable
{
    const int CellW = 192, CellH = 208, Columns = 8, Rows = 11;
    const int Budget = 24 * 1024 * 1024;
    [StructLayout(LayoutKind.Sequential)]
    struct Header
    {
        public int bytes, width, height;
        public ushort planes, depth;
        public int compression, imageBytes, xppm, yppm, palette, important;
    }
    [DllImport("gdi32.dll", SetLastError = true)]
    static extern IntPtr CreateDIBSection(IntPtr dc, ref Header h, uint usage,
        out IntPtr bits, IntPtr section, uint offset);

    const int CellCount=Motion.LaughFirst+Motion.LaughFrames;
    readonly IntPtr[] frames = new IntPtr[CellCount];
    readonly long[] lastUse = new long[CellCount];
    bool naiwa=true;
    internal bool HasDragon { get { return atlas != null; } }
    internal Bitmap DragonThumbnail() { return HasDragon ? HeadTurn.Cell(atlas, 6) : null; }
    internal void SelectPet(bool frog) {
        frog = frog || !HasDragon;
        if(naiwa==frog)return;
        Clear();
        naiwa=frog;
    }
    Bitmap atlas;
    IntPtr dc;
    Size size;
    int capacity, count;
    long draws;

    static bool HasPoses(Bitmap sheet)
    {
        // The last cells of several rows are deliberately unused. Require a
        // visible sprite in every cell that can be selected by Motion.
        int[] used = { 7, 8, 8, 4, 5, 8, 6, 6, 6, 8, 8 };
        for (int row = 0; row < Rows; ++row)
            for (int col = 0; col < used[row]; ++col) {
                bool visible = false;
                for (int y = 8; y < CellH && !visible; y += 16)
                    for (int x = 8; x < CellW; x += 16)
                        if (sheet.GetPixel(col * CellW + x, row * CellH + y).A > 32) {
                            visible = true;
                            break;
                        }
                if (!visible) return false;
            }
        return true;
    }

    // Third-party sprites are an optional, local build input. A missing or
    // unusable sheet leaves the procedural pet available on a clean install.
    static Bitmap LoadAtlas()
    {
        Bitmap sheet = null;
        try
        {
            using (Stream source = typeof(FrameCache).Assembly.GetManifestResourceStream("atlas.png"))
            {
                if (source == null) return null;
                using (var decoded = new Bitmap(source))
                {
                    if (decoded.Width != CellW * Columns || decoded.Height != CellH * Rows)
                        return null;
                    // Decode once. Cropping a stream-backed Bitmap can decompress
                    // the PNG again on each previously unseen animation frame.
                    sheet = new Bitmap(decoded.Width, decoded.Height, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(sheet))
                    {
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.InterpolationMode = InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(decoded, new Rectangle(0, 0, sheet.Width, sheet.Height),
                                    0, 0, sheet.Width, sheet.Height, GraphicsUnit.Pixel);
                    }
                    if (HasPoses(sheet)) return sheet;
                }
            }
        }
        // GDI+ also reports some invalid image formats as OutOfMemoryException.
        catch (ArgumentException) {} catch (IOException) {}
        catch (ExternalException) {} catch (OutOfMemoryException) {}
        if (sheet != null) sheet.Dispose();
        return null;
    }

    public FrameCache()
    {
        try
        {
            atlas = LoadAtlas();
            dc = Native.CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) throw new InvalidOperationException("CreateCompatibleDC failed.");
        }
        catch { Dispose(); throw; }
    }

    IntPtr Render(int index)
    {
        Header header = new Header { bytes = 40, width = size.Width, height = -size.Height,
            planes = 1, depth = 32, imageBytes = checked(size.Width * size.Height * 4) };
        IntPtr pixels;
        IntPtr dib = CreateDIBSection(dc, ref header, 0, out pixels, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            // Isolate the cell before filtering, keeping neighbouring sprites out of
            // the bicubic footprint. Render directly into the DIB to preserve alpha.
            using (var cell = naiwa ? Naiwa.Cell(index) : HeadTurn.Cell(atlas,index))
            using (var target = new Bitmap(size.Width, size.Height, size.Width * 4,
                                          PixelFormat.Format32bppPArgb, pixels))
            using (var attrs = new ImageAttributes())
            using (var g = Graphics.FromImage(target))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                attrs.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(cell, new Rectangle(Point.Empty, size),
                            0, 0, CellW, CellH, GraphicsUnit.Pixel, attrs);
            }
            return dib;
        }
        catch { Native.DeleteObject(dib); throw; }
    }

    IntPtr GetFrame(int height, int index)
    {
        if (height <= 0) throw new ArgumentOutOfRangeException("height");
        if (index < 0 || index >= (naiwa?frames.Length:Columns*Rows+16*4)) throw new ArgumentOutOfRangeException("index");
        if (size.Height != height)
        {
            int width = Math.Max(1, (int)Math.Round(height * 192.0 / 208.0));
            int bytes = checked(width * height * 4);
            Clear();
            size = new Size(width, height);
            capacity = Math.Max(1, Budget / bytes);
        }
        if (frames[index] == IntPtr.Zero)
        {
            if (count >= capacity)
            {
                int oldest = -1;
                for (int k = 0; k < frames.Length; ++k)
                    if (frames[k] != IntPtr.Zero && (oldest < 0 || lastUse[k] < lastUse[oldest]))
                        oldest = k;
                Native.DeleteObject(frames[oldest]);
                frames[oldest] = IntPtr.Zero;
                --count;
            }
            frames[index] = Render(index);
            ++count;
        }
        lastUse[index] = ++draws;
        return frames[index];
    }

    public void Draw(IntPtr hwnd, Point pos, int height, int index, byte alpha)
    {
        if (dc == IntPtr.Zero) throw new ObjectDisposedException("FrameCache");
        IntPtr previous = Native.SelectObject(dc, GetFrame(height, index));
        if (previous == IntPtr.Zero || previous == new IntPtr(-1))
            throw new InvalidOperationException("SelectObject failed.");
        try
        {
            var blend = new Native.Blend { alpha = alpha, format = 1 };
            var src = Point.Empty;
            if (!Native.UpdateLayeredWindow(hwnd, IntPtr.Zero, ref pos, ref size, dc,
                                            ref src, 0, ref blend, 2))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally { Native.SelectObject(dc, previous); }
    }

    void Clear()
    {
        for (int k = 0; k < frames.Length; ++k)
            if (frames[k] != IntPtr.Zero)
            {
                Native.DeleteObject(frames[k]);
                frames[k] = IntPtr.Zero;
            }
        count = 0;
    }

    void ReleaseHandles()
    {
        if (dc == IntPtr.Zero) return;
        Native.DeleteDC(dc);
        dc = IntPtr.Zero;
        Clear();
    }

    ~FrameCache() { ReleaseHandles(); }
    public void Dispose()
    {
        ReleaseHandles();
        if (atlas != null) { atlas.Dispose(); atlas = null; }
        GC.SuppressFinalize(this);
    }
}
