using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LaneCoach {
 sealed partial class QuickBuy {
    // citadel_item_draft_option.css: the two badges are children of the
    // option. The option owns the border colour, not necessarily the bonus.
    const int BonusTile=160;
    static byte BonusBorder(int r,int g,int b,int limit){
        if((r-236)*(r-236)+(g-151)*(g-151)+(b-25)*(b-25)<limit)return 1;
        if((r-123)*(r-123)+(g-186)*(g-186)+(b-29)*(b-29)<limit)return 2;
        if((r-206)*(r-206)+(g-144)*(g-144)+(b-255)*(b-255)<limit)return 3;
        return 0;
    }
    struct BorderProbe {
        public int Center,Inner,Outer;
        static int Offset(double x,double y){
            return (int)Math.Floor(x)+BonusTile*(int)Math.Floor(y);
        }
        public BorderProbe(double x,double y,double radius){
            Center=Offset(x*(radius-1.5),y*(radius-1.5));
            Inner=Offset(x*(radius-6),y*(radius-6));
            Outer=Offset(x*(radius+4),y*(radius+4));
        }
    }
    static BorderProbe[] BonusRim(int radius,bool circle){
        var rim=new BorderProbe[52];
        for(int i=0;i<13;i++){
            double f=(i-6)/7.0,t=f*Math.PI/4;
            double x=circle?Math.Cos(t):1,y=circle?Math.Sin(t):f;
            for(int side=0;side<4;side++){
                rim[side*13+i]=new BorderProbe(x,y,radius);
                double previous=x;x=-y;y=previous;
            }
        }
        return rim;
    }
    static readonly BorderProbe[][] bonusRims={
        BonusRim(50,false),BonusRim(50,true),BonusRim(40,false),BonusRim(40,true)
    };
    bool FindBonus(int number,int limit,out int cx,out int cy,out bool circle,out int support){
        var border=new byte[BonusTile*BonusTile];
        for(int i=0;i<border.Length;i++)
            border[i]=BonusBorder(data[4*i+2],data[4*i+1],data[4*i],limit);
        cx=cy=80;circle=false;support=0;
        int best=0;
        for(int shape=0;shape<2;shape++){
            var rim=bonusRims[(number-1)*2+shape];
            for(int y=76;y<=84;y++)for(int x=76;x<=84;x++)for(int color=1;color<=3;color++){
                int p=y*BonusTile+x,hits=0,sides=0,thin=0;
                for(int side=0;side<4;side++){
                    int count=0;
                    for(int i=0;i<13;i++){
                        var q=rim[side*13+i];
                        if(border[p+q.Center]!=color)continue;
                        count++;
                        if(border[p+q.Outer]!=color&&border[p+q.Inner]!=color)thin++;
                    }
                    if(count>=8)sides++;
                    hits+=count;
                }
                // One edge may overlap the other badge. A filled patch or
                // a part of the main item's large halo is insufficient.
                if(hits>support)support=hits;
                if(sides<3||hits<34||thin<20)continue;
                int score=4*hits+thin-Math.Abs(x-80)-Math.Abs(y-80);
                if(score<=best)continue;
                best=score;cx=x;cy=y;circle=shape!=0;
            }
        }
        return best>0;
    }
    bool BonusArrow(int x,int y){
        // The enhanced overlay is a 16 x 20 cyan arrow, bottom right.
        // Require the tip, both shoulders and a narrower stem.
        int tip=0,left=0,right=0,stem=0,outside=0;
        for(int j=0;j<20;j++)for(int i=0;i<16;i++){
            int p=4*((y+j)*BonusTile+x+i);
            int b=data[p],g=data[p+1],r=data[p+2];
            if(b<190||g<162||b<g+5||g<r+50)continue;
            bool middle=i>=5&&i<=10;
            if(j<5&&middle)tip++;
            if(j>=5&&j<12&&!middle){if(i<5)left++;else right++;}
            if(j>=12){if(middle)stem++;else outside++;}
        }
        return tip>=6&&left>=5&&right>=5&&stem>=12&&outside<=10;
    }
    // Active items are circular. Compare only the fully visible cells,
    // centring and normalising both vectors over this same smaller area.
    static int[] RoundInterior(){
        var cells=new System.Collections.Generic.List<int>();
        int i=0;
        for(int y=0;y<12;y++)for(int x=0;x<12&&x-y<=6;x++){
            if((x-5.5)*(x-5.5)+(y-5.5)*(y-5.5)<=26)cells.Add(i);
            i++;
        }
        return cells.ToArray();
    }
    static readonly int[] roundCells=RoundInterior();
    void RankRoundIcon(ShopItem[] catalog,ref ShopItem best,ref double high,ref double second){
        double sum=0,norm=0;
        foreach(int i in roundCells){sum+=vector[i];norm+=vector[i]*vector[i];}
        int n=roundCells.Length;
        norm-=sum*sum/n;
        if(norm<.02)return;
        foreach(var item in catalog){
            double total=0,length=0,dot=0;
            foreach(int i in roundCells){
                double v=item.Features[i];
                total+=v;length+=v*v;dot+=vector[i]*v;
            }
            length-=total*total/n;
            if(length<.02)continue;
            double score=(dot-total*sum/n)/Math.Sqrt(length*norm);
            if(score>high){
                if(best!=item)second=high;
                high=score;best=item;
            }else if(best!=item&&score>second)second=score;
        }
    }
    DraftBonus BonusMatch(int number,bool reduced){
        int x,y,support;bool circle;
        bool faint=!FindBonus(number,51*51,out x,out y,out circle,out support);
        // At low resolutions the tilted rim blends with the background.
        // Retry only a partially visible first rim, still requiring all its
        // geometry and a stronger icon match before reporting any reward.
        if(faint&&(!reduced||number!=1||support<12||
            !FindBonus(number,69*69,out x,out y,out circle,out support)))return null;
        int size=number==1?100:80;
        var bonus=new DraftBonus();
        // Raster rounding can shift the overlay by one pixel. If an active
        // item's circular clip hides part of the arrow, keep it unconfirmed.
        for(int j=-1;j<=1&&!bonus.Enhanced;j++)for(int i=-1;i<=1;i++)
            if(BonusArrow(x+size/2-19+i,y+size/2-23+j)){bonus.Enhanced=true;break;}
        ShopItem best=null;double high=0,second=0;
        for(int dx=-2;dx<=2;dx+=2)for(int dy=-2;dy<=2;dy+=2)
        for(int extent=size-10;extent<=size;extent+=2){
            if(!Feature((x+dx)/160.0,(160-y-dy)/160.0,extent/160.0))continue;
            if(circle)RankRoundIcon(ShopBook.All,ref best,ref high,ref second);
            else Rank(ref best,ref high,ref second);
        }
        if(faint&&(best==null||high<.88||high-second<.15))return null;
        if(best!=null&&high>=.79&&high-second>=.09)uint.TryParse(best.Id,out bonus.Id);
        return bonus;
    }
    internal static DraftBonus ReadBonusIcon(Bitmap crop,int slot,int number){
        if(crop==null||crop.Width<400||crop.Height<200||slot<0||slot>2||number<1||number>2)return null;
        float scale=crop.Height/734f;
        float x=crop.Width*.5f+((slot-1)*426-(number==1?110:160))*scale;
        float y=((slot==1?220:466)-(number==1?75:0))*scale;
        if(x<70*scale||x+70*scale>crop.Width||y<70*scale||y+70*scale>crop.Height)return null;
        using(var tile=new Bitmap(BonusTile,BonusTile)){
            using(var g=Graphics.FromImage(tile)){
                g.InterpolationMode=InterpolationMode.Bilinear;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.TranslateTransform(80,80);
                if(number==1)g.RotateTransform(20);
                g.DrawImage(crop,new RectangleF(-80,-80,160,160),
                    new RectangleF(x-80*scale,y-80*scale,160*scale,160*scale),GraphicsUnit.Pixel);
            }
            return new QuickBuy(tile,BonusTile).BonusMatch(number,scale<1);
        }
    }
 }
}
