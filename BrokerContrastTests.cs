using System;
using System.Linq;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckBrokerContrast(){
        using(var crop=new D.Bitmap(1920,734))
        using(var shade=new D.SolidBrush(D.Color.FromArgb(175,D.Color.Black))){
            // A tooltip dims the top of Gingerbread Man or Sugar Cookie.
            // Both the full tile and circular interior miss their usual cutoffs.
            foreach(uint id in new uint[]{2238059955,1883017096}){
                var item=QuickBuy.BrokerShapes.Single(it=>it.Id==id.ToString());
                ShapeFixture(crop,item,960,230,132);
                using(var g=D.Graphics.FromImage(crop))g.FillRectangle(shade,880,150,160,40);
                Assert(QuickBuy.DraftIcon(crop,1,draftNames,true,true)==id,"Broker under a translucent band "+id);
            }
            using(var g=D.Graphics.FromImage(crop)){
                g.Clear(D.Color.Gray);
                for(int y=150;y<310;y+=24)g.FillRectangle(shade,880,y,160,12);
            }
            Assert(QuickBuy.DraftIcon(crop,1,draftNames,true,true)==0,"horizontal bands alone are not an item");
            using(var g=D.Graphics.FromImage(crop))g.FillRectangle(D.Brushes.Black,880,150,160,160);
            Assert(QuickBuy.DraftIcon(crop,1,draftNames,true,true)==0,"fully covered Broker icon");
        }
        Console.WriteLine("Broker contrast and occlusion checks passed");
    }
 }
}
