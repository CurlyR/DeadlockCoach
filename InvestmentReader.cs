using System;
using System.Drawing;

namespace LaneCoach {
 // heroes.vdata m_MapModCostBonuses, ClientVersion 6961. Bonuses are
 // cumulative. Each segment occupies its own percentage of the gauge.
 internal static class InvestmentTable {
    internal static readonly int[] Costs={800,1600,2400,3200,4800,6400,8000,11200,16000,22400,28800};
    static readonly int[] levels={7,14,22,30,39,48,58,68,78,89,100};
    static readonly int[,] values={
        {9,12,15,18,46,54,62,74,86,100,115}, // weapon damage %
        {7,11,15,19,38,45,52,59,66,75,100}, // spirit power
        {9,12,15,20,38,42,46,50,54,60,66}   // health %
    };
    internal static int Bonus(int category,int tier){return values[category,tier-1];}
    internal static int Tier(int filled,int length){
        if(length<=0||filled<=0||filled>length)return -1;
        // Allow a single raster pixel at a threshold. Between thresholds
        // the next bonus has not been earned yet.
        for(int i=levels.Length-1;i>=0;i--)
            if((filled+1)*100>=levels[i]*length)return i+1;
        return -1;
    }
 }

 internal sealed class InvestmentRead {
    internal Rectangle Card;
    internal int Category,Tier;
    internal bool Same(InvestmentRead other){
        return other!=null&&Category==other.Category&&Tier==other.Tier&&Card==other.Card;
    }
 }

 internal sealed class InvestmentReader {
    readonly Bitmap image;
    readonly Rectangle area;
    readonly double scale;
    InvestmentReader(Bitmap crop,Rectangle region,int height){
        image=crop;area=region;scale=height/1080.0;
    }
    int Px(int n){return (int)Math.Round(n*scale);}
    internal static Rectangle Box(int w,int h){
        if(h<720||h>4320||w<h)return Rectangle.Empty;
        double s=h/1080.0;
        return Rectangle.FromLTRB((int)(610*s),(int)(140*s),Math.Min(w,(int)(1140*s)),(int)(1060*s));
    }
    internal static InvestmentRead Read(Bitmap crop,Rectangle region,int height,InvestmentRead showing=null){
        if(crop==null||region.IsEmpty||crop.Size!=region.Size||height<720||height>4320)return null;
        return new InvestmentReader(crop,region,height).Find(showing);
    }
    static bool Header(Color c){
        return Math.Abs(c.R-17)<=4&&Math.Abs(c.G-20)<=4&&Math.Abs(c.B-14)<=4;
    }
    static bool Black(Color c){return c.R<9&&c.G<9&&c.B<9;}
    InvestmentRead Find(InvestmentRead showing){
        // Search at low resolution. A flat header on a black body with a
        // narrow neutral gauge is distinctive even without localized OCR.
        int step=Px(16);
        for(int y=step;y<image.Height-Px(286);y+=step)
        for(int x=Px(98);x<image.Width-Px(163);x+=step){
            if(!Header(image.GetPixel(x,y))||Header(image.GetPixel(x-step,y)))continue;
            int left=x;
            while(left>0&&Header(image.GetPixel(left-1,y)))left--;
            left-=Px(2);
            if(left<Px(92)||left+Px(200)>image.Width)continue;
            int top=y,mid=left+Px(25);
            while(top>0&&Header(image.GetPixel(mid,top-1)))top--;
            top-=Px(2);
            if(top<0||top+Px(345)>image.Height)continue;
            var found=Inspect(left,top,showing);
            if(found!=null)return found;
        }
        return null;
    }
    int Category(int left,int top){
        // The adjacent native stat panel is amber, purple or olive.
        // Do not use the local player's portrait while spectating.
        int[] votes=new int[3];
        for(int y=12;y<=48;y+=6)
        for(int x=15;x<=90;x+=5){
            var p=image.GetPixel(left-Px(x),top+Px(y));
            if(p.R>135||p.G>135||p.B>135)continue;
            if(p.R-p.G>=11&&p.G>=p.B&&p.R-p.B>=16)votes[0]++;
            else if(p.B-p.G>=11&&p.B>=p.R-5)votes[1]++;
            else if(p.G-p.B>=11&&Math.Abs(p.R-p.G)<10)votes[2]++;
        }
        for(int i=0;i<3;i++)if(votes[i]>=65)return i;
        return -1;
    }
    InvestmentRead Inspect(int left,int top,InvestmentRead showing){
        for(int x=8;x<=44;x+=12){
            if(!Header(image.GetPixel(left+Px(x),top+Px(18)))||
               !Header(image.GetPixel(left+Px(x),top+Px(54))))return null;
        }
        int category=Category(left,top);
        if(category<0)return null;
        var card=new Rectangle(area.X+left+Px(51),area.Y+top+Px(7),Px(142),Px(331));
        // Layered windows can appear in screen copies. Only skip the text
        // region occupied by our already verified card, never the gauge.
        bool covered=showing!=null&&showing.Card==card&&Header(image.GetPixel(left+Px(53),top+Px(97)))&&
            Header(image.GetPixel(left+Px(53),top+Px(250)));
        for(int y=68;y<338;y+=7){
            if(!Black(image.GetPixel(left+Px(7),top+Px(y)))||
               !Black(image.GetPixel(left+Px(47),top+Px(y)))||
               !Black(image.GetPixel(left+Px(194),top+Px(y))))return null;
        }
        if(!covered){
            for(int y=10;y<337;y+=3)
            for(int x=53;x<192;x+=3){
                var p=image.GetPixel(left+Px(x),top+Px(y));
                if((y<57&&!Header(p))||(y>65&&!Black(p)))return null;
            }
        }
        int tier;
        if(!Gauge(left,top,out tier))return null;
        return new InvestmentRead{Card=card,Category=category,Tier=tier};
    }
    bool Gauge(int left,int top,out int tier){
        tier=-1;
        int start=top+Px(77),end=top+Px(330);
        int edges=0,filled=0,stride=Px(8);
        for(int y=start;y<end;y++){
            // Check the 30px track border against the black gutters.
            if(y%stride==0){
                bool line=false;
                for(int dx=-1;dx<=1;dx++){
                    var c=image.GetPixel(left+Px(12)+dx,y);
                    if(c.G>=25&&c.G<=90&&Math.Abs(c.R-c.B)<10)line=true;
                }
                if(line)edges++;
            }
            int lit=0;
            for(int x=21;x<=33;x+=6){
                var c=image.GetPixel(left+Px(x),y);
                if(Black(c))continue;
                // A populated game tooltip has a coloured bar. Never
                // replace its contents or turn an unknown fill into zero.
                if(c.G>100||Math.Abs(c.R-c.B)>20||Math.Abs(c.G-c.B)>12)return false;
                if(c.G>=32)lit++;
            }
            if(lit>=2)filled++;
            else if(filled>1&&y<end-2)return false;
        }
        if(edges<20)return false;
        tier=InvestmentTable.Tier(filled,end-start);
        return true;
    }
 }
}
