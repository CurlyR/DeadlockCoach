using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace LaneCoach {
    // The opening announcement is a sentence without a numeric timer. The
    // caller timestamps the first of two matching frames in game-clock time.
    static partial class GameClock {
        static readonly RiftReader riftReader=new RiftReader();

        // Use one serialized worker. null means unavailable (lost focus, OCR
        // missing or timed out). false means the opening title was not found.
        public static bool? RiftWarning(){
            IntPtr old=IntPtr.Zero;
            try {
                var game=ForegroundGame();
                if(game==IntPtr.Zero)return null;
                old=SetThreadDpiAwarenessContext(new IntPtr(-4));
                Rect rc;Point origin=new Point();
                if(!GetClientRect(game,out rc)||!ClientToScreen(game,ref origin)||rc.R<600||rc.B<400)return null;
                int width=Math.Min(rc.R,(int)Math.Round(rc.B*.84));
                int top=(int)Math.Round(rc.B*.206);
                int height=(int)Math.Round(rc.B*.132);
                using(var image=ReadPart(game,origin.X+(rc.R-width)/2,origin.Y+top,width,height)){
                    if(GetForegroundWindow()!=game)return null;
                    bool? found=riftReader.Read(image);
                    return GetForegroundWindow()==game?found:null;
                }
            }catch(Exception){return null;}
            finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
        }
    }

    internal sealed class RiftReader {
        OcrEngine engine;
        // Reject location pings, combat results and objective labels.
        internal static bool Opening(string input){
            if(String.IsNullOrWhiteSpace(input)||input.Length>256)return false;
            string s=Regex.Replace(input.Normalize(NormalizationForm.FormKC).ToUpperInvariant(),"[^A-Z가-힣]","");
            return Regex.IsMatch(s,"UNSTABLERIFT(IS)?OPENING") ||
                Regex.IsMatch(s,"불안정한?균열[이가]?(곧|곧바로|잠시후|이제)?(열리|열립|열릴|열려|열린|생성|발생|개방|나타)");
        }

        internal bool? Read(Bitmap image){
            try{
                if(engine==null)engine=OcrEngine.TryCreateFromUserProfileLanguages();
                if(engine==null)return null;
                // The announcement title is tilted up by four degrees. Only
                // inspect its small central strip, normalized for HUD scale.
                const int w=828,h=86;
                var data=new byte[w*h*4];
                using(var flat=new Bitmap(w,h,PixelFormat.Format32bppRgb)){
                    using(var g=Graphics.FromImage(flat)){
                        g.InterpolationMode=InterpolationMode.Bilinear;
                        g.TranslateTransform(w/2f,h/2f);
                        g.RotateTransform(4f);
                        float scale=w/(float)image.Width;
                        g.ScaleTransform(scale,scale);
                        g.DrawImage(image,-image.Width/2f,-image.Height/2f,image.Width,image.Height);
                    }
                    var bits=flat.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
                    try{Marshal.Copy(bits.Scan0,data,0,data.Length);}
                    finally{flat.UnlockBits(bits);}
                }
                var mono=new byte[w*h];
                int ink=0;
                for(int i=0;i<mono.Length;++i){
                    int lum=(data[i*4]+2*data[i*4+1]+data[i*4+2])/4;
                    if(lum>163)++ink;else mono[i]=255;
                }
                if(ink<800||ink>w*h*.74)return false;
                using(var writer=new DataWriter()){
                    writer.WriteBytes(mono);
                    using(var bmp=SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),BitmapPixelFormat.Gray8,w,h)){
                        var op=engine.RecognizeAsync(bmp);
                        var timer=Stopwatch.StartNew();
                        while(op.Status==AsyncStatus.Started&&timer.ElapsedMilliseconds<650)Thread.Sleep(3);
                        if(op.Status==AsyncStatus.Started){op.Cancel();return null;}
                        if(op.Status!=AsyncStatus.Completed)return null;
                        return Opening(op.GetResults().Text);
                    }
                }
            }catch(Exception){engine=null;return null;}
        }
    }
}
