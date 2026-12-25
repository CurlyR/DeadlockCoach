using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using D=System.Drawing;
using PixelFormat=System.Drawing.Imaging.PixelFormat;

namespace LaneCoach {
 partial class Coach {
    static D.Bitmap InvestmentSample(int category,int filled){
        var panel=new D.Bitmap(1920,1080);
        using(var g=D.Graphics.FromImage(panel))
        using(var sheet=new D.SolidBrush(category==0?D.Color.FromArgb(72,53,22):
                category==1?D.Color.FromArgb(72,40,95):D.Color.FromArgb(56,55,28)))
        using(var heading=new D.SolidBrush(D.Color.FromArgb(17,20,14)))
        using(var frame=new D.Pen(D.Color.FromArgb(61,61,61)))
        using(var fill=new D.SolidBrush(D.Color.FromArgb(56,63,65))){
            g.Clear(D.Color.SlateGray);
            g.FillRectangle(sheet,285,596,520,438);
            g.FillRectangle(D.Brushes.Black,805,596,200,345);
            g.FillRectangle(heading,807,598,196,59);
            g.DrawRectangle(frame,817,672,29,254);
            if(filled>0)g.FillRectangle(fill,818,926-filled,28,filled);
        }
        return panel;
    }
    static InvestmentRead ReadInvestmentFrame(D.Bitmap frame,InvestmentRead prior=null){
        var box=InvestmentReader.Box(frame.Width,frame.Height);
        using(var crop=frame.Clone(box,PixelFormat.Format32bppRgb))
            return InvestmentReader.Read(crop,box,frame.Height,prior);
    }
    void CheckInvestment(){
        Assert(InvestmentTable.Bonus(0,5)==46&&InvestmentTable.Bonus(1,11)==100&&
            InvestmentTable.Bonus(2,8)==50&&InvestmentTable.Costs[7]==11200,"cumulative investment amounts");
        Assert(InvestmentTable.Tier(0,253)==-1&&InvestmentTable.Tier(254,253)==-1&&
            InvestmentTable.Tier(163,253)==7,"no fabricated or premature bonus");
        int[] percentages={7,14,22,30,39,48,58,68,78,89,100};
        for(int i=0;i<percentages.Length;i++){
            using(var frame=InvestmentSample(i%3,(int)Math.Round(253*percentages[i]/100.0))){
                var r=ReadInvestmentFrame(frame);
                Assert(r!=null&&r.Category==i%3&&r.Tier==i+1,"stat category and gauge "+i);
            }
        }
        InvestmentRead health;
        using(var frame=InvestmentSample(2,172)){
            health=ReadInvestmentFrame(frame);
            Assert(health.Card==new D.Rectangle(856,603,142,331),"inside the empty area, beside the original gauge");
            using(var g=D.Graphics.FromImage(frame))g.FillRectangle(D.Brushes.White,870,710,95,16);
            Assert(ReadInvestmentFrame(frame)==null&&ReadInvestmentFrame(frame,health)==null,"leave native stats alone");
            using(var g=D.Graphics.FromImage(frame))
            using(var background=new D.SolidBrush(D.Color.FromArgb(16,20,17))){
                g.FillRectangle(background,health.Card);
                g.FillRectangle(D.Brushes.White,870,710,95,16);
            }
            Assert(health.Same(ReadInvestmentFrame(frame,health)),"own overlay cannot cause a hide/show loop");
            using(var g=D.Graphics.FromImage(frame))g.FillRectangle(D.Brushes.LawnGreen,818,754,28,172);
            Assert(ReadInvestmentFrame(frame,health)==null,"native coloured gauge replaces overlay");
        }
        using(var frame=InvestmentSample(1,0)){
            Assert(ReadInvestmentFrame(frame).Tier==-1,"empty track gets a reference table only");
            using(var g=D.Graphics.FromImage(frame))g.FillRectangle(D.Brushes.Black,812,670,40,262);
            Assert(ReadInvestmentFrame(frame)==null,"black rectangle without a gauge");
        }
        var c=new Coach();c.Init(false);c.SetOverlay(true);c.tabHeld=true;
        try{
            Assert(!c.ConfirmInvestment(health,1)&&c.ConfirmInvestment(health,1.15),"two matching reads");
            c.tabHeld=false;Assert(!c.ConfirmInvestment(health,1.3),"release Tab");
            c.tabHeld=true;Assert(!c.ConfirmInvestment(health,1.45),"do not revive old hover");
            c.SetOverlay(false);Assert(!c.ConfirmInvestment(health,1.6),"respect overlay toggle");
            c.SetOverlay(true);c.draftMode.SelectedIndex=1;
            Assert(!c.ConfirmInvestment(health,2),"no Brawl overlay");
            var row=new StackPanel{Orientation=Orientation.Horizontal};
            for(int k=0;k<3;k++)row.Children.Add(c.InvestmentCard(k,k==2?8:k==0?11:-1));
            c.RenderShot(row,426,331,"tab-investments");
            c.RenderShot(c.InvestmentCard(2,8),142,331,"tab-vitality");
        }finally{c.win.Close();}
        var sample=Environment.GetEnvironmentVariable("COACH_INVESTMENT_SAMPLE");
        if(!String.IsNullOrEmpty(sample)){
            using(var image=new D.Bitmap(sample)){
                Assert(health.Same(ReadInvestmentFrame(image)),"native Vitality panel position and bonus");
                foreach(int h in new[]{720,768,900,1080,1200,1440,2160}){
                    using(var screen=new D.Bitmap(image,h*16/9,h)){
                        var r=ReadInvestmentFrame(screen);
                        Assert(r!=null&&r.Category==2&&r.Tier==8&&Math.Abs(r.Card.Left-856*h/1080.0)<2.5&&
                            Math.Abs(r.Card.Top-603*h/1080.0)<2.5,"scaled investment tooltip "+h);
                    }
                }
            }
            Console.WriteLine("Optional Tab screenshot passed at seven sizes: Vitality tier 8");
        }
        int samples=0;
        if(Directory.Exists("eventtest"))foreach(string path in Directory.GetFiles("eventtest","*.jpg")){
            using(var frame=new D.Bitmap(path))Assert(ReadInvestmentFrame(frame)==null,"no bonus panel during combat");
            samples++;
        }
        Console.WriteLine("Tab investment tiers, colour, overlay, cancellation and {0} optional negatives passed",samples);
    }
 }
}
