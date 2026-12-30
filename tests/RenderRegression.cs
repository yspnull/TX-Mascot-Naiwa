using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Exercise the same renderer as the layered window. No desktop session,
// ASUS process, personal preferences or third-party bitmaps are used.
internal static class RenderRegression {
    static byte[] Read(Bitmap b) {
        if(b.Width!=192 || b.Height!=208)throw new Exception("Cell bounds");
        var data=b.LockBits(new Rectangle(0,0,192,208),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try {
            var pixels=new byte[192*208*4];
            Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
            return pixels;
        } finally {b.UnlockBits(data);}
    }
    static void Same(byte[] a,byte[] b,int f) {
        for(int i=0;i<a.Length;i++)if(a[i]!=b[i])throw new Exception("Idle pose mismatch: "+f);
    }
    static int Main(){
        int count=Motion.LaughFirst+Motion.LaughFrames;
        byte[] neutral;
        using(var b=Naiwa.Cell(6))neutral=Read(b);
        for(int f=0;f<count;f++)using(var b=Naiwa.Cell(f)){
            byte[] pixels=Read(b);
            int visible=0;
            for(int i=3;i<pixels.Length;i+=4)if(pixels[i]>20){
                visible++;
                int x=i/4%192,y=i/(4*192);
                if(f>=152 && (x==0 || x==191 || y==0 || y==207))
                    throw new Exception("Clipped pose: "+f);
            }
            if(visible<5000)throw new Exception("Empty pose: "+f);
            if(f==Motion.LaughFirst || f==count-1 || (f>=152 && f<184 && (f%8==0 || f%8==7)))
                Same(neutral,pixels,f);
        }
        using(var cache=new FrameCache()){
            if(cache.HasDragon)throw new Exception("Unexpected atlas in test binary");
            cache.SelectPet(false);
            if(cache.DragonThumbnail()!=null)throw new Exception("Unexpected dragon");
        }
        Console.WriteLine("Render PASS: "+count+" cells, asset-free startup");
        return 0;
    }
}
