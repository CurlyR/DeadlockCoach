using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LaneCoach {
 // Never keep a previous match's reading, or substitute 0 for unknown.
 sealed class StableVitals {
    VitalsSample previous;
    double seen=-100;
    public VitalsSample Reading=new VitalsSample();
    public void Observe(VitalsSample current,double stamp){
        Reading=new VitalsSample();
        if(current!=null&&previous!=null&&stamp>seen&&stamp-seen<1.65){
            if(current.Health>=0&&current.Health<=100&&previous.Health>=0&&
               Math.Abs(current.Health-previous.Health)<=15&&
               (current.Health<=35)==(previous.Health<=35))Reading.Health=current.Health;
            if(current.Unsecured>=0&&previous.Unsecured>=0&&
               Math.Abs(current.Unsecured-previous.Unsecured)<=Math.Max(20,current.Unsecured/12))
                Reading.Unsecured=current.Unsecured;
            if(Similar(current.Allies,previous.Allies)&&Similar(current.Enemies,previous.Enemies)){
                Reading.Allies=current.Allies;Reading.Enemies=current.Enemies;
            }
        }
        seen=stamp;previous=current;
    }
    static bool Similar(int a,int b){return a>0&&b>0&&Math.Abs(a-b)<=Math.Max(300,a/30);}
    public bool Fresh(double at){return at>=seen&&at-seen<=1.65;}
    public static int Deficit(int total,int unsecured,int cost){
        return total<cost||unsecured<=0||unsecured>total?0:Math.Max(0,cost-(total-unsecured));
    }
 }
 partial class Coach {
    StableVitals vitals=new StableVitals();
    VitalsSample entered=new VitalsSample();
    double nextVitals;
    bool readingVitals;
    void ClearVitals(){vitals=new StableVitals();nextVitals=0;}
    bool FreshVitals{get{return hudOn&&foreground&&vitals.Fresh(Now);}}
    int Health{get{return Respawning?-1:entered.Health>=0?entered.Health:FreshVitals?vitals.Reading.Health:-1;}}
    bool LowHealth{get{return Health>=0&&Health<=35;}}
    int AtRisk{get{return Respawning?-1:entered.Unsecured>=0?entered.Unsecured:FreshVitals?vitals.Reading.Unsecured:-1;}}
    int Shortfall{get{return HasCash&&!Waiting?StableVitals.Deficit(balance,AtRisk,goalCost):0;}}
    string DeathHint{get{return Shortfall>0?"사망 시 구매까지 "+Shortfall.ToString("N0")+" 부족":"";}}
    void PollVitals(double now){
        if(!hudOn||readingVitals||now<nextVitals)return;
        nextVitals=now+.50;readingVitals=true;
        var receiver=vitals;
        int version=framesVersion;
        ThreadPool.QueueUserWorkItem(delegate{
            var result=GameClock.ReadVitals();
            if(!closing)win.Dispatcher.BeginInvoke(new Action(delegate{
                readingVitals=false;
                if(version!=framesVersion||receiver!=vitals||!foreground||!hudOn||Now-now>1.2)return;
                receiver.Observe(result,now);
                if(result!=null&&entered.Health<0)combatWatch.Health(result.Health,now);
            }));
        });
    }
    static string Input(int n){return n<0?"":n.ToString();}
    void FillVitals(){
        Get<TextBox>("EnterHealth").Text=Input(entered.Health);
        Get<TextBox>("EnterRisk").Text=Input(entered.Unsecured);
        Get<TextBox>("EnterTeam").Text=Input(entered.Allies);
        Get<TextBox>("EnterEnemy").Text=Input(entered.Enemies);
    }
    int EnteredValue(string name,int limit){
        string value=Get<TextBox>(name).Text.Replace(",","").Trim();
        if(value=="")return -1;
        int n;return int.TryParse(value,out n)&&n>=0&&n<=limit?n:-2;
    }
    void SetVitals(){
        var next=new VitalsSample{Health=EnteredValue("EnterHealth",100),Unsecured=EnteredValue("EnterRisk",99999),
            Allies=EnteredValue("EnterTeam",9999999),Enemies=EnteredValue("EnterEnemy",9999999)};
        if(next.Health< -1||next.Unsecured< -1){Feedback("체력은 0~100%, 미확보 영혼은 0~99,999 사이로 입력하세요.");return;}
        if(next.Allies< -1||next.Enemies< -1||next.Allies==0||next.Enemies==0||(next.Allies<0)!=(next.Enemies<0)){
            Feedback("팀 총액은 양쪽 모두 양수로 입력하거나 두 칸을 비우세요.");return;
        }
        if(HasCash&&next.Unsecured>balance){Feedback("미확보 영혼은 보유 영혼을 넘을 수 없어요.");return;}
        entered=next;Feedback("적용했어요. 빈 항목은 자동으로 확인해요.");
    }
    string teamNote="";
    const string RecoveryTitle="아군 쪽으로 물러나 회복해요";
    void DisplayVitals(int s){
        var teams=entered.Allies>0?entered:FreshVitals?vitals.Reading:null;
        bool valid=teams!=null&&teams.Allies>0&&teams.Enemies>0;
        double gap=valid?100.0*(teams.Allies-teams.Enemies)/Math.Max(teams.Allies,teams.Enemies):0;
        bool up=gap>=5,down=gap<=-5;
        teamNote=valid?(entered.Allies>0?"수동 ":"")+"팀 영혼 "+Math.Abs(gap).ToString("0.#")+"% "+(up?"우세":down?"열세":"접전"):"";
        Txt("TeamGap").Text=teamNote;
        Txt("TeamGap").Foreground=up?green:down?gold:grey;
        Txt("TeamGap").ToolTip=valid?"아군 "+teams.Allies.ToString("N0")+"  /  적군 "+teams.Enemies.ToString("N0"):"양 팀 영혼이 보이면 격차를 표시해요.";
        Txt("Ahead").Foreground=up?green:down?grey:white;
        Txt("Behind").Foreground=down?gold:up?grey:white;
        Txt("Ahead").FontWeight=up?FontWeights.Bold:FontWeights.Normal;
        Txt("Behind").FontWeight=down?FontWeights.Bold:FontWeights.Normal;
        string hp=Health<0?"체력 —":"체력 "+Health+"%"+(entered.Health>=0?" 수동":"");
        string risk=AtRisk<0?"미확보 —":HasCash&&AtRisk>balance?"미확보 확인":"미확보 "+AtRisk.ToString("N0")+(entered.Unsecured>=0?" 수동":"");
        Txt("VitalsLine").Text=Respawning?"부활 대기 중":hp+"   ·   "+risk;
        Txt("VitalsLine").Foreground=LowHealth?danger:Shortfall>0?gold:grey;
        Txt("VitalsNow").Text=hp+"    "+risk+"    "+(valid?teams.Allies.ToString("N0")+" 대 "+teams.Enemies.ToString("N0"):"팀 영혼 —");
        if(Shortfall>0){
            Txt("Buy").Text=DeathHint+"  ·  안전할 때 먼저 구매하세요.";
            Txt("Buy").Foreground=danger;
        }
        if(PlanHint!="")Txt("ItemIdea").Text=PlanHint;
        if(LowHealth){
            Txt("MainTip").Text=RecoveryTitle;
            Txt("Detail").Text="벽 뒤로 숨고 적이 따라오면 아군에게 도움을 요청해요.\n체력을 회복하고 적이 물러난 뒤 라인에 복귀해요.";
        }else if(Txt("MainTip").Text==RecoveryTitle){
            // Health can recover between clock ticks. Restore the regular card immediately.
            var tip=Playbook.Now(s);
            Txt("MainTip").Text=tip.Title;
            Txt("Detail").Text=tip.Detail;
            if(mini&&!showingRisk&&returning<0)Txt("SmTip").Text=tip.Title;
        }
        if(!Respawning&&LowHealth&&!showingRisk&&returning<0){
            Txt("WarningTitle").Text="체력 "+Health+"% · 우선 안전하게 회복";
            Txt("WarningDetail").Text=MapAligned&&LootTip!=""?LootTip+" · 안전한 길인지 먼저 확인하세요.":"교전을 멈추고 아군 쪽으로 물러나요. 엄폐 후 회복하세요.";
            Get<Border>("Warning").Visibility=Visibility.Visible;
        }
        if(!showingRisk&&returning<0&&MapAligned&&!hidePins&&!LowHealth&&BridgeTip!=""&&!rift.Near(s))
            Txt("Situation").Text=BridgeTip+" · 아군과 확인";
    }
    string PersonalAction(int s,bool aligned){
        if(LowHealth)return "체력 "+Health+"% · "+(aligned&&!hidePins&&LootTip!=""?LootTip:"후퇴 후 회복");
        string combat=CombatHint();if(combat!="")return combat;
        if(ClockReady&&objectives.Landing(s)!="")return objectives.Landing(s);
        if(ClockReady&&rift.Near(s))return "";
        if(Shortfall>0)return DeathHint;
        if(Now<noteUntil)return eventNote;
        if(aligned&&showMissing&&MissingHint!="")return MissingHint;
        if(SlotsEnabled&&slotNotice!="")return "";
        if(aligned&&!hidePins&&BridgeTip!="")return BridgeTip+" · 아군 확인";
        if(PurchaseHint!="")return PurchaseHint;
        if(reminding)return "미니맵 확인 · 적 위치와 빈 라인";
        if(aligned&&!hidePins&&LootTip!=""&&lootMode!=0)return LootTip;
        return "";
    }
 }
}
