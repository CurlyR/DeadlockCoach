using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using AsyncStatus=Windows.Foundation.AsyncStatus;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace LaneCoach {
    // Fractions are the illuminated length of the centre ring. An ammo
    // indicator alone or a circle without the three bullet glyphs is ignored.
    sealed class ReloadMeter {
        double at=-10,arc=-1,speed,eta=-1;
        int steps;
        static bool Orange(Color c){
            return c.R>139&&c.R-c.G>56&&c.R-c.B>65&&c.G<161;
        }
        public static double Fraction(Bitmap b){
            if(b==null||b.Width<65||b.Width!=b.Height)return -1;
            double scale=b.Width/120.0,mid=b.Width*.5;
            int bullets=0;
            for(int j=-1;j<=1;j++){
                int hits=0;
                for(int i=-4;i<=4;i++){
                    int y=(int)(mid+scale*i);
                    for(int x=-1;x<=1;x++){
                        if(Orange(b.GetPixel((int)(mid+scale*(4*j+x)),y))){hits++;break;}
                    }
                }
                if(hits>=5)bullets++;
            }
            if(bullets<3)return -1;
            int active=0,changes=0;
            bool prev=false;
            for(int i=0;i<100;i++){
                double theta=i*Math.PI*.02;
                bool hit=false;
                for(int j=46;j<=50;j++){
                    if(Orange(b.GetPixel((int)(mid-scale*j*Math.Sin(theta)),(int)(mid-scale*j*Math.Cos(theta))))){hit=true;break;}
                }
                if(hit)active++;
                if(hit!=prev)changes++;
                prev=hit;
            }
            return active<4||active>99||changes>10?-1:active*.01;
        }
        public void Push(double fraction,double now){
            double elapsed=now-at,step=fraction-arc;
            if(fraction<0||arc<0||elapsed<=0||elapsed>.55||Math.Abs(step)>.48||
                Math.Abs(step)<.009||speed*step<0){steps=0;speed=0;eta=-1;}
            else{
                double rate=step/elapsed;
                if(Math.Abs(rate)>.08&&Math.Abs(rate)<3.5){
                    speed=steps==0?rate:speed*.54+rate*.46;
                    steps++;
                    double estimate=(speed<0?-fraction:1-fraction)/speed;
                    if(steps>=2&&estimate>0&&estimate<=6)eta=eta>now?Math.Min(eta,now+estimate):now+estimate;
                }else{steps=0;speed=0;eta=-1;}
            }
            arc=fraction;at=now;
        }
        public double Left(double now){return now>=at&&now-at<.46&&eta>now?eta-now:-1;}
    }

    sealed class CombatText {
        public string Effect="";
        public int[] Times=new int[12];
    }
    sealed class CombatReader {
        OcrEngine engine;
        public static string Meaning(string line){
            if(String.IsNullOrWhiteSpace(line)||line.Length>220)return "";
            string s=Regex.Replace(line.ToUpperInvariant(),"[^A-Z가-힣]","");
            if(Regex.IsMatch(s,"HEALING(REDUCED|REDUCTION|DISABLED)|HEALREDUCTION|회복(량|효과)?(감소|차단)|치유(량|효과)?(차단|감소)"))return "회복 감소 · 무리한 교전 주의";
            if(Regex.IsMatch(s,"SILENCED|침묵상태|침묵당함|침묵됨"))return "침묵 · 먼저 엄폐";
            if(Regex.IsMatch(s,"DISARMED|무장해제"))return "무장 해제 · 엄폐";
            if(Regex.IsMatch(s,"MOVEMENTSLOWED|MOVESPEEDREDUCED|이동속도감소|둔화상태"))return "이동 둔화 · 퇴로 확인";
            if(Regex.IsMatch(s,"BULLETRESISTREDUCED|총탄저항감소|탄환저항감소"))return "탄환 저항 감소 · 사선 이탈";
            if(Regex.IsMatch(s,"UNSTOPPABLE|저지불가"))return "저지 불가 효과 확인";
            if(Regex.IsMatch(s,"HEALINGAMPLIFIED|회복(량|효과)증가"))return "회복 증가 효과 확인";
            return "";
        }
        internal OcrResult Recognize(Bitmap b){
            if(engine==null)engine=OcrEngine.TryCreateFromUserProfileLanguages();
            if(engine==null)return null;
            int w=b.Width,h=b.Height;
            // Stream bounded blocks into a single WinRT buffer. A full mode
            // scan used to put another ~7 MB array on the managed large object heap.
            using(var writer=new DataWriter()){
                var bits=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                try{
                    int rows=bits.Stride==4*w?Math.Max(1,65536/(4*w)):1;
                    byte[] data=new byte[4*w*Math.Min(rows,h)];
                    for(int y=0;y<h;y+=rows){
                        if(h-y<rows&&y>0)data=new byte[4*w*(h-y)];
                        Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),data,0,data.Length);
                        for(int i=3;i<data.Length;i+=4)data[i]=255;
                        writer.WriteBytes(data);
                    }
                }finally{b.UnlockBits(bits);}
                using(var img=SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore)){
                    var op=engine.RecognizeAsync(img);var timer=Stopwatch.StartNew();
                    while(op.Status==AsyncStatus.Started&&timer.ElapsedMilliseconds<430)Thread.Sleep(3);
                    if(op.Status==AsyncStatus.Started){op.Cancel();return null;}
                    return op.Status==AsyncStatus.Completed?op.GetResults():null;
                }
            }
        }
        public string Status(Bitmap status){
            using(var strip=new Bitmap(status,680,240)){
                var results=Recognize(strip);
                if(results!=null)foreach(var line in results.Lines){
                    string hint=Meaning(line.Text);
                    if(hint!="")return hint;
                }
            }
            return "";
        }
        // Read only isolated light digits near the centre of each item.
        // Tier numerals and price labels fall outside the slot crops.
        readonly EventHud digits=new EventHud();
        public void Timers(Bitmap strip,int height,bool investment,int[] values){
            var timer=Stopwatch.StartNew();
            for(int i=0;i<12&&timer.ElapsedMilliseconds<540;i++){
                double x=investment?.1256+i%6*.0516:.049+i%6*.0574;
                double y=investment?.039+i/6*.0516:.0417+i/6*.0574;
                double size=investment?.046:.050;
                int w=(int)Math.Round(height*size*.84),h=(int)Math.Round(height*size*.47);
                var box=new Rectangle((int)Math.Round(x*height)-w/2,strip.Height-(int)Math.Round(y*height)-h/2,w,h);
                if(!new Rectangle(0,0,strip.Width,strip.Height).Contains(box))continue;
                values[i]=digits.ItemSeconds(strip,box);
            }
        }
    }

    static partial class GameClock {
        // The two pollers have independent busy flags so an OCR timeout cannot
        // stall the short centre-ring samples.
        static readonly CombatReader combatReader=new CombatReader();
        public static double ReadRing(){
            IntPtr old=IntPtr.Zero;
            try{
                var game=ForegroundGame();if(game==IntPtr.Zero)return -1;
                old=SetThreadDpiAwarenessContext(new IntPtr(-4));
                Rect rc;Point p=new Point();
                if(!GetClientRect(game,out rc)||!ClientToScreen(game,ref p)||rc.B<720||rc.R<rc.B)return -1;
                int r=(int)Math.Round(rc.B/18.0);
                using(var b=ReadPart(game,p.X+rc.R/2-r,p.Y+rc.B/2-r,r*2,r*2))
                    return GetForegroundWindow()==game?ReloadMeter.Fraction(b):-1;
            }catch(Exception){return -1;}
            finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
        }
        public static CombatText ReadCombat(bool effects,bool cooldown,bool investment){
            IntPtr old=IntPtr.Zero;
            try{
                var game=ForegroundGame();if(game==IntPtr.Zero)return null;
                old=SetThreadDpiAwarenessContext(new IntPtr(-4));
                Rect rc;Point p=new Point();
                if(!GetClientRect(game,out rc)||!ClientToScreen(game,ref p)||rc.B<720||rc.R<rc.B)return null;
                var sample=new CombatText();
                if(effects){
                    int w=(int)(rc.B*.43),h=(int)(rc.B*.15);
                    using(var b=ReadPart(game,p.X+(rc.R-w)/2,p.Y+(int)(rc.B*.565),w,h))
                        sample.Effect=combatReader.Status(b);
                }
                if(cooldown)using(var b=ReadQuickArea(game,p.X,p.Y,rc.R,rc.B))
                    combatReader.Timers(b,rc.B,investment,sample.Times);
                return GetForegroundWindow()==game?sample:null;
            }catch(Exception){return null;}
            finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
        }
    }
}
