using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    static TopBarFrame TestLineup(params int[] ids){
        var frame=new TopBarFrame{Matched=ids.Count(id=>id!=0)};
        Array.Copy(ids,frame.Heroes,12);
        for(int i=0;i<6;i++)frame.Eyes[i]=new EyeReading{State=i%2==0?EyeState.Ready:EyeState.Cooling,Remaining=.5};
        return frame;
    }
    void CheckTopBar(){
        string[] signatures=ResourceText("portrait-signatures.tsv").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
            .Where(l=>!l.StartsWith("#")).ToArray();
        Assert(signatures.Length==132&&builds.All(h=>signatures.Count(l=>l.StartsWith(h.Id+"\t"))==3),"three signatures per hero");
        using(var blank=new D.Bitmap(1300,162))Assert(PortraitReader.Read(blank,1)==null,"empty top bar");
        Assert(PortraitReader.Inset(1920,1200)==60&&PortraitReader.Inset(2560,1440)==0,"letterboxing");

        Assert(PortraitReader.HudInset(1920,1200,r=>new D.Bitmap(r.Width,r.Height))==0,"no clock in dark bars");
        Assert(PortraitReader.HudInset(1920,1080,r=>{throw new Exception("extra native crop");})==0,"no extra native reads");
        var first=TestLineup(17,18,35,58,7,84,79,78,72,67,27,11);
        var second=TestLineup(7,18,35,58,17,84,79,78,72,67,27,11);
        var third=TestLineup(17,18,7,58,35,84,79,78,72,67,27,11);
        var roster=new LaneRoster();
        int[] manual=new int[4],result=new int[4];
        roster.Observe(first,1);roster.Observe(first,1.05);roster.Project(7,manual,result);
        Assert(result.All(id=>id==0),"same sample twice cannot lock");
        roster.Observe(first,1.5);
        for(int i=0;i<6;i++){
            roster.Project(first.Heroes[i],manual,result);
            Assert(result[1]==first.Heroes[i^1]&&result[2]==first.Heroes[6+i/2*2]&&
                result[3]==first.Heroes[7+i/2*2],"both partners in all three lanes");
        }
        roster.Project(79,manual,result);Assert(result.All(id=>id==0),"self must be on our team");
        roster.Observe(second,2);roster.Break();roster.Observe(second,3);
        Assert(roster.Observe(second,3.5),"new lineup replaces old after two uninterrupted reads");
        manual[2]=78;roster.Project(7,manual,result);
        Assert(result[1]==18&&result[2]==0&&result[3]==79,"manual second enemy moves first into free slot");
        roster.Reset();
        var dupe=TestLineup(7,18,35,58,17,84,79,78,72,67,27,7);
        roster.Observe(dupe,5);roster.Observe(dupe,5.5);
        Assert(roster.Enemy(0)==0,"ambiguous duplicate");
        var c=new Coach();c.Init(false);c.CreateOverlay();c.SetOverlay(true);
        var layout=new OverlayLayout(new D.Rectangle(0,0,1920,1080),initialMap);
        try{
            c.foreground=true;c.AcceptHero(7,c.Now-.5);c.AcceptHero(7,c.Now);c.Render(true);
            c.AcceptTop(first,0,c.Now-1.5);c.AcceptTop(first,0,c.Now-1);
            Assert(c.PreviewAlly==84&&c.LaneId(1)==0&&c.lanePlan.Target==0&&c.topRoster.Enemy(0)==0,
                "pregame never commits an enemy, partner or tactic");
            c.AcceptTop(second,0,c.Now-.5);
            Assert(c.PreviewAlly==0,"changing lobby");
            c.AcceptTop(second,0,c.Now);
            Assert(c.PreviewAlly==18&&c.Txt("LanePrompt").Text.Contains(c.LaneName(18)),"swap preview");
            c.Shot("swap-waiting");
            c.clock.Set(5,true,c.Now);c.Render(true);
            c.AcceptTop(second,5,c.Now-.5);
            Assert(c.PreviewAlly==0&&c.LaneId(2)==0,"lobby does not count toward the required two reads");
            c.AcceptTop(second,5,c.Now);
            Assert(c.LaneId(1)==18&&c.LaneId(2)==79&&c.LaneId(3)==78,"starting lane after swap");
            c.AcceptTop(third,6,c.Now+1);c.AcceptTop(third,6,c.Now+1.5);
            Assert(c.LaneId(1)==58&&c.LaneId(2)==72&&c.LaneId(3)==67,"late portrait reorder");
            c.lanePicks[3]=15;c.BreakTopBar();
            c.AcceptTop(first,150,c.Now-.5);c.AcceptTop(first,150,c.Now);
            Assert(c.LaneId(3)==15&&c.LaneId(2)==27,"manual wins after reorder");
            c.lanePicks[3]=0;
            c.clock.Set(151,true,c.Now);c.Render(true);
            c.AcceptTop(first,151,c.Now-.5);c.AcceptTop(first,151,c.Now);
            Assert(c.ultLabels[4].Text.StartsWith("준비")&&c.ultLabels[5].Text.StartsWith("쿨 약"),"ready and cooling");
            c.PositionOverlay(layout,1,151);c.PaintOverlay(151,false);
            Assert(c.ultStrip.Visibility==Visibility.Visible&&c.ultGrid.Columns==2&&
                Canvas.GetTop(c.ultStrip)+c.ultStrip.Height<Canvas.GetTop(c.laneStrip)&&
                Canvas.GetTop(c.laneStrip)+c.laneStrip.Height<Canvas.GetTop(c.liveCard),"two enemies above the lane tactic");
            c.OverlayShot("ultimate-lane",null);
            c.Btn("UltMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            c.PositionOverlay(layout,1,151);
            Assert(c.ultGrid.Columns==3&&c.ultGrid.Rows==2,"all enemies mode");
            c.Btn("UltMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            c.PositionOverlay(layout,1,151);
            Assert(c.ultStrip.Visibility==Visibility.Collapsed,"hide ultimates");
            c.Btn("UltMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            c.BreakTopBar();c.PaintLanePanel(151);c.PositionOverlay(layout,1,151);
            Assert(c.ultLabels.All(t=>t.Text=="미확인")&&c.ultStrip.Visibility==Visibility.Collapsed,"no stale cooldowns on focus loss");
            c.AcceptTop(first,480,c.Now-.5);c.AcceptTop(first,480,c.Now);c.PositionOverlay(layout,1,480);
            Assert(c.ultStrip.Visibility==Visibility.Visible&&c.ultGrid.Columns==3&&!c.ShowLaneNotice(480)&&
                c.laneStrip.Visibility==Visibility.Visible&&c.laneStripHead.Text.Contains(c.lessons[7].Role)&&
                Canvas.GetTop(c.ultStrip)+c.ultStrip.Height<Canvas.GetTop(c.laneStrip),
                "at eight minutes all ultimates sit above role actions, with lane tactics retired");
            var covered=TestLineup(17,18,35,58,7,84,79,78,72,67,0,11);
            c.AcceptTop(covered,480,c.Now);
            Assert(c.ultLabels[4].Text=="미확인"&&c.LaneId(2)==27,"keep assigned hero but hide obscured status");
            c.Btn("LaneScan").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!c.ScanEnabled&&c.LaneId(2)==0&&c.topRoster.Enemy(0)==0,"disable and clear");
            c.Btn("LaneScan").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            c.CheckTopSamples(layout);
            c.Reset();Assert(c.LaneId(1)==0&&c.topRoster.Enemy(0)==0,"reset lineup");
            Console.WriteLine("Pregame swaps, three lane pairs, correction, ultimate panels and focus changes passed");
        }finally{c.overlay.Close();c.win.Close();}
    }
    void ShowTopSample(TopBarFrame frame,int self,int s,string name,OverlayLayout layout){
        Reset();foreground=true;clock.Set(s,true,Now);
        AcceptHero(self,Now-.5);AcceptHero(self,Now);Render(true);
        AcceptTop(frame,s,Now-.45);AcceptTop(frame,s,Now);
        Shot(name);PositionOverlay(layout,1,s);PaintOverlay(s,false);OverlayShot(name+"-overlay",null);
    }
    void CheckTopSamples(OverlayLayout layout){
        // Optional private test captures, outside the source and the release.
        string dir=Environment.GetEnvironmentVariable("COACH_EYE_SAMPLES");
        if(!String.IsNullOrEmpty(dir)&&File.Exists(Path.Combine(dir,"../teams.tsv"))){
            int matched=0;
            foreach(string row in File.ReadAllLines(Path.Combine(dir,"../teams.tsv"))){
                string key=row.Substring(0,4);
                var ids=row.Substring(5).Split(',','\t').Select(int.Parse).ToArray();
                using(var b=new D.Bitmap(Directory.GetFiles(dir,key+"-*.png").Single())){
                    var f=PortraitReader.Read(b,b.Width/1920.0);
                    if(key=="2727"){Assert(f==null,"alternate artwork");continue;}
                    Assert(f!=null&&f.Matched>=5&&f.Heroes.Select((x,i)=>x==0||x==ids[i]).All(x=>x),"portrait sample "+key);
                    matched+=f.Matched;
                    if(key=="1251")ShowTopSample(f,84,771,"ultimate-board",layout);
                }
            }
            Console.WriteLine("Matched top bar portraits: "+matched);
            string start=Path.Combine(dir,"../../reference.jpg");
            if(File.Exists(start))using(var b=new D.Bitmap(start)){
                var f=PortraitReader.Read(b,b.Height/1080.0);
                Assert(f!=null&&f.Matched==12,"zipline portraits");
                ShowTopSample(f,7,17,"roster-auto",layout);
                Assert(LaneId(1)==84&&LaneId(2)==27&&LaneId(3)==11,"zipline pairing");
            }
        }
        string path=Environment.GetEnvironmentVariable("COACH_TOP_REFERENCE");
        if(!String.IsNullOrEmpty(path))using(var b=new D.Bitmap(path)){
            Func<D.Rectangle,D.Bitmap> capture=box=>b.Clone(box,D.Imaging.PixelFormat.Format32bppRgb);
            int inset=PortraitReader.HudInset(b.Width,b.Height,capture);
            int self=HeroReader.ReadViewport(b.Width,b.Height,capture);
            var timeBox=GameClock.ClockBox(b.Width,b.Height,capture);
            Assert(inset==60&&self==1&&timeBox.Y==73,"letterboxed clock and skill strip");
            if(Environment.GetEnvironmentVariable("COACH_OCR_TESTS")=="1")
                using(var time=capture(timeBox))Assert(new ClockReader().Read(time)==1690,"read 28:10 at native size");
            int half=(int)Math.Ceiling(b.Height*650.0/1080);
            using(var strip=b.Clone(new D.Rectangle(b.Width/2-half,0,half*2,inset+(int)Math.Ceiling(b.Height*.15)),D.Imaging.PixelFormat.Format32bppRgb)){
                var f=PortraitReader.Viewport(strip,b.Height,inset);
                Assert(f!=null&&f.Heroes.SequenceEqual(new[]{1,52,0,77,16,10,76,0,15,0,0,50}),"letterbox and death masks");
                ShowTopSample(f,self,1690,"ultimate-2810",layout);
                Assert(ultLabels[0].Text.StartsWith("쿨")&&ultLabels[1].Text=="미확인"&&ultLabels[2].Text.StartsWith("준비")&&ultLabels[5].Text.StartsWith("준비"),"masked enemy HUD");
            }
        }
    }
 }
}
