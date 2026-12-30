using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Small in-betweens for the existing Doulong cels. The sixteen drawings describe
// a ring, not a path from the centre. Animate the pitch/yaw of the head within
// each sector. No intermediate viewing directions, closed eyes or blended eyes.
internal static class HeadTurn
{
    const int W=192,H=208;
    // Local coordinates measured on the 192 x 208 cells. Left and right are
    // screen-relative. Each rig specifies eyes, muzzle, chin, clasp, crown, fringe.
    static readonly int[,] Pins={
        {50,96, 94,107, 66,115, 71,138, 131,90, 86,38, 78,96}, // rest
        {65,82,110,82,86,93,85,128,147,81,89,35,88,75},
        {83,83,123,85,105,96,96,129,147,81,92,35,105,76},
        {99,87,133,89,120,101,105,130,147,81,92,35,119,80},
        {111,94,142,92,132,105,111,132,146,81,94,36,127,86},
        {114,105,143,99,134,116,111,137,145,83,94,39,128,96},
        {107,118,135,114,125,126,105,142,144,90,92,42,121,110},
        {96,129,128,124,116,137,102,148,142,97,90,44,114,123},
        {87,136,124,132,108,145,98,154,141,98,90,41,108,131},
        {61,134,105,135,84,145,84,153,138,97,85,39,83,130},
        {54,133,94,134,72,145,74,152,130,97,83,39,73,130},
        {45,128,81,132,60,140,64,150,121,95,78,38,60,126},
        {33,123,62,126,43,135,55,148,114,94,75,37,44,119},
        {24,107,48,118,32,130,50,146,105,94,72,36,33,110},
        {21,99,54,107,31,117,51,141,109,91,73,36,35,99},
        {29,91,59,99,39,109,55,136,110,89,73,36,39,91},
        {36,86,73,96,46,105,60,133,116,89,76,36,48,86}
    };
    static readonly double[] Fraction={.125,.36,.64,.875};
    static readonly double[] Strength={1,1,1,.7,.82,.9,.84,1,1,1,1,1,1,1,1,1,1};
    static readonly int[] Fixed={31,108, 156,82, 27,142, 145,144, 98,175, 61,173, 175,172, 36,34, 143,44, 93,17};
    const int Step=4, NX=W/Step+1, NY=H/Step+1;
    // Sample the rig on a coarse grid. Hands, feet, tail and wings are anchored,
    // while the muzzle projects further than the back of the head.
    static void Bind(int sector,double u,bool farSide,float[] ax,float[] ay)
    {
        int n=Strength.Length;
        var px=new double[n];var py=new double[n];
        var vx=new double[n];var vy=new double[n];
        for(int k=0;k<7;k++){
            double dx=Pins[sector+1,k*2]-Pins[0,k*2];
            double dy=Pins[sector+1,k*2+1]-Pins[0,k*2+1];
            px[k]=Pins[0,k*2]+u*dx;
            py[k]=Pins[0,k*2+1]+u*dy;
            vx[k]=dx*((farSide?1.0:0)-u);vy[k]=dy*((farSide?1.0:0)-u);
        }
        for(int k=7;k<n;k++){px[k]=Fixed[(k-7)*2];py[k]=Fixed[(k-7)*2+1];}
        // The cheek turns with the nearer eye, and disappears behind the lock
        // of hair at the far side. Keep the blush attached to the cheek.
        double cheek=Math.Max(-12,Pins[sector+1,0]-50)*.88;
        px[7]+=u*cheek;py[7]+=u*(Pins[sector+1,1]-96)*.8;
        vx[7]=cheek*((farSide?1.0:0)-u);vy[7]=vy[0]*.8;
        for(int j=0;j<NY;j++)for(int i=0;i<NX;i++){
            double x=i*Step,y=j*Step,tx=0,ty=0,weight=0;
            if(y>=178)continue;
            for(int k=0;k<n;k++){
                double dx=px[k]-x,dy=py[k]-y;
                double q=dx*dx+dy*dy+850;
                double w=Strength[k]/(q*q);
                tx+=vx[k]*w;ty+=vy[k]*w;weight+=w;
            }
            double fade=Math.Min(1,Math.Max(0,(178-y)/35))*Math.Min(1,Math.Max(0,(169-x)/29));
            fade*=Math.Min(1,x/22)*Math.Min(1,y/27);
            ax[j*NX+i]=(float)(tx/weight*fade);
            ay[j*NX+i]=(float)(ty/weight*fade);
        }
    }
    static byte[] Read(Bitmap b) {
        var buf=new byte[W*H*4];
        var d=b.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try{Marshal.Copy(d.Scan0,buf,0,buf.Length);}finally{b.UnlockBits(d);}
        return buf;
    }
    static float Offset(float[] a,int p,float fx,float fy){
        float v=a[p]+fx*(a[p+1]-a[p]);
        return v+fy*(a[p+NX]+fx*(a[p+NX+1]-a[p+NX])-v);
    }
    public static Bitmap Cell(Bitmap atlas,int index) {
        if(index<0 || index>=152)throw new ArgumentOutOfRangeException("index");
        int sector=(index-88)/4;
        bool key=index<88;
        double u=key?0:Fraction[(index-88)%4];
        int cel=key?index:(u<.5?6:72+sector);
        var rect=new Rectangle(cel%8*W,cel/8*H,W,H);
        if(key)return atlas.Clone(rect,PixelFormat.Format32bppArgb);
        byte[] pixels;
        using(var src=atlas.Clone(rect,PixelFormat.Format32bppArgb))pixels=Read(src);
        var dst=new byte[pixels.Length];
        var ax=new float[NX*NY];var ay=new float[NX*NY];
        Bind(sector,u,u>.5,ax,ay);
        for(int y=0;y<H;y++)for(int x=0;x<W;x++){
            int p=y/Step*NX+x/Step;
            float fx=(float)(x%Step)/Step,fy=(float)(y%Step)/Step;
            float sx=x+Offset(ax,p,fx,fy),sy=y+Offset(ay,p,fx,fy);
            int ix=(int)sx,iy=(int)sy;
            if(ix<0 || iy<0 || ix>=W-1 || iy>=H-1)continue;
            int o=(iy*W+ix)*4,k=(y*W+x)*4;
            float a=sx-ix,b=sy-iy;
            for(int c=0;c<4;c++,o++,k++){
                float top=pixels[o]+a*(pixels[o+4]-pixels[o]);
                float bottom=pixels[o+W*4]+a*(pixels[o+W*4+4]-pixels[o+W*4]);
                dst[k]=(byte)(.5f+top+b*(bottom-top));
            }
        }
        var result=new Bitmap(W,H,PixelFormat.Format32bppPArgb);
        var bd=result.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
        try{Marshal.Copy(dst,0,bd.Scan0,dst.Length);}finally{result.UnlockBits(bd);}
        return result;
    }
}
