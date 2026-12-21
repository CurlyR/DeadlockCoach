using System;
using System.Drawing;


namespace LaneCoach {
    internal sealed class VitalsSample {
        // Missing HUD or ambiguous pixels must never mean zero.
        public int Unsecured=-1, Allies=-1, Enemies=-1, Health=-1;
    }

    static partial class GameClock {
        public static VitalsSample ReadVitals() {
            IntPtr old=IntPtr.Zero;
            try {
                IntPtr win=ForegroundGame();
                if(win==IntPtr.Zero)return null;
                old=SetThreadDpiAwarenessContext(new IntPtr(-4));
                Rect client;Point origin=new Point();
                if(!GetClientRect(win,out client)||!ClientToScreen(win,ref origin)||
                   client.R<client.B||client.B<720)return null;
                double scale=client.B/1080.0;
                var sample=new VitalsSample();
                using(var teams=ReadHudPart(win,origin,client.R/2,scale,-106,44,212,36))
                using(var wallet=ReadHudPart(win,origin,0,scale,74,867,170,75))
                using(var health=ReadHudPart(win,origin,0,scale,405,650,140,290)) {
                    if(GetForegroundWindow()!=win)return null;
                    VitalsReader.Measure(sample,teams,wallet,health);
                }
                return GetForegroundWindow()==win?sample:null;
            }catch(Exception){return null;}
            finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
        }

        static Bitmap ReadHudPart(IntPtr win,Point origin,int offset,double scale,int x,int y,int w,int h) {
            return ReadPart(win,origin.X+offset+(int)Math.Round(x*scale),origin.Y+(int)Math.Round(y*scale),
                (int)Math.Round(w*scale),(int)Math.Round(h*scale));
        }
    }

    internal static class VitalsReader {
        [ThreadStatic] static SoulReader ocr;
        public static void Measure(VitalsSample sample,Bitmap teams,Bitmap wallet,Bitmap health) {
            sample.Health=Gauge(health);
            int a=Band(teams,-1),b=Band(teams,1);
            if(a*b==-1) {
                int left=Team(teams,-1,a),right=Team(teams,1,b);
                if(left>=0&&right>=0){sample.Allies=left*1000;sample.Enemies=right*1000;}
            }
            sample.Unsecured=Haunted(wallet);
        }

        // The HUD is anchored to screen height. Probe in 1080p coordinates,
        // preserving native-resolution pixels for the small text.
        static Color At(Bitmap image,double scale,double x,double y) {
            return image.GetPixel((int)Math.Round(x*scale),(int)Math.Round(y*scale));
        }

        // Follow the slanted left frame and count the empty grey section above
        // the ivory fill. The narrow top extension is right of the regen label.
        internal static int Gauge(Bitmap image) {
            double scale=image.Height/290.0;
            int frame=0;
            for(int i=0;i<40;i++) {
                double t=i/50.0;
                Color c=At(image,scale,18+85*t,45+235*t);
                if(c.R<48&&c.G>16&&c.G<60&&c.B<37&&c.G>c.B+9)frame++;
            }
            if(frame<32)return -1;
            int first=-1,empty=0,filled=0,run=0;
            for(int i=0;i<100;i++) {
                double t=(i+.5)/100, u=(t-.08)/.92;
                double x=t<.11?78+33*t:51+59*u;
                double y=t<.11?18+255*t:54+220*u;
                Color c=At(image,scale,x,y);
                bool ivory=c.R>=145&&c.G>=133&&c.B>=107&&c.R-c.B>=8&&c.R-c.B<=68&&Math.Abs(c.R-c.G)<=34;
                bool blue=c.B>155&&c.G>150&&c.B>c.R+15&&Math.Abs(c.B-c.G)<38;
                bool grey=c.R<=115&&Math.Abs(c.R-c.G)<17&&Math.Abs(c.G-c.B)<17;
                if(ivory||blue) {
                    filled++;run++;
                    if(first<0&&run==3)first=i-2;
                }else {
                    run=0;
                    if(grey)empty++;
                }
            }
            if(first<0||empty+filled<76||empty+1<first*.70||empty>first+7||filled<(100-first)*.65)return -1;
            return first<=1?100:100-first;
        }

        // Both team bands must be present on opposite sides. Either faction
        // may be on the left. Reject practice, menu and alternate-mode HUDs.
        static int Band(Bitmap image,int side) {
            double scale=image.Width/212.0;
            int gold=0,blue=0;
            for(int x=9;x<=99;x+=3)
            for(int y=11;y<=31;y+=4) {
                Color c=At(image,scale,106+side*x,y);
                if(c.R>155&&c.R-c.G>40&&c.G>95&&c.G-c.B>60)gold++;
                if(c.B>150&&c.B-c.G>40&&c.G-c.R>10&&c.G>85)blue++;
            }
            return gold>105?1:blue>105?-1:0;
        }

        static int Team(Bitmap image,int side,int faction) {
            double scale=image.Width/212.0;
            int x0=(int)Math.Round((side<0?8:144)*scale);
            int w=(int)Math.Round((side<0?50:42)*scale),h=image.Height;
            Color edge=At(image,scale,106+side*14,5);
            int offset=faction>0?(edge.R>155&&edge.G>95&&edge.B<65?0:8):(edge.B>150&&edge.G>85&&edge.R<130?0:8);
            var mask=new bool[w,h];
            int left=w,right=-1,top=h,bottom=-1;
            for(int x=side>0?(int)Math.Round(5*scale):0;x<w;x++) {
                int a=h,b=-1,count=0;
                for(int y=(int)(scale*(8+offset));y<Math.Min(h-1,scale*(26+offset));y++) {
                    Color c=image.GetPixel(x+x0,y);
                    bool ink=faction>0?c.R<110&&c.G<78&&c.B<55:c.R>=180&&c.G>=190&&c.B>175;
                    if(!ink)continue;
                    mask[x,y]=true;count++;a=Math.Min(a,y);b=y;
                }
                if(count<6*scale||b-a+1<10*scale||b-a+1>18*scale)continue;
                if(left<w&&x-right>11*scale) {
                    // The faction crest sometimes protrudes into the inner edge.
                    if(side<0||right>7*scale)return -1;
                    left=w;top=h;bottom=-1;
                }
                left=Math.Min(left,x);right=x;top=Math.Min(top,a);bottom=Math.Max(bottom,b);
            }
            if(left<0||right>=w||right-left<8*scale||bottom-top>17*scale)return -1;
            while(left>0&&Column(mask,left-1,top,bottom))left--;
            while(right+1<w&&Column(mask,right+1,top,bottom))right++;
            int amount=Digits(mask,left,top,right,bottom);
            double ratio=(right-left+1.0)/(bottom-top+1);
            if(amount<10||amount>700||ratio<(amount<100?1.02:1.48)||ratio>(amount<100?1.91:2.86))return -1;
            return amount;
        }

        static bool Column(bool[,] mask,int x,int top,int bottom) {
            for(int y=top;y<=bottom;y++)if(mask[x,y])return true;
            return false;
        }

        static int Digits(bool[,] mask,int x0,int y0,int x1,int y1) {
            if(x0<0||x1>=mask.GetLength(0)||x1<x0||y1<=y0)return -1;
            if(ocr==null)ocr=new SoulReader();
            int w=x1-x0+1,h=y1-y0+1;
            int zeros=w<h?2:1;
            using(var box=new Bitmap(w+h*zeros+6,h+6)) {
                using(var g=Graphics.FromImage(box))
                using(var pen=new Pen(Color.White,Math.Max(2,h*.18f))) {
                    g.Clear(Color.Black);
                    // A trailing zero gives short strings enough context for Korean OCR.
                    for(int i=0;i<zeros;i++)g.DrawEllipse(pen,3+w+h*(i+.22f),3+h*.09f,h*.52f,h*.80f);
                }
                for(int x=x0;x<=x1;x++)
                for(int y=y0;y<=y1;y++)if(mask[x,y])box.SetPixel(x-x0+3,y-y0+3,Color.White);
                int amount=ocr.Read(box);
                int factor=zeros==2?100:10;
                if(amount>0&&amount%factor==0)return amount/factor;
            }
            return -1;
        }
        // The small red row begins at a fixed offset from a red icon, below
        // the mint wallet. An absent, faded or occluded row is unknown.
        static int Lum(Color c){return (3*c.R+5*c.G+c.B)/9;}
        static int Haunted(Bitmap image) {
            double scale=image.Width/170.0;
            int mint=0,icon=0;
            for(int x=10;x<100;x+=2)
            for(int y=10;y<=35;y+=2){
                Color c=At(image,scale,x,y);
                if(c.G>=175&&c.B>155&&c.G>c.R+22)mint++;
            }
            if(mint<90)return -1;
            for(int x=19;x<=28;x++)
            for(int y=51;y<=59;y++){
                Color c=At(image,scale,x,y);
                if(c.R>52&&c.R>c.G+10&&c.R>c.B-14)icon++;
            }
            if(icon<40)return -1;
            int start=(int)Math.Round(32.5*scale),limit=(int)Math.Round(84*scale);
            int y0=(int)Math.Round(51*scale),y1=(int)Math.Round(61*scale)-1;
            var mask=new bool[limit,image.Height];
            int floor=0,peak=0;
            for(int x=start;x<start+12*scale;x++){
                floor+=Lum(image.GetPixel(x,(int)(63*scale)));
                if(x-start<8*scale)for(int y=y0;y<=y1;y++)peak=Math.Max(peak,Lum(image.GetPixel(x,y)));
            }
            floor/=(int)Math.Ceiling(12*scale);
            if(peak<floor+16)return -1;
            int threshold=(int)(floor+.47*(peak-floor));
            int left=limit,right=-1,top=y1,bottom=y0;
            for(int x=start;x<limit;x++){
                for(int y=y0;y<=y1;y++){
                    Color c=image.GetPixel(x,y);
                    if(Lum(c)<threshold||c.R<c.G+7||c.R<c.B-18)continue;
                    mask[x,y]=true;
                    left=Math.Min(left,x);right=x;top=Math.Min(top,y);bottom=Math.Max(bottom,y);
                }
                if(right>=0&&x-right>4*scale)break;
            }
            if(left>start+3*scale||right>=limit-1||bottom-top+1<7*scale)return -1;
            // A narrow isolated upright is often read as a letter. Only restore
            // the serif if the complete vertical stem is visible. Require OCR
            // agreement with its shape before allowing a multi-digit warning.
            int stem=0;
            while(left+stem<=right&&Column(mask,left+stem,top,bottom))stem++;
            bool one=stem<=3*scale&&right-left>10*scale;
            if(one) {
                int middle=left+stem/2;
                for(int y=top+1;y<bottom;y++)if(!mask[middle,y])return -1;
                mask[left-1,top+1]=mask[left-1,top+2]=mask[left-2,top+2]=true;
                left-=2;
            }
            int amount=Digits(mask,left,top,right,bottom);
            if(amount<0||(one&&amount.ToString()[0]!='1'))return -1;
            int digits=amount.ToString().Length;
            double width=(right-left+1)/scale;
            return width<digits*5.0||width>digits*10.0?-1:amount;
        }
    }
}
