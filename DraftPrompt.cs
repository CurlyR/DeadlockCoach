using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LaneCoach {
 // A cheap scheduling hint, never a vote for a mode, item or upgrade.
 // The middle title, reroll and skip buttons have short runs of light
 // lettering on both sides of centre. A missed cue only defers the scan.
 internal static class DraftPrompt {
    const int Width=320,Top=448,Height=420;
    internal static bool Probe(double now,bool brawl,bool selection,ref double nextSweep){
        if(!selection&&now<nextSweep)return true;
        nextSweep=now+(brawl?3.6:6.0);
        return false;
    }
    internal static Rectangle Box(int width,int height){
        int w=(int)Math.Round(Width*height/1080.0);
        return new Rectangle((width-w)/2,(int)Math.Round(Top*height/1080.0),w,
            (int)Math.Round(Height*height/1080.0));
    }
    static bool Ink(int pixel){
        int r=(pixel>>16)&255,g=(pixel>>8)&255,b=pixel&255;
        return r>=152&&g>=139&&b>=109&&r-g>=-10&&r-g<=34&&g-b>=-10&&g-b<=55;
    }
    static bool Label(BitmapData data,int[] row,int y1,int y2,int radius){
        int lines=0;
        for(int y=y1;y<=y2;y+=2){
            int source=(y-Top)*data.Height/Height;
            Marshal.Copy(IntPtr.Add(data.Scan0,source*data.Stride),row,0,row.Length);
            int left=0,right=0,runs=0,streak=0,widest=0;
            for(int x=-radius;x<radius;x++){
                if(!Ink(row[(x+Width/2)*row.Length/Width])){streak=0;continue;}
                if(++streak==2)runs++;
                if(streak>widest)widest=streak;
                if(x<0)left++;else right++;
            }
            if(runs>=5&&left>=6&&right>=6&&widest<39&&++lines>=4)return true;
        }
        return false;
    }
    internal static bool Visible(Bitmap area){
        var bits=area.LockBits(new Rectangle(0,0,area.Width,area.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            var row=new int[area.Width];
            return Label(bits,row,682,735,120)||Label(bits,row,810,855,94)||Label(bits,row,463,548,132);
        }finally{area.UnlockBits(bits);}
    }
 }
}
