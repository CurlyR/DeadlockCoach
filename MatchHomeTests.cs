using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void AssertHome(string reason){
        Assert(!Blocking&&!mini&&!boardOpen&&!DraftActive&&CurrentMode==PlayMode.Unknown&&
            Get<Viewbox>("Dashboard").Visibility==Visibility.Visible&&
            Get<Grid>("RegularBody").Visibility==Visibility.Visible&&
            Get<Grid>("Small").Visibility==Visibility.Collapsed&&
            Get<Border>("BrawlBoard").Visibility==Visibility.Collapsed&&
            draftContent.Parent==Get<StackPanel>("DraftPane")&&!win.Topmost,reason+" main window");
        Assert(!clock.Synced&&!clock.Manual&&Txt("Clock").Text=="00:00"&&
            SelectedRound==0&&CurrentHero==null&&draftChoices.Count==0&&
            liveDraft==null&&coveredDraft==null&&pendingDraft==null&&
            counterFocus==-1&&balance<0&&campDue[0]==0,reason+" match data");
    }
    void CheckMatchHome(){
        var result=ModeReader.Parse(new[]{ModeLine("승리"),ModeLine("점수판"),ModeLine("다시 플레이",.91)});
        var lobby=new[]{ModeLine("아트리움",.12),ModeLine("연습 공간",.16)};
        var menu=ModeReader.Parse(lobby,false,true);
        Assert(result!=null&&result.Cue==ModeCue.End&&menu!=null&&menu.Cue==ModeCue.Menu&&
            ModeReader.Parse(lobby)==null&&ModeReader.Parse(new[]{ModeLine("4 라운드")},false,true)==null,
            "lane exit without enabling Brawl-only round captions");
        string file=Environment.GetEnvironmentVariable("COACH_ATRIUM_SAMPLE");
        if(!String.IsNullOrEmpty(file))using(var image=new D.Bitmap(file)){
            menu=GameClock.MatchScreen(image,false,true);
            Assert(menu!=null&&menu.Cue==ModeCue.Menu,"post-lane Atrium screenshot");
        }
        foreach(int mode in new[]{0,1,3,4}){
            var c=new Coach();c.Init(false);
            try{
                c.draftMode.SelectedIndex=mode;
                c.OpenBuilds();
                c.ModeSample(menu,1,-1);c.ModeSample(menu,1.6,-1);
                Assert(c.Blocking&&c.draftMode.SelectedIndex==mode,"idle lobby preserves panel and mode "+mode);
                c.ClosePanel();
                bool brawl=mode<2;
                var play=brawl?ModeRead.FromScore(2):new ModeRead(c.CurrentMode,ModeCue.Live);
                c.ModeSample(play,2,-1);c.ModeSample(play,2.7,-1);
                if(brawl){
                    c.ModeSample(ModeRead.FromScore(3,true),3,-1);
                    c.ModeSample(ModeRead.FromScore(3,true),3.6,-1);
                    Assert(c.DraftActive&&c.SelectedRound==3,"another round is not a match end");
                    c.ChangeDraft(3144988365);
                }else{
                    c.clock.Observe(123,3,true);c.clock.Observe(124,4,true);c.Render(true);
                    Assert(c.clock.Synced,"pinned lane clock");
                }
                c.AcceptHero(13,4);c.AcceptHero(13,4.6);
                c.counterFocus=(int)Threat.Heal;c.balance=3777;c.campDue[0]=900;
                c.OpenCounters();
                int gen=c.clock.Generation,epoch=c.draftEpoch,frames=c.framesVersion;
                var finish=mode==0||mode==3?result:menu;
                c.ModeSample(finish,5,-1);
                c.BreakWindowReads(false);c.BreakWindowReads(true);
                c.ModeSample(finish,5.7,-1);c.ModeSample(null,6,-1);
                c.ModeSample(finish,6.6,-1);
                Assert(c.Blocking&&c.campDue[0]==900&&c.clock.Generation==gen,"no return across focus gap or failed read");
                c.ModeSample(finish,7.2,-1);
                c.AssertHome("confirmed exit "+mode);
                Assert(c.AutoMode&&c.clock.Generation!=gen&&c.draftEpoch!=epoch&&c.framesVersion!=frames,
                    "invalidate delayed samples and release pin "+mode);
                c.OpenBuilds();
                c.ModeSample(result,8,-1);c.ModeSample(result,8.6,-1);
                c.ModeSample(menu,9,-1);c.ModeSample(menu,9.6,-1);
                Assert(c.Blocking,"do not close a newly opened panel");
                c.ClosePanel();
                c.ModeSample(ModeRead.FromScore(1,true),10,-1);
                c.ModeSample(ModeRead.FromScore(1,true),10.6,-1);
                Assert(c.AutoMode&&c.DraftActive&&c.SelectedRound==1,"next match can start");
            }finally{c.win.Close();}
        }
        foreach(var lane in new[]{PlayMode.Standard,PlayMode.Ranked}){
            var c=new Coach();c.Init(false);
            try{
                var play=new ModeRead(lane,ModeCue.Live);
                c.ModeSample(play,1,-1);c.ModeSample(play,1.6,-1);
                Assert(c.CurrentMode==lane,"automatic lane match");
                if(lane==PlayMode.Ranked)c.draftMode.SelectedIndex=4;
                c.OpenCounters();
                c.ModeSample(result,2,-1);c.ModeSample(result,2.6,-1);
                c.AssertHome("automatic or late pinned lane exit "+lane);
            }finally{c.win.Close();}
        }
        var coach=new Coach();coach.Init(false);
        try{
            coach.clock.Observe(259,1,true);coach.clock.Observe(260,2,true);coach.Render(true);
            coach.win.Left=33;coach.win.Top=44;coach.win.Width=1000;coach.win.Height=500;
            var handle=new System.Windows.Interop.WindowInteropHelper(coach.win).EnsureHandle();
            Assert(!GameClock.GameExited(handle,GameClock.ProcessOf(handle)),"a hidden live window is not an exit");
            coach.Mini();
            Assert(coach.mini&&coach.win.Topmost,"start in mini mode");
            coach.win.WindowState=WindowState.Minimized;
            coach.ModeSample(menu,3,-1);coach.ModeSample(menu,3.6,-1);
            coach.AssertHome("clock-only match to Atrium");
            Assert(coach.win.WindowState==WindowState.Minimized&&coach.win.Width==1000&&coach.win.Height==500,
                "restore dashboard bounds without unminimizing");
            coach.draftMode.SelectedIndex=2;coach.OpenCounters();
            coach.clock.Observe(10,4,true);coach.clock.Observe(11,5,true);
            coach.ModeSample(result,6,-1);coach.ModeSample(result,6.6,-1);
            Assert(coach.Blocking&&coach.clock.Synced,"respect disabled automatic mode");
            coach.TrackGame(handle);
            coach.PollMode(false,7);
            Assert(coach.Blocking&&coach.clock.Synced,"inactive process remains open");
            coach.modeWindow=IntPtr.Zero;coach.modeProcess=int.MaxValue;
            coach.PollMode(false,9.1);
            Assert(coach.modeProcess==0,"terminated process is detached");
            coach.AssertHome("game process exit");
            Assert(coach.draftMode.SelectedIndex==2,"preserve opt-out on game exit");
            coach.hudOn=false;coach.draftMode.SelectedIndex=3;
            Assert(!coach.CanCheckMode,"no OCR when HUD scans are disabled");
        }finally{coach.win.Close();}
        Console.WriteLine("Match home passed: results, Atrium, pinned modes, mini, process exit, focus, opt-out and next match");
    }
 }
}
