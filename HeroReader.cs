using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Collections.Generic;

namespace LaneCoach {
 // Compare only the four signature slots on the local player's HUD.
 // Slots have different vertical offsets. Keep the key cap out of each comparison.
 internal static class HeroReader {
    const int N=16*14;
    sealed class Hero {
        public int Id;
        public readonly double[][] Icons=new double[4][];
    }
    static readonly Hero[] catalog=Load();
    static Hero[] Load(){
        var heroes=new List<Hero>();
        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("hero-signatures.tsv"))){
            while(!reader.EndOfStream){
                string[] row=reader.ReadLine().Split('\t');
                var hero=new Hero{Id=int.Parse(row[0])};
                for(int slot=0;slot<4;slot++){
                    var bytes=Convert.FromBase64String(row[slot+1]);
                    var a=hero.Icons[slot]=new double[N];
                    for(int i=0;i<N;i++)a[i]=i%2==0?bytes[i/2]>>4:bytes[i/2]&15;
                    Normalize(a);
                }
                heroes.Add(hero);
            }
        }
        return heroes.ToArray();
    }
    static double Normalize(double[] a){
        double sum=0,total=0;
        for(int i=0;i<N;i++){sum+=a[i];total+=a[i]*a[i];}
        double norm=Math.Sqrt(Math.Max(0,total-sum*sum/N));
        if(norm>0)for(int i=0;i<N;i++)a[i]=(a[i]-sum/N)/norm;
        return norm/Math.Sqrt(N);
    }
    static int[] Gray(Bitmap source){
        int w=source.Width,h=source.Height;
        var bits=source.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            var bytes=new byte[w*4];var result=new int[w*h];
            for(int y=0;y<h;y++){
                Marshal.Copy(IntPtr.Add(bits.Scan0,bits.Stride*y),bytes,0,bytes.Length);
                for(int x=0,p=0;x<w;x++,p+=4)result[y*w+x]=(bytes[p]+2*bytes[p+1]+bytes[p+2])/4;
            }
            return result;
        }finally{source.UnlockBits(bits);}
    }
    static void Slot(int[] gray,int w,int cx,int cy,double scale,int slot,double[,] scores){
        var v=new double[N];
        foreach(double size in new[]{46.0,50.0,42.0}){
            double step=size*scale/16;
            int shift=Math.Max(1,(int)Math.Round(1.4*scale));
            for(int dy=-shift;dy<=shift;dy+=shift)for(int dx=-shift;dx<=shift;dx+=shift){
                int n=0;
                for(int y=0;y<14;y++){
                    int top=(cy+dy+(int)Math.Floor((y-7.75)*step))*w;
                    int bottom=(cy+dy+(int)Math.Floor((y-7.25)*step))*w;
                    for(int x=0;x<16;x++){
                        int l=cx+dx+(int)Math.Floor((x-7.75)*step);
                        int r=cx+dx+(int)Math.Floor((x-7.25)*step);
                        v[n++]=(gray[top+l]+gray[top+r]+gray[bottom+l]+gray[bottom+r])*.25;
                    }
                }
                if(Normalize(v)<4)continue;
                for(int k=0;k<catalog.Length;k++){
                    var refIcon=catalog[k].Icons[slot];
                    double sum=0;
                    for(int i=0;i<N;i++)sum+=v[i]*refIcon[i];
                    // Learned abilities invert the foreground and background.
                    scores[k,slot]=Math.Max(scores[k,slot],Math.Abs(sum));
                }
            }
        }
    }
    public static int Read(Bitmap image,int cx,int bottom,double scale){
        if(scale<.5 || scale>5 || cx<170*scale || image.Width-cx<170*scale || bottom<106*scale || image.Height<bottom-28*scale)return 0;
        int[] gray=Gray(image);
        var scores=new double[catalog.Length,4];
        for(int col=0;col<4;col++){
            int x=cx+(int)Math.Round((col-1.5)*89*scale);
            int y=bottom-(int)Math.Round((col==0||col==3?59:74.5)*scale);
            Slot(gray,image.Width,x,y,scale,col,scores);
        }
        double best=0,runner=0;int index=0;
        for(int k=0;k<catalog.Length;k++){
            double total=0;
            for(int col=0;col<4;col++)total+=Math.Max(0,scores[k,col]-.38);
            if(total>best){runner=best;best=total;index=k;}
            else if(total>runner)runner=total;
        }
        int votes=0;
        for(int slot=0;slot<4;slot++){
            double alt=0;
            for(int k=0;k<catalog.Length;k++)if(k!=index)alt=Math.Max(alt,scores[k,slot]);
            if(scores[index,slot]>=.62&&scores[index,slot]-alt>=.09)votes++;
        }
        return votes>=2&&best-runner>=.40?catalog[index].Id:0;
    }
    internal static int ReadViewport(int w,int h,Func<Rectangle,Bitmap> capture){
        int offset=PortraitReader.HudInset(w,h,capture);
        return ReadPlayer(w,h-2*offset,box=>{box.Offset(0,offset);return capture(box);});
    }
    internal static int ReadPlayer(int w,int h,Func<Rectangle,Bitmap> capture){
        if(h<720||w<h)return 0;
        double scale=h/1080.0;
        Func<int,int> px=value=>(int)Math.Round(value*scale);
        int cx=px(265),bottom=h-px(912);
        int id;
        using(var strip=capture(new Rectangle(w/2-cx,px(912),px(530),px(148)))){
            if(strip==null)return 0;
            id=Read(strip,cx,bottom,scale);
            // In the shop the ability strip can be enlarged to 150%.
            if(id==0)id=Read(strip,cx,bottom,scale*1.5);
        }
        if(id<=0)return 0;
        // Reject a spectated player's icons immediately, including in Brawl
        // and when the match clock or death advice is turned off.
        using(var normal=capture(EventHud.DeathArea(w,h,false)))
            if(normal==null||!EventHud.DeathDigits(normal).IsEmpty)return 0;
        using(var shop=capture(EventHud.DeathArea(w,h,true)))
            if(shop==null||!EventHud.DeathDigits(shop).IsEmpty)return 0;
        return id;
    }
 }

 static partial class GameClock {
    internal static int ReadHero(){
        IntPtr old=IntPtr.Zero;
        try{
            IntPtr win=ForegroundGame();
            if(win==IntPtr.Zero)return 0;
            old=SetThreadDpiAwarenessContext(new IntPtr(-4));
            Rect rc;Point origin=new Point();
            if(!GetClientRect(win,out rc)||!ClientToScreen(win,ref origin)||rc.R<rc.B||rc.B<720)return 0;
            int id=HeroReader.ReadViewport(rc.R,rc.B,box=>ReadPart(win,origin.X+box.X,origin.Y+box.Y,box.Width,box.Height));
            return GetForegroundWindow()==win?id:0;
        }catch(Exception){return 0;}
        finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
    }
 }
}
