using System;
using System.IO;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    static D.Bitmap ScoreSample(int h,int left,int right,bool title=true,bool crown=true){
        int w=h*16/9;
        var image=new D.Bitmap(w,h);
        using(var g=D.Graphics.FromImage(image))
        using(var ring=new D.Pen(D.Color.FromArgb(61,63,65),2)){
            g.Clear(D.Color.FromArgb(40,42,43));
            g.TranslateTransform(w/2,0);g.ScaleTransform(h/1080f,h/1080f);
            if(title)for(int i=-4;i<=4;i++)g.FillRectangle(D.Brushes.AntiqueWhite,i*10-3,45,6,15);
            for(int x=-56;x<=56;x+=28)g.DrawEllipse(ring,x-11,79,22,22);
            if(crown){
                g.FillRectangle(D.Brushes.Gray,-5,89,10,5);
                g.FillRectangle(D.Brushes.Gray,-2,86,4,4);
            }
            for(int i=0;i<left;i++)g.FillEllipse(D.Brushes.AntiqueWhite,-67+28*i,79,22,22);
            for(int i=0;i<right;i++)g.FillEllipse(D.Brushes.OrangeRed,45-28*i,79,22,22);
        }
        return image;
    }
    static int ReadScoreCrop(D.Bitmap image){
        var box=BrawlHud.ScoreBox(image.Width,image.Height);
        using(var score=image.Clone(box,D.Imaging.PixelFormat.Format32bppRgb))
            return BrawlHud.CroppedRound(score,image.Height);
    }
    void CheckBrawlHud(){
        Assert(BrawlHud.ScoreBox(1920,1080)==new D.Rectangle(860,0,200,120),"small 1080p score capture");
        foreach(int height in new[]{720,901,1080,1440,2160,4320}){
            int width=(height*16/9)|1;
            var box=BrawlHud.ScoreBox(width,height);
            Assert(box.Top==0&&box.Left+box.Width/2==width/2&&box.Width%2==0&&
                box.Width*box.Height*50<width*height,"small centred score crop "+height);
        }
        using(var clipped=new D.Bitmap(200,113))
            Assert(BrawlHud.CroppedRound(null,1080)==0&&BrawlHud.CroppedRound(clipped,1080)==0,
                "invalid score crop falls back to the full frame");
        foreach(int height in new[]{720,1080,1440,2160})
        for(int left=0;left<=2;left++)for(int right=0;right<=2;right++){
            using(var sample=ScoreSample(height,left,right))
                Assert(BrawlHud.Round(sample)==1+left+right&&ReadScoreCrop(sample)==1+left+right,
                    "full and cropped score dots "+height+" "+left+"/"+right);
        }
        using(var missing=ScoreSample(1080,1,1,false))
        using(var covered=ScoreSample(1080,2,2,true,false))
        using(var invalid=ScoreSample(1080,1,0)){
            Assert(!BrawlHud.Visible(missing)&&!BrawlHud.Visible(covered),"title and crown both required");
            Assert(ReadScoreCrop(missing)==0&&ReadScoreCrop(covered)==0,"obscured score needs full-frame checks");
            using(var g=D.Graphics.FromImage(invalid)){
                g.FillEllipse(D.Brushes.OrangeRed,960+17,79,22,22);
                Assert(!BrawlHud.Visible(invalid),"inner point without outer point");
                g.FillEllipse(D.Brushes.AntiqueWhite,960+45,79,22,22);
                Assert(!BrawlHud.Visible(invalid),"wrong team colour");
            }
        }
        Assert(!BrawlHud.Visible(null),"missing image");
        // Optional public fixtures. No match clock or OCR language required.
        int frames=0;
        var names=new[]{"3860245950","3860253921","3860275398","3860275900",
            "3860308969","3860313141","3860331472","3860335744","slots-1080","slots-1440"};
        int[] expected={0,0,0,0,0,5,2,5,0,0};
        for(int i=0;i<names.Length;i++){
            var path=names[i]+".jpg";
            if(!names[i].StartsWith("slots-"))path=Path.Combine("eventtest",path);
            if(!File.Exists(path))continue;
            using(var image=new D.Bitmap(path))
                Assert(BrawlHud.Round(image)==expected[i]&&ReadScoreCrop(image)==expected[i],"brawl HUD "+names[i]);
            frames++;
        }
        Console.WriteLine("Street Brawl crown and score checks passed, {0} optional HUD samples",frames);
    }
 }
}
