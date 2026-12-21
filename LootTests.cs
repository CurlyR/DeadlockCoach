using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckLoot(){
        Assert(BridgeReader.Find(null)==0,"missing minimap");
        foreach(int size in new[]{280,421,562,842}){
            using(var map=new D.Bitmap(size,size))
            using(var rim=new D.SolidBrush(D.Color.FromArgb(79,147,117)))
            using(var icon=new D.SolidBrush(D.Color.FromArgb(144,241,203))){
                using(var g=D.Graphics.FromImage(map)){
                    g.Clear(D.Color.Black);g.ScaleTransform(size/424f,size/424f);
                    g.FillEllipse(icon,133,199,20,20);
                    g.FillEllipse(rim,273,203,20,20);
                }
                Assert(BridgeReader.Find(map)==0,"reject solid dots "+size);
                using(var g=D.Graphics.FromImage(map)){
                    g.ScaleTransform(size/424f,size/424f);
                    foreach(int x in new[]{143,283}){
                        int y=x==143?209:213;
                        g.FillEllipse(rim,x-10,y-10,21,21);
                        g.FillEllipse(D.Brushes.Black,x-6,y-6,13,13);
                        g.FillEllipse(icon,x-3,y-3,7,7);
                    }
                }
                Assert(BridgeReader.Find(map)==3,"separate bridge badges "+size);
            }
        }
        int tested=0;
        string[] files={"3860245950","3860253921","3860275398","3860275900","3860308969"};
        int[] expected={2,0,0,0,1};
        for(int i=0;i<files.Length;i++){
            string path=Path.Combine("wavetest",files[i]+".png");
            if(!File.Exists(path))continue;
            using(var crop=new D.Bitmap(path))
                Assert(BridgeReader.Find(crop)==expected[i],"bridge fixture "+files[i]);
            tested++;
        }
        Assert(lootSites.Count(a=>a.Kind==Snack)==36&&lootSites.Count(a=>a.Kind==Crate)==78&&
            lootSites.Count(a=>a.Kind==Statue)==168,"public map point counts");
        var p=new Point(125,241);
        Assert(PickLoot(p,false,149,0,false,null)==null&&PickLoot(p,false,179,Crate,false,null)==null,
            "no early hint");
        foreach(bool flip in new[]{false,true}){
            var heal=PickLoot(p,flip,300,Statue,true,null);
            Assert(heal!=null&&heal.Kind==Snack&&(flip?slotTurn.Transform(heal.Center):heal.Center).Y>=p.Y,
                "only healing on retreat "+flip);
            Assert(PickLoot(p,flip,300,0,true,heal)==null&&PickLoot(p,flip,300,4,true,null)==null,
                "low health cap and opt out");
            Assert(PickLoot(new Point(130,110),flip,300,0,true,null)==null,"no snacks on enemy half");
        }
        foreach(int kind in new[]{Snack,Crate,Statue}){
            var site=PickLoot(p,false,300,kind,false,null);
            Assert(site!=null&&site.Kind==kind&&site==PickLoot(slotTurn.Transform(p),true,300,kind,false,null),
                "rotated item positions "+kind);
        }
        var probe=new Coach{foreground=true};
        probe.clock.Set(315,false,probe.Now);
        probe.latestMap=new RenderTargetBitmap(530,530,96,96,PixelFormats.Pbgra32);
        probe.mapH=1080;probe.goodTime=probe.Now;
        var layer=new Canvas();
        var f=new ViewFrame{Me=new D.PointF(125f/424,241f/424),BridgeMask=1};
        probe.ObserveLoot(f,probe.Now-.55);
        Assert(probe.BridgeTip==""&&probe.LootTip=="","first frame unconfirmed");
        probe.ObserveLoot(f,probe.Now-.35);
        Assert(probe.BridgeTip.Contains("왼쪽")&&probe.LootTip=="","bridge visible before orientation");
        probe.directionVotes=-2;
        probe.ObserveLoot(f,probe.Now-.2);
        probe.ObserveLoot(f,probe.Now);
        probe.PaintLoot(layer,315,true);
        Assert(layer.Children.Count==2&&probe.LootTip!="","bounded nearby hints");
        probe.returning=1;probe.PaintLoot(layer,315,true);
        Assert(layer.Children.Count==0&&probe.LootTip==""&&probe.BridgeTip=="","lane return priority");
        probe.returning=-1;probe.showingRisk=true;
        Assert(probe.LootTip==""&&probe.BridgeTip=="","roam alert priority");
        probe.showingRisk=false;probe.PaintLoot(layer,315,false);
        Assert(layer.Children.Count==0,"ignore unaligned overlay");
        for(int i=0;i<4;i++)probe.CycleLoot();
        Assert(probe.lootMode==4&&probe.LootTip=="","disabled");
        probe.PeekSnack();probe.PaintLoot(layer,315,true);
        Assert(layer.Children.Count==1&&probe.LootTip.Contains("간식")&&probe.lootMode==4,"temporary snack only");
        probe.ClearLoot(true);
        Assert(probe.peekUntil>probe.Now&&probe.LootTip=="","keep only snack request on focus return");
        probe.ObserveLoot(f,probe.Now-.2);
        probe.ObserveLoot(f,probe.Now);
        Assert(probe.LootTip.Contains("간식"),"fresh position after focus");
        probe.peekUntil=probe.Now-.1;
        Assert(probe.LootTip=="","restore saved filter");
        probe.CycleLoot();
        probe.ObserveLoot(new ViewFrame(),probe.Now);
        Assert(probe.BridgeTip==""&&probe.LootTip=="","missing medal and player");
        f.BridgeMask=2;
        probe.ClearLoot();probe.ObserveLoot(f,probe.Now-.3);probe.ObserveLoot(f,probe.Now);
        Assert(probe.BridgeTip.Contains("오른쪽"),"right badge");
        probe.clock.Set(600,false,probe.Now);
        Assert(probe.BridgeTip=="","discard old five minute cycle");
        probe.lootAt=probe.Now-1;
        Assert(probe.LootTip=="","stale position");
        Console.WriteLine("Loot hints and bridge reader passed, {0} optional minimaps",tested);
    }
 }
}
