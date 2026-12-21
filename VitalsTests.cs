using D=System.Drawing;

namespace LaneCoach {
    partial class Coach {
        void CheckVitalsReader() {
            var blank=new VitalsSample();
            Assert(blank.Health==-1&&blank.Unsecured==-1&&blank.Allies==-1&&blank.Enemies==-1,
                   "missing vitals are unknown");
            using(var teams=new D.Bitmap(212,36))
            using(var wallet=new D.Bitmap(170,75))
            using(var gauge=new D.Bitmap(140,290)) {
                VitalsReader.Measure(blank,teams,wallet,gauge);
                Assert(blank.Health==-1&&blank.Unsecured==-1&&blank.Allies==-1&&blank.Enemies==-1,
                       "blank HUD cannot generate warnings");
                using(var g=D.Graphics.FromImage(teams))g.Clear(D.Color.FromArgb(80,117,196));
                using(var g=D.Graphics.FromImage(wallet)) {
                    g.Clear(D.Color.Black);
                    g.FillRectangle(D.Brushes.Aquamarine,10,8,90,26);
                    g.FillRectangle(D.Brushes.IndianRed,19,51,10,9);
                }
                VitalsReader.Measure(blank,teams,wallet,gauge);
                Assert(blank.Allies==-1&&blank.Enemies==-1&&blank.Unsecured==-1,
                       "unpaired teams and missing red digits");
            }
            foreach(int height in new[]{720,1080,1440,2160})
            foreach(int percent in new[]{15,35,65,90,100}) {
                float scale=height/1080f;
                using(var gauge=new D.Bitmap((int)System.Math.Round(140*scale),(int)System.Math.Round(290*scale))) {
                    using(var g=D.Graphics.FromImage(gauge))
                    using(var edge=new D.Pen(D.Color.FromArgb(21,36,5),7)) {
                        g.ScaleTransform(scale,scale);
                        g.Clear(D.Color.FromArgb(50,50,50));
                        g.FillRectangle(D.Brushes.BlanchedAlmond,0,percent==100?0:36+(100-percent)*2.39f,140,290);
                        g.DrawLine(edge,18,45,103,280);
                    }
                    int read=VitalsReader.Gauge(gauge);
                    Assert(System.Math.Abs(read-percent)<=3,"slanted health gauge "+height+"="+percent+" got "+read);
                }
            }
        }
    }
}
