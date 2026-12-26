using System;
using System.IO;
using D=System.Drawing;
using DG=System.Drawing.Drawing2D;

namespace LaneCoach {
 partial class Coach {
    void BonusFixture(D.Bitmap crop,int slot,int number,string id,D.Color color,bool round,bool enhanced){
        int size=number==1?100:80,n=size-6;
        using(var cells=new D.Bitmap(n,n))
        using(var g=D.Graphics.FromImage(crop))
        using(var path=new DG.GraphicsPath())
        using(var border=new D.SolidBrush(color)){
            if(id!=null)ShapeFixture(cells,ShopBook.ById[id],n/2,n/2,n);
            float scale=crop.Height/734f;
            g.TranslateTransform(crop.Width*.5f+(slot-1)*426*scale,(slot==1?220:466)*scale);
            g.ScaleTransform(scale,scale);
            g.TranslateTransform(number==1?-110:-160,number==1?-75:0);
            if(number==1)g.RotateTransform(-20);
            g.SmoothingMode=DG.SmoothingMode.AntiAlias;
            if(round){
                g.FillEllipse(border,-size/2,-size/2,size,size);
                path.AddEllipse(-n/2,-n/2,n,n);
            }else{
                g.FillRectangle(border,-size/2,-size/2,size,size);
                path.AddRectangle(new D.Rectangle(-n/2,-n/2,n,n));
            }
            g.SetClip(path);
            g.FillPath(D.Brushes.DimGray,path);
            if(id!=null)g.DrawImage(cells,-n/2,-n/2,n,n);
            if(enhanced){
                g.ResetClip();
                g.TranslateTransform(n/2-16,n/2-20);
                g.FillPolygon(D.Brushes.DeepSkyBlue,new[]{new D.Point(8,0),new D.Point(15,9),new D.Point(11,9),
                    new D.Point(11,19),new D.Point(5,19),new D.Point(5,9),new D.Point(0,9)});
            }
        }
    }
    void CheckDraftBonusIcons(){
        var orange=D.Color.FromArgb(236,151,25);
        var green=D.Color.FromArgb(123,186,29);
        var violet=D.Color.FromArgb(206,144,255);
        Assert(QuickBuy.ReadBonusIcon(null,0,1)==null,"missing bonus crop");
        foreach(int h in new[]{490,612,734,979,1468})using(var crop=new D.Bitmap(h*1920/734,h)){
            using(var g=D.Graphics.FromImage(crop))g.Clear(D.Color.FromArgb(28,26,24));
            BonusFixture(crop,0,2,"2163598980",green,false,false);
            BonusFixture(crop,0,1,"2739107182",orange,false,true);
            BonusFixture(crop,1,1,null,violet,false,false);
            BonusFixture(crop,2,1,"2922054143",violet,true,false);
            DraftBonus first=QuickBuy.ReadBonusIcon(crop,0,1),second=QuickBuy.ReadBonusIcon(crop,0,2);
            Assert(first!=null&&first.Id==2739107182&&first.Enhanced,"tilted bonus and enhancement "+h);
            Assert(second!=null&&second.Id==2163598980&&!second.Enhanced,"overlapping second bonus "+h);
            var unknown=QuickBuy.ReadBonusIcon(crop,1,1);
            Assert(unknown!=null&&unknown.Id==0&&!unknown.Enhanced,"border without matching name "+h);
            Assert(QuickBuy.ReadBonusIcon(crop,1,2)==null,"no second bonus "+h);
            BonusFixture(crop,1,2,"2163598980",green,true,true);
            var up=QuickBuy.ReadBonusIcon(crop,1,2);
            Assert(up!=null&&up.Enhanced,"second bonus with visible arrow "+h);
            var active=QuickBuy.ReadBonusIcon(crop,2,1);
            Assert(active!=null&&active.Id==2922054143&&!active.Enhanced,"round bonus "+h);
        }
        using(var crop=new D.Bitmap(1920,734)){
            BonusFixture(crop,1,1,"2739107182",D.Color.SlateGray,false,false);
            Assert(QuickBuy.ReadBonusIcon(crop,1,1)==null,"icon without a category rim");
            using(var g=D.Graphics.FromImage(crop))g.Clear(orange);
            Assert(QuickBuy.ReadBonusIcon(crop,1,2)==null,"solid orange patch");
        }
        // A tilted bonus is only about two pixels thick after downsampling.
        // Both a faint outline alone and an icon without its rim must fail.
        using(var source=new D.Bitmap(1920,734)){
            using(var g=D.Graphics.FromImage(source))g.Clear(D.Color.FromArgb(28,26,24));
            var muted=D.Color.FromArgb(201,128,22);
            BonusFixture(source,0,1,"1439347412",muted,false,false);
            BonusFixture(source,1,1,null,muted,false,false);
            BonusFixture(source,2,1,"1439347412",D.Color.SlateGray,false,false);
            foreach(int h in new[]{490,522})using(var low=new D.Bitmap(source,h*1920/734,h)){
                var found=QuickBuy.ReadBonusIcon(low,0,1);
                Assert(found!=null&&found.Id==1439347412&&!found.Enhanced,"faint tilted bonus "+h);
                Assert(QuickBuy.ReadBonusIcon(low,1,1)==null&&QuickBuy.ReadBonusIcon(low,2,1)==null,
                    "require both a faint rim and a strong icon "+h);
            }
        }
        int tested=0;
        foreach(string file in new[]{"draft-1.jpg","draft-2.jpg","draft-6.jpg"}){
            if(!File.Exists(file))continue;
            using(var screen=new D.Bitmap(file)){
                int top=(int)(screen.Height*.16),height=(int)(screen.Height*.84)-top;
                using(var crop=screen.Clone(new D.Rectangle(0,top,screen.Width,height),D.Imaging.PixelFormat.Format32bppRgb)){
                    for(int i=0;i<3;i++)for(int j=1;j<=2;j++)
                        Assert(QuickBuy.ReadBonusIcon(crop,i,j)==null,"no bonus in "+file);
                }
            }
            tested++;
        }
        Console.WriteLine("Bonus icons, enhancement, partial overlap and {0} optional negative samples passed",tested);
    }
 }
}
