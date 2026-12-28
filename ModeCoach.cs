using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LaneCoach {
 partial class Coach {
    readonly ModeTracker matchMode=new ModeTracker();
    bool modeBusy,boardOpen;
    int modeEpoch;
    double nextMode,countdownUntil=-100,nextFullMode;
    uint modeProcess;
    bool CanCheckMode{get{return hudOn&&draftMode!=null&&draftMode.SelectedIndex!=2;}}
    string badgeKey="";
    bool AutoMode{get{return hudOn&&draftMode!=null&&draftMode.SelectedIndex==0;}}
    PlayMode CurrentMode{get{
        if(draftMode==null)return PlayMode.Unknown;
        switch(draftMode.SelectedIndex){
            case 1:return PlayMode.Brawl;
            case 3:return PlayMode.Standard;
            case 4:return PlayMode.Ranked;
            default:return AutoMode?matchMode.Mode:PlayMode.Unknown;
        }
    }}
    bool DraftActive{get{return CurrentMode==PlayMode.Brawl;}}
    static string ModeName(PlayMode m){
        return m==PlayMode.Ranked?"랭크전":m==PlayMode.Standard?"일반전":m==PlayMode.Brawl?"길거리 난투":"모드 확인 중";
    }
    string Evidence(){
        if(draftMode.SelectedIndex==2)return "모드 인식 끔 · 난투 아이템은 직접 비교할 수 있어요.";
        if(draftMode.SelectedIndex!=0)return ModeName(CurrentMode)+" 고정 · 경기 종료를 확인하면 자동 구분으로 돌아가요.";
        if(!hudOn)return "HUD 인식 꺼짐 · 영역 조절에서 HUD 인식을 켜세요.";
        string mode=ModeName(CurrentMode);
        switch(matchMode.Cue){
            case ModeCue.Pregame:return mode+" · 영웅 변경 안내 확인";
            case ModeCue.Queue:return mode+(matchMode.InMatch?" · 매치 찾기에서 확인":" · 매치 찾기 확인");
            case ModeCue.Live:return mode+" · 매치 진행 화면 확인";
            case ModeCue.Brawl:return mode+" · 라운드 또는 아이템 선택 화면 확인";
            default:return clock.Synced?"경기 시계 연결 · 난투 표식과 매치 문구를 확인 중이에요.":"자동 구분 · 매치 찾기 또는 경기 화면을 기다려요.";
        }
    }
    void InitMode(){
        Bind("ModeBtn",OpenMode);Bind("BrawlMode",OpenMode);Bind("BrawlBuilds",OpenBuilds);
        var box=Get<StackPanel>("ModeChoices");
        foreach(int i in new[]{0,3,4,1,2}){
            int index=i;
            var row=Row(156,-1);
            Add(row,Text((string)draftMode.Items[i],18,green,true),0);
            Add(row,Text(new[]{"매치 찾기와 경기 화면으로 세 모드를 구분해요.","라운드마다 아이템 후보를 확인해요.","모드와 난투 후보를 자동으로 읽지 않아요.","라인·영혼·목표와 일반전 통계를 보여줘요.","공통 목표와 랭크전 전용 통계를 보여줘요."}[i],15,grey),1);
            var choice=new Button{Tag=index,Content=row,Height=60,Margin=new Thickness(0,4,0,4),Padding=new Thickness(16,8,16,8)};
            choice.Click+=delegate{
                if(draftMode.SelectedIndex==0&&index==0)ResetAutoMode();
                else draftMode.SelectedIndex=index;
                ClosePanel();Render(true);
            };
            box.Children.Add(choice);
        }
    }
    void OpenMode(){
        Modal("ModePane","경기 모드");
        Txt("ModeStatus").Text=Evidence();
        foreach(Button b in Get<StackPanel>("ModeChoices").Children){
            bool on=draftMode.SelectedIndex==(int)b.Tag;
            b.Background=B(on?"214A40":"112023");b.BorderBrush=on?green:rule;
        }
    }
    void PaintMode(){
        if(draftMode==null)return;
        if(clock.Synced)matchMode.Started();
        bool brawl=DraftActive;
        if(boardOpen!=brawl){
            boardOpen=brawl;
            if(Blocking&&Get<StackPanel>("DraftPane").Visibility==Visibility.Visible)ClosePanel();
            ((Panel)draftContent.Parent).Children.Remove(draftContent);
            Get<StackPanel>(brawl?"BrawlHost":"DraftPane").Children.Add(draftContent);
            Get<Border>("BrawlBoard").Visibility=brawl?Visibility.Visible:Visibility.Collapsed;
            Get<Grid>("RegularBody").Visibility=brawl?Visibility.Collapsed:Visibility.Visible;
            foreach(string id in new[]{"Signal","Tools","LootFilter","SmPlay"})
                Get<FrameworkElement>(id).Visibility=brawl?Visibility.Collapsed:Visibility.Visible;
            if(brawl){ResetTopBar();ResetLanePicks();HideOverlay();ShowSkillReminder(20);PaintDraft();RefreshDraft(false);}
            else {ResetBrawlPlan();last=-1;Txt("Status").Text="";HideDraftLayer();}
            RefreshHeroBadge(Now);
        }
        string label=CurrentMode==PlayMode.Unknown?
            (draftMode.SelectedIndex==2?"모드 인식 끔":!hudOn?"HUD 꺼짐":clock.Synced?"모드 확인 중": "모드 자동"):
            (brawl?"난투":ModeName(CurrentMode))+(AutoMode?" · 자동":" · 고정");
        string info=Evidence();
        if(badgeKey!=label+info){
            badgeKey=label+info;
            Btn("ModeBtn").Content=label+"  ▾";Btn("ModeBtn").ToolTip=info+"\n클릭해서 모드 변경";
            Btn("ModeBtn").Foreground=brawl?gold:CurrentMode==PlayMode.Ranked?B("C3C7FF"):green;
            Btn("ModeBtn").Background=B(brawl?"413424":CurrentMode==PlayMode.Ranked?"31364E":"23433D");
            UseRankedStats(CurrentMode==PlayMode.Ranked);
        }
        if(!brawl)return;
        Txt("BrawlStatus").Text=info+"     ·     난투 중에는 라인과 정글 안내를 쉬어요.";
        Txt("SmTime").Text="4v4";Txt("SmStatus").Text="길거리 난투";
        Txt("SmTip").Text=miniRecommendation!=""?miniRecommendation:DraftWho(DraftHeroId)+"  ·  "+RoundLabel;
        Txt("SmNext").Text=SkillSummary(DraftHeroId);
    }
    void PregameHint(){
        if(clock.Synced||clock.Manual)return;
        if(CurrentMode==PlayMode.Ranked){
            Txt("Stage").Text="랭크전 준비";
            Txt("MainTip").Text=Txt("SmTip").Text="시작 전에 아군 조합과 라인을 확인해요";
            Txt("Detail").Text="영웅을 바꿀 땐 팀에 부족한 역할부터 살펴보세요.\n시작할 라인은 대기 구역에서 미리 정해요.";
            Txt("SmNext").Text="영웅 변경과 라인 선택은 대기 구역에서";
        }else if(CurrentMode==PlayMode.Standard)Txt("Stage").Text="일반전 준비";
    }
    void BreakModeReads(){
        matchMode.Break();modeEpoch++;nextMode=nextFullMode=0;countdownUntil=-100;
    }
    void ResetAutoMode(){
        BreakModeReads();matchMode.Clear();badgeKey="";
        DropDraftSignal();
        if(!draftEditing)ApplyDraft(null);
        if(boardOpen&&!DraftActive){clock.Reset();ForgetHero();}
        Render(true);
    }
    void ChangeModeSetting(){
        bool was=boardOpen,playing=MatchInProgress;roundVote=0;
        BreakModeReads();matchMode.Clear();
        if(playing)matchMode.Started();
        DropDraftSignal();
        if(was!=DraftActive){if(was)ForgetHero();ResetLaneReaders();}
        Render(true);
    }
    void ResetLaneReaders(){
        clock.Reset();nextSample=0;last=lastRing=-1;
        ResetHud(true);ResetMapLayoutMatch();ResetSlots();ResetBroker();ResetTools();rift.Reset();
        previousCash=-1;HideOverlay();
    }
    bool returningHome;
    IntPtr modeWindow;
    double nextExitCheck;
    bool MatchInProgress{get{return matchMode.InMatch||clock.Synced||observedRound>0||liveDraft!=null;}}
    void ReturnHome(){
        // Leave the confirmed End/Menu cue in place. Repeated lobby frames
        // must not close a panel the player opens after the match.
        BreakModeReads();
        clock.Reset();
        returningHome=true;
        try{
            if(draftMode.SelectedIndex!=2)draftMode.SelectedIndex=0;
        }finally{returningHome=false;}
        if(Blocking)ClosePanel();
        if(mini)SwitchMini(false);
        HideOverlay();HideDraftLayer();HideInvestment();
        ResetMatchData();
        badgeKey="";
        Render(true);
    }
    void LostGameProcess(){
        bool reset=MatchInProgress||clock.Manual||matchMode.Cue==ModeCue.Queue||
            (boardOpen&&matchMode.Cue!=ModeCue.Menu&&matchMode.Cue!=ModeCue.End);
        modeProcess=0;modeWindow=IntPtr.Zero;
        matchMode.Clear();
        if(reset)ReturnHome();
        else BreakModeReads();
    }
    void TrackGame(IntPtr handle){
        if(handle==IntPtr.Zero)return;
        uint pid=GameClock.ProcessOf(handle);
        if(pid==0)return;
        if(modeProcess!=0&&modeProcess!=pid)LostGameProcess();
        modeProcess=pid;modeWindow=handle;
    }
    void ModeChanged(PlayMode prior,bool playing){
        var cue=matchMode.Cue;
        bool end=cue==ModeCue.End||cue==ModeCue.Menu;
        if(DraftActive&&cue==ModeCue.Queue)ForgetHero();
        bool newQueue=cue==ModeCue.Queue&&(playing||clock.Synced)||cue==ModeCue.Pregame&&clock.Synced;
        bool different=prior!=PlayMode.Unknown&&prior!=CurrentMode;
        bool laneToBrawl=DraftActive&&(clock.Synced||clock.Manual);
        if(laneToBrawl&&!end&&!newQueue&&prior==PlayMode.Unknown){
            // An ordinary clock may have been read before the Brawl scoreboard.
            // Keep the player's hero and any explicit counter/draft choices.
            ResetLaneReaders();
        }else if(end||newQueue||different||laneToBrawl){
            if(playing||clock.Synced||prior!=PlayMode.Unknown){
                clock.Reset();ResetMatchData();
            }else ResetLaneReaders();
        }else if((prior==PlayMode.Brawl)!=DraftActive)ResetLaneReaders();
        BreakModeReads();
        Render(true);
    }
    void ConfirmDraft(){
        if(!AutoMode||matchMode.Cue==ModeCue.Brawl)return;
        PlayMode prior=CurrentMode;bool started=matchMode.InMatch;
        if(matchMode.Confirm(new ModeRead(PlayMode.Brawl,ModeCue.Brawl)))ModeChanged(prior,started);
    }
    void ModeSample(ModeRead sample,double at,int laneSeconds){
        if(!CanCheckMode)return;
        PlayMode prior=CurrentMode;
        bool started=MatchInProgress,queued=matchMode.Cue==ModeCue.Queue;
        if(!AutoMode&&sample!=null&&sample.Mode!=prior&&sample.Mode!=PlayMode.Unknown&&sample.Cue!=ModeCue.Queue)
            sample=null;
        bool voted=matchMode.Vote(sample,at,clock.Synced);
        if(voted&&(sample.Cue==ModeCue.End||sample.Cue==ModeCue.Menu)&&
           (started||sample.Cue==ModeCue.End&&(queued||clock.Manual))){
            ReturnHome();
            return;
        }
        if(AutoMode){
            if(voted||(DraftActive&&matchMode.LaneReturn(laneSeconds,at)))ModeChanged(prior,started);
        }else if(voted&&sample.Cue==ModeCue.Queue){
            ResetMatchData();Render(true);
        }
        if(matchMode.Pending)nextMode=at+.60;
        if((DraftActive||AutoMode)&&sample!=null&&sample.Mode==PlayMode.Brawl&&sample.Round>0)ReadRound(sample.Round,at,sample.Scoreboard);
        else roundVote=0;
        countdownUntil=-100;
        if(DraftActive&&sample!=null&&sample.Countdown&&sample.Round==observedRound){
            countdownUntil=at+1.25;
            nextMode=Math.Min(nextMode,at+.65);
        }
    }
    // Stable lane evidence only changes scheduling. It cannot choose
    // Standard vs Ranked or overrule a Brawl vote.
    bool StableLanes(double now){
        if(DraftActive||matchMode.Pending||tabHeld||clock.Paused||clock.Reconnecting||!clock.FreshAt(now))return false;
        bool recentMap=laneLandmarks&&!MapSuspended&&now>=goodTime&&now-goodTime<1.5;
        return recentMap||vitals.Fresh(now)&&vitals.Reading.Allies>0&&vitals.Reading.Enemies>0;
    }
    bool ScoreOnly(double now){return now<nextFullMode&&StableLanes(now);}
    void PollMode(bool active,double now){
        if(!active){
            if(modeProcess!=0&&now>=nextExitCheck){
                nextExitCheck=now+2;
                if(GameClock.GameExited(modeWindow,modeProcess))LostGameProcess();
            }
            return;
        }
        if(!CanCheckMode||modeBusy||now<nextMode)return;
        if(draftBusy&&StableLanes(now))return;
        IntPtr handle=GameClock.GameHandle();
        if(handle==IntPtr.Zero)return;
        TrackGame(handle);
        bool inMatch=MatchInProgress;
        bool probe=DraftActive&&!tabHeld,scoreOnly=ScoreOnly(now);Region crop=Radar;
        if(!scoreOnly)nextFullMode=now+12;
        int gen=modeEpoch,version=framesVersion;
        // Keep scanning across the end of each draft, even in the mini window.
        nextMode=now+(DraftActive?(observedRound==0||liveDraft!=null?1.4:2.6):
            CurrentMode==PlayMode.Unknown?1.55:clock.FreshAt(now)||!AutoMode&&!inMatch?5.0:1.8);
        modeBusy=true;
        ThreadPool.QueueUserWorkItem(delegate{
            int s;
            var result=GameClock.ReadMode(handle,crop,probe,scoreOnly,inMatch,out s);
            if(closing)return;
            win.Dispatcher.BeginInvoke(new Action(delegate{
                modeBusy=false;
                if(closing||!foreground||!CanCheckMode||gen!=modeEpoch||version!=framesVersion||
                   Now-now>1.65||GameClock.GameHandle()!=handle)return;
                ModeSample(result,now,s);
            }));
        });
    }
 }
}
