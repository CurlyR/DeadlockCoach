using System;
using System.Drawing;

namespace LaneCoach {
 // The Street Brawl score strip has a centre crown between two pairs of
 // dots. The small "First to 3" subtitle is hidden once play begins.
 internal static class BrawlHud {
    sealed class Strip {
        readonly Bitmap image;
        readonly double scale;
        internal Strip(Bitmap source,int clientHeight){image=source;scale=clientHeight/1080.0;}
        Color Pixel(int x,int y){
            return image.GetPixel(image.Width/2+(int)Math.Floor((x+.5)*scale),(int)((y+.5)*scale));
        }
        int Light(int x,int y){
            var c=Pixel(x,y);
            return (2*c.R+c.G+c.B)/4;
        }
        // Require light title lettering on both sides of the centre. A
        // clock, or the coloured team soul totals in other modes, won't do.
        internal bool Title(){
            for(int side=-1;side<=1;side+=2){
                int ink=0;
                for(int y=42;y<=66;y+=2)for(int x=10;x<=48;x+=2){
                    var c=Pixel(x*side,y);
                    if(c.R>157&&c.G>145&&c.B>113&&c.G-c.R<27&&c.B-c.R<30)ink++;
                }
                if(ink<16||ink>222)return false;
            }
            return true;
        }
        internal int Crown(){
            int best=0,at=0;
            // Different language fonts and line heights shift the strip.
            for(int y=80;y<=100;y++){
                int left=Light(-4,y),right=Light(3,y);
                int middle=(Light(-1,y)+Light(0,y))/2;
                int top=(Light(-1,y-2)+Light(0,y-2))/2;
                int background=(Light(-8,y)+Light(7,y)+Light(0,y-7)+Light(0,y+7))/4;
                int contrast=(left+right+middle+top)/4-background;
                if(background>145||contrast<26||contrast>117||contrast<=best)continue;
                if(Math.Min(Math.Min(left,right),Math.Min(middle,top))<background+14)continue;
                if(top-(Light(-5,y-3)+Light(4,y-3))/2<10)continue;
                if(Math.Abs(left-right)>43)continue;
                best=contrast;at=y;
            }
            return at;
        }
        static int Fill(Color c){
            if(c.R>=172&&c.G>=156&&c.B>=126&&c.G-c.R<=15&&c.B-c.R<=16)return -1;
            if(c.R>=160&&c.R-c.G>=80&&c.R-c.B>=103&&c.G<130)return 1;
            return 0;
        }
        // A partially covered dot is unknown. Never interpret it as an
        // unfilled slot, since this would move the round backwards.
        internal int Point(int side,int index,int y,out bool ring){
            ring=false;
            int x=side*28*index,hits=0,dark=0;
            for(int dy=-6;dy<=6;dy+=3)for(int dx=-6;dx<=6;dx+=3){
                Color c=Pixel(x+dx,y+dy);
                if(Fill(c)==side)hits++;
                else if(Fill(c)==0&&c.R<155&&c.G<151&&c.B<190)dark++;
            }
            if(hits>=21){
                if(Fill(Pixel(x-14,y))==side||Fill(Pixel(x+14,y))==side||
                   Fill(Pixel(x,y-14))==side||Fill(Pixel(x,y+14))==side)return -1;
                return 1;
            }
            if(dark<23)return -1;
            int edges=0;
            for(int dir=-1;dir<=1;dir+=2){
                int vertical=0,horizontal=0;
                for(int r=9;r<=12;r++){
                    vertical=Math.Max(vertical,Light(x,y+r*dir));
                    horizontal=Math.Max(horizontal,Light(x+r*dir,y));
                }
                if(vertical-Light(x,y+dir*6)>=5)edges++;
                if(horizontal-Light(x+dir*6,y)>=5)edges++;
            }
            ring=edges>=2;
            return 0;
        }
    }
    // The furthest probes are x +/-70 and y 114 at 1080p. Keep the
    // crop even so its centre matches the full client, also at odd widths.
    static Size ScoreSize(int height){
        int half=(int)Math.Ceiling(100.0*height/1080);
        return new Size(2*half,(int)Math.Ceiling(120.0*height/1080));
    }
    internal static Rectangle ScoreBox(int width,int height){
        if(height<540||width<height)return Rectangle.Empty;
        var size=ScoreSize(height);
        return new Rectangle(width/2-size.Width/2,0,size.Width,size.Height);
    }
    // The score and clock are present during combat too. Look for the
    // separate "Round begins in" caption above the coach's overlay.
    internal static Rectangle CountdownBox(int width,int height){
        double scale=height/1080.0;
        int w=(int)Math.Round(228*scale);
        return new Rectangle(width-w-w/2,(int)Math.Round(45*scale),w,(int)Math.Round(38*scale));
    }
    internal static bool CountdownVisible(Bitmap caption){
        if(caption==null||caption.Width<110||caption.Height<18)return false;
        // The regular item wheel can shift the caption to the right.
        // Try a second alignment inside the same captured strip.
        return CaptionAt(caption,114)||CaptionAt(caption,138);
    }
    static bool CaptionAt(Bitmap caption,int center){
        // Require several text strokes across the full line, with clear
        // space above and below. Reject a large number or FPS counter alone.
        int lines=0,inside=0,outside=0;
        var columns=new int[4];
        for(int y=-18;y<=18;y+=2){
            int hits=0,runs=0,streak=0,widest=0;
            for(int x=-88;x<88;x+=2){
                Color c=caption.GetPixel((center+x)*caption.Width/228,(19+y)*caption.Height/38);
                if(c.R<148||c.G<130||c.B<96||c.R<c.G-6||c.G<c.B-7||c.R-c.G>=53||c.G-c.B>=64){
                    streak=0;continue;
                }
                if(++streak==2)runs++;
                widest=Math.Max(widest,streak);
                if(Math.Abs(y)<=10){inside++;columns[(x+88)/44]++;hits++;}
                if(Math.Abs(y)>=14)outside++;
            }
            if(hits>=18&&runs>=5&&widest<=19)lines++;
        }
        foreach(int count in columns)if(count<15)return false;
        return inside>=165&&inside<=740&&outside<90&&lines>=5;
    }
    internal static int CroppedRound(Bitmap crop,int clientHeight){
        if(crop==null||clientHeight<540||crop.Size!=ScoreSize(clientHeight))return 0;
        return ReadScore(new Strip(crop,clientHeight));
    }
    internal static int Round(Bitmap image){
        if(image==null||image.Height<540||image.Width<image.Height)return 0;
        return ReadScore(new Strip(image,image.Height));
    }
    static int ReadScore(Strip strip){
        if(!strip.Title())return 0;
        int y=strip.Crown();
        if(y==0)return 0;
        int wins=0,rings=0;
        for(int side=-1;side<=1;side+=2){
            bool a,b;
            int outer=strip.Point(side,2,y,out a),inner=strip.Point(side,1,y,out b);
            if(outer<0||inner<0||inner>outer)return 0;
            wins+=outer+inner;
            rings+=(a?1:0)+(b?1:0);
        }
        return wins==0&&rings<3?0:wins+1;
    }
    internal static bool Visible(Bitmap image){return Round(image)>0;}
 }
}
