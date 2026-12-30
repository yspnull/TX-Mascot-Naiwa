// C# 5, .NET Framework 4.8. Compile with MenuPlacement.cs and System.Drawing.
// All positions, including rowTop, are in virtual-desktop pixels.
using System;
using System.Drawing;

internal static class MenuRegression
{
    static int primary, children, horizontal, vertical, mixed, skipped, failed;
    static int left, right, negative, overflow, boundary;
    static readonly Random Rng = new Random(741729);

    // Prove that a pair can fit before making a placement assertion. Place both
    // rectangles side by side, flush with one work-area corner if necessary.
    // The mixed case lets one rectangle fit beside the pet and its neighbour
    // fit above or below it. No border overlap is required for these witnesses.
    static int Feasibility(Rectangle pet, Rectangle work, Size menu, Size sub, int gap)
    {
        if (work.Width < menu.Width + sub.Width ||
            work.Height < Math.Max(menu.Height, sub.Height)) return 0;
        int x = Math.Max(pet.Left - work.Left, work.Right - pet.Right) - gap;
        int y = Math.Max(pet.Top - work.Top, work.Bottom - pet.Bottom) - gap;
        if (x >= menu.Width + sub.Width) return 1;
        if (y >= Math.Max(menu.Height, sub.Height)) return 2;
        if ((x >= menu.Width && y >= sub.Height) ||
            (x >= sub.Width && y >= menu.Height)) return 3;
        return 0;
    }

    static void Check(bool ok, string rule, Rectangle pet, Rectangle work, int gap,
                      Rectangle main, Rectangle child, int row)
    {
        if (ok) return;
        if (++failed <= 16)
            Console.Error.WriteLine("FAIL {0} work={1} pet={2} gap={3} main={4} sub={5} rowY={6}",
                rule, work, pet, gap, main, child, row);
    }

    static void Probe(Rectangle pet, Rectangle work, Size menu, Size sub, int gap)
    {
        int fit = Feasibility(pet, work, menu, sub, gap);
        if (fit == 0) { ++skipped; return; }
        if (fit == 1) ++horizontal;
        else if (fit == 2) ++vertical;
        else ++mixed;
        if (work.Left < 0 || work.Top < 0) ++negative;
        if (!work.Contains(pet)) ++overflow;
        int together = menu.Width + sub.Width + gap;
        if (pet.Left - work.Left == together || work.Right - pet.Right == together)
            ++boundary;
        ++primary;
        Rectangle main = MenuPlacement.Place(pet, work, menu, sub, gap);
        Rectangle guard = Rectangle.Inflate(pet, gap, gap);
        Check(main.Size == menu && work.Contains(main), "main bounds", pet, work, gap,
            main, Rectangle.Empty, 0);
        Check(!main.IntersectsWith(guard), "main clearance", pet, work, gap,
            main, Rectangle.Empty, 0);
        if (fit == 1) {
            if (main.Right <= guard.Left) ++left;
            if (main.Left >= guard.Right) ++right;
            Check(main.Right == guard.Left || main.Left == guard.Right,
                "main beside pet", pet, work, gap, main, Rectangle.Empty, 0);
        }
        // Exercise early, middle and near-bottom rows, plus a smaller drop-down
        // with the same main rectangle as the widest item.
        for (int i = 0; i < 4; ++i) {
            int row = main.Top + (i == 0 ? 2 : i == 1 ? menu.Height / 3 :
                i == 2 ? menu.Height - 3 : menu.Height / 5);
            Size actual = i == 3 ? new Size(sub.Width * 4 / 5, sub.Height / 3) : sub;
            Rectangle child = MenuPlacement.PlaceSub(pet, work, main, row, actual, gap);
            ++children;
            Check(child.Size == actual && work.Contains(child), "submenu bounds",
                pet, work, gap, main, child, row);
            Check(!child.IntersectsWith(guard), "submenu clearance",
                pet, work, gap, main, child, row);
            int dx = Math.Max(main.Left - child.Right, child.Left - main.Right);
            int dy = Math.Max(main.Top - child.Bottom, child.Top - main.Bottom);
            bool touching = (dx >= -2 && dx <= 0 && dy < 0) ||
                (fit != 1 && dy >= -2 && dy <= 0 && dx < 0);
            Check(touching, "shared edge", pet, work, gap, main, child, row);
            if (fit == 1) {
                bool outward = (main.Right <= guard.Left && child.Right <= main.Left + 2) ||
                               (main.Left >= guard.Right && child.Left >= main.Right - 2);
                Check(outward, "same side, outward", pet, work, gap, main, child, row);
            }
        }
    }

    static int Px(int value, int dpiPercent)
    {
        return (value * dpiPercent + 50) / 100;
    }

    static void ScreenCases(Rectangle work, int dpi)
    {
        Size menu = new Size(Px(231, dpi), Px(272, dpi));
        Size sub = new Size(Px(177, dpi), Px(141, dpi));
        int gap = Px(8, dpi);
        foreach (int height in new[] { 66, 125, 168, 252, 441, 504, 720 }) {
            Size pet = new Size((height * 192 + 104) / 208, height);
            if (pet.Width > work.Width || pet.Height > work.Height) continue;
            int dx = work.Width - pet.Width, dy = work.Height - pet.Height;
            int need = gap + menu.Width + sub.Width;
            int[] xs = { 0, 1, dx / 2, dx - 1, dx, need - 1, need, need + 1,
                         dx - need - 1, dx - need, dx - need + 1 };
            int[] ys = { 0, 1, dy / 2, dy - 1, dy, menu.Height + gap,
                         dy - menu.Height - gap, sub.Height + gap, dy - sub.Height - gap };
            foreach (int x in xs) foreach (int y in ys) {
                if (x < 0 || x > dx || y < 0 || y > dy) continue;
                Probe(new Rectangle(work.Left + x, work.Top + y, pet.Width, pet.Height),
                    work, menu, sub, gap);
            }
            // A pet may straddle a monitor seam even though the menu must not.
            foreach (int x in new[] { -pet.Width / 4, dx + pet.Width / 4 })
                Probe(new Rectangle(work.Left + x, work.Top + dy / 2, pet.Width, pet.Height),
                    work, menu, sub, gap);
            for (int j = 0; j < 72; ++j) {
                int x = work.Left + Rng.Next(dx + 1), y = work.Top + Rng.Next(dy + 1);
                Probe(new Rectangle(x, y, pet.Width, pet.Height), work, menu, sub, gap);
            }
        }
    }

    public static int Main()
    {
        ScreenCases(new Rectangle(0, 0, 800, 560), 100);
        ScreenCases(new Rectangle(0, 40, 1024, 728), 125);
        ScreenCases(new Rectangle(0, 0, 1280, 672), 100);
        ScreenCases(new Rectangle(0, 0, 1366, 728), 125);
        ScreenCases(new Rectangle(48, 0, 1872, 1080), 150);
        ScreenCases(new Rectangle(-1920, 80, 1920, 1040), 100);
        ScreenCases(new Rectangle(-2560, -360, 2560, 1392), 175);
        ScreenCases(new Rectangle(0, -1200, 1920, 1152), 150);
        ScreenCases(new Rectangle(2560, 0, 1080, 1856), 150);
        ScreenCases(new Rectangle(1920, -640, 3840, 2072), 225);
        ScreenCases(new Rectangle(0, 0, 3840, 2064), 300);
        Console.WriteLine("main={0} sub={1} horizontal={2} vertical={3} mixed={4} skipped={5}",
            primary, children, horizontal, vertical, mixed, skipped);
        Console.WriteLine("left={0} right={1} negative={2} straddling={3} exact={4} failures={5}",
            left, right, negative, overflow, boundary, failed);
        if (left * (long)right == 0 || vertical == 0 || mixed == 0 || negative == 0 ||
            overflow == 0 || boundary == 0 || children != primary * 4) return 2;
        return failed == 0 ? 0 : 1;
    }
}
