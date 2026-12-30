using System;
using System.Drawing;

// All inputs and results are in screen pixels. A monitor may have negative
// coordinates. Keep both popups inside its working area, excluding the taskbar.
internal static class MenuPlacement {
    static int Fit(int x,int lo,int hi){return Math.Max(lo,Math.Min(hi,x));}
    static Rectangle At(Rectangle work,Size size,int x,int y) {
        return new Rectangle(Fit(x,work.Left,work.Right-size.Width),
                             Fit(y,work.Top,work.Bottom-size.Height),size.Width,size.Height);
    }
    static long Overlap(Rectangle a,Rectangle b){
        var r=Rectangle.Intersect(a,b);return (long)r.Width*r.Height;
    }
    static int Separation(int a,int b,int c,int d){return Math.Max(0,Math.Max(c-b,a-d));}
    static long Distance(Rectangle a,Rectangle b){
        long x=Separation(a.Left,a.Right,b.Left,b.Right),y=Separation(a.Top,a.Bottom,b.Top,b.Bottom);
        return x*x+y*y;
    }
    public static Rectangle Place(Rectangle pet,Rectangle work,Size menu,Size sub,int gap) {
        Rectangle guard=Rectangle.Inflate(pet,gap,gap);
        int x=pet.Left+(pet.Width-menu.Width)/2;
        int y=pet.Top+(pet.Height-menu.Height)/2;
        int width=menu.Width+sub.Width;
        // Reserve space for the widest submenu as well as the main menu.
        if(work.Right-guard.Right>=width)return At(work,menu,guard.Right,y);
        if(guard.Left-work.Left>=width)return At(work,menu,guard.Left-menu.Width,y);
        // Narrow displays: consider both sides and the spaces above and below.
        // Test where the secondary popup can be reached without crossing the pet.
        Rectangle best=Rectangle.Empty;
        long least=long.MaxValue;
        int[] xs={guard.Right,guard.Left-menu.Width,x,work.Left+sub.Width,
                  work.Right-width,work.Left,work.Right-menu.Width};
        int[] ys={y,guard.Top-menu.Height,guard.Bottom,work.Top,work.Bottom-menu.Height};
        foreach(int xx in xs)foreach(int yy in ys){
            Rectangle a=At(work,menu,xx,yy);
            Rectangle b=PlaceSub(pet,work,a,a.Top+menu.Height/3,sub,gap);
            long score=Overlap(a,guard)*1000000000L+
                (Overlap(b,guard)+Overlap(a,b))*1000000L+Distance(a,b)*100+
                Distance(a,pet)*4+Math.Abs(a.Top-y)+Math.Abs(a.Left-x);
            if(score<least){least=score;best=a;}
        }
        return best;
    }
    public static Rectangle PlaceSub(Rectangle pet,Rectangle work,Rectangle main,int rowTop,Size sub,int gap) {
        var guard=Rectangle.Inflate(pet,gap,gap);
        bool left=main.Right<=guard.Left;
        int x1=left?main.Left-sub.Width:main.Right;
        int x2=left?main.Right:main.Left-sub.Width;
        var best=At(work,sub,x1,rowTop);
        if(!best.IntersectsWith(guard) && !best.IntersectsWith(main))return best;
        long least=long.MaxValue;
        int[] xs={x1,x2,main.Left,main.Right-sub.Width,guard.Right,guard.Left-sub.Width};
        int[] ys={rowTop,guard.Top-sub.Height,guard.Bottom,main.Top-sub.Height,main.Bottom};
        foreach(int x in xs)foreach(int y in ys){
            var b=At(work,sub,x,y);
            long score=(Overlap(b,guard)+Overlap(b,main))*10000000L+Distance(b,main)*1000L+
                Math.Abs(rowTop-b.Top)*4L+Math.Abs(x1-b.Left);
            if(score<least){least=score;best=b;}
        }
        return best;
    }
}
