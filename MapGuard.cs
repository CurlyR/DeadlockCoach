using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LaneCoach {
 // Relative geometry within the visible minimap. Neither the player's
 // heading nor the yellow/green side determines whether the map is aligned.
 static class MapGuard {
    // Read half of the 420-unit reference grid in each direction.
    const int N=210,MaxBlob=1200;
    const byte Enemy=1,Home=2,Middle=3,Lime=4,Yellow=5;
    struct Blob {
        public int Area,Kind;
        public double X,Y;
    }
    static byte Mark(int r,int g,int b){
        if(r>=170&&r<=249&&g>=40&&g<=112&&b>=12&&b<=93&&r-g>90&&r-b>105)return Enemy;
        if(r>=221&&g>=205&&b>=165&&r>=b+15&&r-g<42&&g>=b+5)return Home;
        if(b>150&&g>126&&b>g+7&&g>r+80)return Middle;
        if(g>125&&g>r+25&&g>b+53)return Lime;
        if(r>192&&g>160&&r>=g&&b<g-80)return Yellow;
        return 0;
    }
    static byte[] Mask(Bitmap map,MapBuffers work){
        var mask=work.Mask(N*N);
        int w=map.Width,h=map.Height;
        var row=work.Pixels(w*4);
        var bits=map.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            for(int y=1;y<N-1;y++){
                int sy=(2*y+1)*h/(2*N);
                Marshal.Copy(IntPtr.Add(bits.Scan0,sy*bits.Stride),row,0,w*4);
                for(int x=1;x<N-1;x++){
                    int i=4*((2*x+1)*w/(2*N));
                    mask[y*N+x]=Mark(row[i+2],row[i+1],row[i]);
                }
            }
        }finally{map.UnlockBits(bits);}
        return mask;
    }
    static List<Blob> Locate(byte[] mask,int[] queue){
        var blobs=new List<Blob>();
        for(int i=N;i<N*N-N;i++){
            int kind=mask[i];
            if(kind<Enemy||kind>Middle)continue;
            int n=1,sx=0,sy=0;
            queue[0]=i;mask[i]|=128;
            for(int k=0;k<n;k++){
                int p=queue[k];sx+=p%N;sy+=p/N;
                for(int dy=-N;dy<=N;dy+=N)for(int j=p+dy-1;j<=p+dy+1;j++){
                    if(mask[j]!=kind)continue;
                    if(n==MaxBlob)return null;
                    queue[n++]=j;mask[j]|=128;
                }
            }
            if(n>=18)blobs.Add(new Blob{X=2.0*sx/n+1,Y=2.0*sy/n+1,Area=n,Kind=kind});
            if(blobs.Count>55)return null;
        }
        return blobs;
    }
    // Fit a rotation and scale using an opposing pair. Verify additional
    // independent landmarks before reporting a mismatch.
    struct Fit {
        public double A,B;
        public bool Hit(byte[] mask,Blob seed,int x,int y,int color){
            int u=(int)((seed.X+A*x-B*y)*.5),v=(int)((seed.Y+B*x+A*y)*.5);
            if(u<1||u>=N-1||v<1||v>=N-1)return false;
            return (mask[v*N+u]&127)==color;
        }
        public bool Arc(byte[] mask,Blob seed,int sign){
            int hits=0;
            for(int dx=-1;dx<=1;dx+=2){
                if(Hit(mask,seed,dx*22,7*sign,seed.Kind))hits++;
                if(Hit(mask,seed,dx*16,-2*sign,seed.Kind))hits++;
                if(Hit(mask,seed,dx*6,-6*sign,seed.Kind))hits++;
                if(Hit(mask,seed,dx*20,25*sign,seed.Kind))return false;
            }
            return hits>=5&&!Hit(mask,seed,0,-24*sign,seed.Kind);
        }
        public bool Diamond(byte[] mask,Blob seed,int x,int y,int color){
            int hits=0;
            for(int d=-4;d<=4;d+=4){
                if(Hit(mask,seed,x+d,y,color))hits++;
                if(d!=0&&Hit(mask,seed,x,y+d,color))hits++;
            }
            return hits>=3;
        }
        public bool Lanes(byte[] mask,Blob red,Blob blue){
            bool sides=Diamond(mask,blue,-40,20,Lime)&&Diamond(mask,blue,40,20,Yellow)
                    ||Diamond(mask,blue,-40,20,Yellow)&&Diamond(mask,blue,40,20,Lime);
            return sides&&Diamond(mask,red,-40,-20,Enemy)&&Diamond(mask,red,40,-20,Enemy);
        }
    }
    public static int Inspect(Bitmap map){
        Rectangle ignored;
        return Inspect(map,out ignored);
    }
    public static int Inspect(Bitmap map,out Rectangle adjustment){
        adjustment=Rectangle.Empty;
        if(map==null||map.Width<180||map.Width>4096||Math.Abs(map.Width-map.Height)>4)return 0;
        using(var work=MapBuffers.Rent())return InspectMask(Mask(map,work),work.Indices(MaxBlob),map.Width,out adjustment);
    }
    // The measured midpoints of the base arcs and the opposing lane diamonds
    // lie slightly off the centre of the padded 420-unit reference square.
    // Return a square relative to this crop, in physical pixels. Leave room
    // for antialiasing and partially covered base icons on a normal map.
    static Rectangle Correction(Blob top,Blob bottom,int width,double scale){
        double x=(top.X+bottom.X)*.5,y=(top.Y+bottom.Y)*.5;
        if(Math.Abs(scale-1)<.022)scale=1;
        double dx=x-212.3*scale,dy=y-209.4*scale;
        if(scale==1&&Math.Abs(dx)<3.5&&Math.Abs(dy)<3.5)return Rectangle.Empty;
        int size=(int)Math.Round(width*scale);
        return new Rectangle((int)Math.Round(width*dx/420),(int)Math.Round(width*dy/420),size,size);
    }
    static int InspectMask(byte[] mask,int[] queue,int width,out Rectangle adjustment){
        adjustment=Rectangle.Empty;
        var blobs=Locate(mask,queue);
        if(blobs==null)return 0;
        int result=0;
        foreach(var top in blobs)if(top.Kind==Enemy)
        foreach(var bottom in blobs){
            bool bases=bottom.Kind==Home;
            if(!bases&&bottom.Kind!=Middle)continue;
            if(bases&&(top.Area<135||bottom.Area<135))continue;
            if(!bases&&(top.Area>250||bottom.Area>250))continue;
            double dx=bottom.X-top.X,dy=bottom.Y-top.Y;
            // The two bases are staggered by 44 units. If zoom clips them,
            // inspect the narrower V formations of the lane objectives.
            double y=bases?348:192,x=-44,n=x*x+y*y;
            var fit=new Fit{A=(dx*x+dy*y)/n,B=(dy*x-dx*y)/n};
            double scale=Math.Sqrt(fit.A*fit.A+fit.B*fit.B);
            if(scale<.68||scale>(bases?1.18:1.9))continue;
            if(Math.Abs((top.X+bottom.X)/2-210)>64||Math.Abs((top.Y+bottom.Y)/2-210)>64)continue;
            if(bases?(!fit.Arc(mask,top,1)||!fit.Arc(mask,bottom,-1)):!fit.Lanes(mask,top,bottom))continue;
            // Small calibration errors are normal. Leave a neutral band
            // between a verified default layout and a clear displacement.
            double cosine=fit.A/scale;
            if(cosine>.992&&scale>=.89&&scale<=1.11){
                if(cosine>.998)adjustment=Correction(top,bottom,width,scale);
                return 1;
            }
            if(cosine<.966||scale<.82||scale>1.19)result=-1;
        }
        return result;
    }
 }
}
