using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LaneCoach {
 // Visible enemy troopers are small, muted red discs. Look only between
 // the river and our walkers, in the same 424-unit space as the map.
 static class Waves {
    const int Size=424, Top=214, Bottom=318, MaxRed=2048;
    const byte Red=1, Strong=2, Seen=4;

    // Sample the strip directly instead of resizing a whole second minimap.
    static bool Read(Bitmap map,byte[] mask,MapBuffers work){
        int w=map.Width,h=map.Height,count=0;
        var row=work.Pixels(w*4);
        var columns=work.Columns;
        for(int x=0;x<Size;x++)columns[x]=4*((2*x+1)*w/(2*Size));
        var data=map.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try {
            for(int y=Top+2;y<Bottom-2;y++){
                int source=(2*y+1)*h/(2*Size);
                Marshal.Copy(IntPtr.Add(data.Scan0,data.Stride*source),row,0,w*4);
                for(int x=32;x<390;x++){
                    int offset=columns[x],r=row[offset+2],g=row[offset+1],b=row[offset];
                    if(r<164||r>247||g<45||g>106||b<15||b>94||r-g<84||r-b<111)continue;
                    if(++count>MaxRed)return false;
                    bool core=r>=190&&r<=239&&g>=59&&g<=94&&b>=26&&b<=72;
                    mask[(y-Top)*Size+x]=(byte)(core?Red|Strong:Red);
                }
            }
        } finally{map.UnlockBits(data);}
        return count>=30;
    }

    // Group touching dots. Hero rings have sparse centers, while buildings
    // and solid warning badges are much larger or form a filled diamond.
    static int Group(byte[] mask,int start,int[] queue){
        int n=1,strong=0,l=Size,r=0,t=Size,b=0,minU=2*Size,maxU=0,minV=Size,maxV=-Size;
        queue[0]=start;mask[start]|=Seen;
        for(int i=0;i<n;i++){
            int p=queue[i],x=p%Size,y=p/Size;
            if((mask[p]&Strong)!=0)strong++;
            l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);
            minU=Math.Min(minU,x+y);maxU=Math.Max(maxU,x+y);
            minV=Math.Min(minV,x-y);maxV=Math.Max(maxV,x-y);
            for(int dy=-Size;dy<=Size;dy+=Size)for(int q=p+dy-1;q<=p+dy+1;q++){
                if((mask[q]&(Red|Seen))!=Red)continue;
                mask[q]|=Seen;queue[n++]=q;
            }
        }
        int w=r-l+1,h=b-t+1;
        if(n<14||n>155||strong*2<n||w<4||h<4||w*h>n*3)return 0;
        if(n>=42&&(n>.9*w*h||2*n>.80*(maxU-minU+2)*(maxV-minV+2)))return 0;
        return n;
    }

    static bool Dense(byte[] mask,int p){
        int red=0,strong=0;
        for(int dy=-2*Size;dy<=2*Size;dy+=Size)for(int q=p+dy-2;q<=p+dy+2;q++){
            if((mask[q]&Red)!=0)red++;
            if((mask[q]&Strong)!=0)strong++;
        }
        return red>=17&&strong>=10;
    }

    // One bit per lane (left, middle, right). A single point or an unclear
    // crop is not enough. The caller verifies persistence over time.
    public static int Find(Bitmap map){
        if(map==null||map.Width<180||map.Width>4096||Math.Abs(map.Width-map.Height)>4)return 0;
        using(var work=MapBuffers.Rent())return FindLanes(map,work);
    }
    static int FindLanes(Bitmap map,MapBuffers work){
        var mask=work.Mask((Bottom-Top)*Size);
        if(!Read(map,mask,work))return 0;
        var queue=work.Indices(MaxRed);
        var dots=work.Dots;
        int count=0,result=0;
        for(int p=0;p<(Bottom-Top)*Size;p++){
            if((mask[p]&(Red|Seen))!=Red)continue;
            int n=Group(mask,p,queue);
            int prior=count;
            for(int i=0;i<n;i++){
                int dot=queue[i],x=dot%Size,y=dot/Size+Top;
                int lane=x<150?0:x<265?1:2;
                if((result&(1<<lane))!=0||y<227||y>305||
                   Math.Abs(x-LaneReturn.LaneX(lane,y))>17||!Dense(mask,dot))continue;
                // A single disc is about six units across. Require separated
                // cores in one larger clump, or two distinct nearby dots.
                int limit=n>=42?count:prior;
                for(int j=0;j<limit;j++){
                    int dx=x-dots[j]%Size,dy=y-(dots[j]/Size+Top);
                    int distance=dx*dx+dy*dy;
                    if(distance>=32&&distance<=36*36){result|=1<<lane;break;}
                }
                dots[count++]=dot;
            }
        }
        return result;
    }
 }
}
