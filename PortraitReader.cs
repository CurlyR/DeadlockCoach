using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Reflection;

namespace LaneCoach {
 // Natural screen order in each team. No player or account identifiers.
 internal sealed class TopBarFrame {
    internal readonly int[] Heroes=new int[12];
    internal readonly EyeReading[] Eyes=new EyeReading[6];
    internal int Matched;
 }
 internal static class PortraitReader {
    const int Samples=12*14;
    sealed class Face {
        internal int Id;
        internal int[] Cells;
        internal double[] Weights;
        internal Face(string row){
            string[] fields=row.Split('\t');Id=int.Parse(fields[0]);
            var bytes=Convert.FromBase64String(fields[1]);
            if(bytes.Length!=Samples/2)throw new InvalidDataException("Portrait signature length");
            var levels=Enumerable.Range(0,Samples).Select(i=>(i%2==0?bytes[i/2]>>4:bytes[i/2]&15)).ToArray();
            Cells=Enumerable.Range(0,Samples).Where(i=>levels[i]!=0).ToArray();
            if(Cells.Length<48)throw new InvalidDataException("Insufficient portrait detail");
            double avg=Cells.Average(i=>levels[i]);
            Weights=Cells.Select(i=>levels[i]-avg).ToArray();
            double norm=Math.Sqrt(Weights.Sum(v=>v*v));
            for(int i=0;i<Weights.Length;i++)Weights[i]/=norm;
        }
        internal double Correlation(double[] observed){
            double sum=0,squares=0,product=0;
            for(int i=0;i<Cells.Length;i++){
                double v=observed[Cells[i]];
                sum+=v;squares+=v*v;product+=v*Weights[i];
            }
            double energy=squares-sum*sum/Cells.Length;
            return energy<Cells.Length*100?0:product/Math.Sqrt(energy);
        }
    }
    static readonly Face[] faces=Load();
    static Face[] Load(){
        var all=new List<Face>();
        using(var file=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("portrait-signatures.tsv"))){
            string row;
            while((row=file.ReadLine())!=null)if(!row.StartsWith("#"))all.Add(new Face(row));
        }
        if(all.Count==0||all.GroupBy(f=>f.Id).Any(g=>g.Count()!=3)||all.Where((f,i)=>all[i-i%3].Id!=f.Id).Any())throw new InvalidDataException("Incomplete portraits");
        return all.ToArray();
    }
    static byte[] Gray(Bitmap top,int height){
        int width=top.Width;
        var gray=new byte[height*width];
        var pixels=top.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            var row=new byte[width*4];
            for(int y=0;y<height;y++){
                Marshal.Copy(IntPtr.Add(pixels.Scan0,pixels.Stride*y),row,0,row.Length);
                for(int i=0,x=y*width;i<row.Length;i+=4)gray[x++]=(byte)((row[i]+2*row[i+1]+row[i+2])>>2);
            }
        }finally{top.UnlockBits(pixels);}
        return gray;
    }
    // 88 px slots, 70 x 95 px cards on a 1080-high viewport. Sample several
    // subpixel alignments so scaling and the UI's per-slot rounding are harmless.
    static int Identify(byte[] gray,int width,double cx,double scale){
        var scores=new double[faces.Length/3];
        var values=new double[Samples];
        for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){
            for(int i=0;i<Samples;i++){
                double x=cx+((i%12-5.5)*4.375+dx*1.6)*scale;
                double y=(48.2+(i/12-6.5)*5.32+dy*1.65)*scale;
                int l=(int)(x-scale),r=(int)(x+scale),a=(int)(y-1.2*scale)*width,b=(int)(y+1.2*scale)*width;
                values[i]=(gray[a+l]+gray[a+r]+gray[b+l]+gray[b+r])*.25;
            }
            for(int j=0;j<faces.Length;j++)scores[j/3]=Math.Max(scores[j/3],faces[j].Correlation(values));
        }
        double best=0,second=0;
        int id=0;
        for(int j=0;j<scores.Length;j++){
            double s=scores[j];
            if(s>best){second=best;best=s;id=faces[j*3].Id;}else if(s>second)second=s;
        }
        double margin=best-second;
        return best>=.81&&margin>=.14?id:0;
    }
    internal static double Center(int width,double scale,int index){
        int start=(int)Math.Round(width*.5-630*scale);
        double step=Math.Round(88*scale);
        return (index<6?start:start+Math.Round(1260*scale)-Math.Round(528*scale))+(index%6+.5)*step;
    }
    internal static int Inset(int width,int height){
        int offset=(int)Math.Round((height-width*9.0/16)*.5);
        return offset>12&&offset<height*.15?offset:0;
    }
    // Only correct other HUD reads when both bars are dark and a bright
    // clock is present inside the proposed viewport. Preserve native 16:10.
    internal static int HudInset(int w,int h,Func<Rectangle,Bitmap> capture){
        int offset=Inset(w,h);
        if(offset==0||h-2*offset<720)return 0;
        int width=Math.Min(w,Math.Max(120,h/6));
        int x=(w-width)/2;
        foreach(int y in new[]{offset/2,h-offset/2}){
            using(var band=capture(new Rectangle(x,y,width,1))){
                if(band==null)return 0;
                for(int i=0;i<width;i+=4){
                    var p=band.GetPixel(i,0);
                    if(p.R>24||p.G>24||p.B>24)return 0;
                }
            }
        }
        var box=GameClock.Roi(w,h-2*offset);
        box.Offset(0,offset);
        using(var clock=capture(box)){
            if(clock==null)return 0;
            int bright=0;
            for(int i=0;i<clock.Width;i+=2)for(int j=0;j<clock.Height;j+=2){
                var p=clock.GetPixel(i,j);
                if(p.R>145&&p.G>145&&p.B>120&&++bright>=6)return offset;
            }
        }
        return 0;
    }
    internal static TopBarFrame Viewport(Bitmap top,int height,int inset){
        var frame=Read(top,height/1080.0);
        if(frame!=null||inset==0||top.Height<=inset)return frame;
        using(var inner=top.Clone(new Rectangle(0,inset,top.Width,top.Height-inset),PixelFormat.Format32bppRgb))
            return Read(inner,(height-2*inset)/1080.0);
    }
    internal static TopBarFrame Read(Bitmap top,double scale){
        if(top==null||!(scale>=.45&&scale<=5)||top.Width<1260*scale||top.Height<150*scale)return null;
        var result=new TopBarFrame();
        var gray=Gray(top,(int)Math.Ceiling(100*scale));
        for(int i=0;i<12;i++){
            double cx=Center(top.Width,scale,i);
            result.Heroes[i]=Identify(gray,top.Width,cx,scale);
        }
        // A hero cannot appear twice. Do not attach a ready icon to either
        // candidate when a disguise, banner or death mask makes them agree.
        for(int i=0;i<12;i++){
            int id=result.Heroes[i];
            if(id==0)continue;
            for(int j=i+1;j<12;j++)if(id==result.Heroes[j])result.Heroes[i]=result.Heroes[j]=0;
            if(result.Heroes[i]!=0)result.Matched++;
        }
        if(result.Matched<5)return null;
        for(int i=0;i<6;i++)result.Eyes[i]=UltimateEye.Read(top,Center(top.Width,scale,i+6),scale);
        return result;
    }
 }
 static partial class GameClock {
    internal static TopBarFrame ReadTopBar(Rectangle client){
        IntPtr old=IntPtr.Zero;
        try{
            IntPtr win=ForegroundGame();
            if(win==IntPtr.Zero||client.Height<720)return null;
            old=SetThreadDpiAwarenessContext(new IntPtr(-4));
            Rectangle check;
            if(!ActiveClient(out check)||check!=client)return null;
            double scale=client.Height/1080.0;
            int half=Math.Min(client.Width/2,(int)Math.Ceiling(scale*650));
            int inset=PortraitReader.Inset(client.Width,client.Height);
            int height=Math.Min(client.Height,(int)Math.Ceiling(162*scale)+inset);
            using(var top=ReadPart(win,client.Left+client.Width/2-half,client.Top,half*2,height)){
                var frame=PortraitReader.Viewport(top,client.Height,inset);
                return GetForegroundWindow()==win?frame:null;
            }
        }catch(Exception){return null;}
        finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
    }
 }
}
