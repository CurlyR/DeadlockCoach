using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace LaneCoach {
 partial class Coach {
    bool autoProfile=true,deathPlan=true;
    int reminder=1;
    static readonly int[] intervals={15,20,30,45,0};
    static readonly string[] filters={"전체","적군","아군","끔"};
    int reminderStart=-1,reminderLast=-1;
    double reminderEnd=-1;
    bool reminding;
    string PreferencesPath{get{return Path.Combine(profileFolder,"guide-1.txt");}}
    static readonly string[] preferenceNames={"AutoEvents","AutoSlots","BridgeTime","Tunnels","Missing","Reminder",
        "WatchCombat","Reload","Effects","Timers","ItemGrid","AutoPlan","Purchases","AutoProfile","DeathPlan","Hero"};
    int[] PreferenceValues(){
        return new[]{autoEvents?1:0,autoSlots?1:0,showBridgeTime?1:0,showTunnels?1:0,showMissing?1:0,reminder,
            showCombat?1:0,showReload?1:0,showEffects?1:0,showTimers?1:0,investmentGrid?1:0,autoPlan?1:0,
            purchaseFilter,autoProfile?1:0,deathPlan?1:0,autoHero?1:0};
    }
    static int Options(int index){return index==5?intervals.Length:index==12?filters.Length:2;}
    bool ReadPreferences(string text){
        string[] tokens=text.Trim().Split(' ');
        var state=new int[preferenceNames.Length];
        // Upgrade saved v1.5 / v1.6 preferences without losing existing switches.
        if(tokens.Length==15)tokens=tokens.Concat(new[]{"1"}).ToArray();
        if(tokens.Length!=state.Length)return false;
        for(int i=0;i<state.Length;i++)
            if(!int.TryParse(tokens[i],out state[i])||state[i]<0||state[i]>=Options(i))return false;
        ApplyPreferences(state);return true;
    }
    void ApplyPreferences(int[] v){
        autoEvents=v[0]>0;autoSlots=v[1]>0;showBridgeTime=v[2]>0;showTunnels=v[3]>0;showMissing=v[4]>0;reminder=v[5];
        showCombat=v[6]>0;showReload=v[7]>0;showEffects=v[8]>0;showTimers=v[9]>0;investmentGrid=v[10]>0;autoPlan=v[11]>0;
        purchaseFilter=v[12];autoProfile=v[13]>0;deathPlan=v[14]>0;autoHero=v[15]>0;
    }
    void SyncPreferenceLabels(){
        var v=PreferenceValues();
        for(int i=0;i<v.Length;i++){
            var b=Btn("Pref"+preferenceNames[i]);
            string value=i==5?(intervals[v[i]]>0?intervals[v[i]]+"초":"끔"):i==12?filters[v[i]]:
                i==10?(v[i]==0?"기본":"투자 바"):v[i]>0?"켜짐":"끔";
            b.Content=b.Tag+"   "+value;
            b.Background=value=="끔"?mutedBadge:clockBadge;
            b.Foreground=value=="끔"?grey:green;
        }
    }
    void SwitchPreference(int index){
        var v=PreferenceValues();v[index]=(v[index]+1)%Options(index);ApplyPreferences(v);
        if(index==0||index==14)ClearAutoEvents();
        if(index==1||index==4)ClearIntel();
        if(index==5){reminderStart=-1;reminderEnd=-1;}
        if(index>=6&&index<=10)ClearCombat();
        if(index==11||index==12)ClearShopIntel();
        if(index==11)ClearShop();
        if(index==13){profilePinned=false;profileVotes=0;}
        if(index==15){
            ForgetHero();ResetTopBar();
            ShowHeroes(null);
        }
        SyncPreferenceLabels();
        Txt("GuideResult").Text="설정을 적용했어요. 복사한 문구는 게임에서 직접 붙여 넣으세요.";
#if !TEST
        string tmp=null;
        try{
            Directory.CreateDirectory(profileFolder);
            tmp=PreferencesPath+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(tmp,String.Join(" ",v));
            if(File.Exists(PreferencesPath))File.Replace(tmp,PreferencesPath,null);
            else File.Move(tmp,PreferencesPath);
        }catch(Exception){Txt("GuideResult").Text="저장에 실패했어요. 이번 실행에만 적용합니다.";}
        finally{if(tmp!=null)try{File.Delete(tmp);}catch(Exception){}}
#endif
        PaintHud(clock.Time(Now));
    }
    void InitGuide(){
#if !TEST
        try{if(File.Exists(PreferencesPath)&&new FileInfo(PreferencesPath).Length<256)ReadPreferences(File.ReadAllText(PreferencesPath));}catch(Exception){}
#endif
        for(int i=0;i<preferenceNames.Length;i++){
            int k=i;Bind("Pref"+preferenceNames[i],()=>SwitchPreference(k));
        }
        SyncPreferenceLabels();
        Bind("Guide",OpenGuide);Bind("ToGuide",OpenGuide);Bind("ToTools",OpenTools);
        Bind("CopyTeam",CopyTeam);
    }
    void OpenGuide(){
        Modal("GuidePane","자동 안내");
        Txt("GuideResult").Text="복사한 문구는 게임에서 직접 붙여 넣으세요.";
        PaintHud(clock.Time(Now));
    }
    string TeamLine(int s){
        if(!ClockReady&&(!clock.Synced||foreground||Now-awayAt>15||!clock.FreshAt(awayAt)))return "";
        var parts=new List<Tuple<int,string>>();
        if(objectives.Respawn>s)parts.Add(Tuple.Create(objectives.Respawn,"보스 재등장 예상"));
        if(objectives.RejuvEnd>s)parts.Add(Tuple.Create(objectives.RejuvEnd,"아군 소생 최대"));
        if(rift.Open>s)parts.Add(Tuple.Create(rift.Open,"균열 개방 예상"));
        if(s<480)parts.Add(Tuple.Create(480,"슬롯 첫 등장"));
        if(nextSlot>=0&&slotDue[nextSlot]>s&&SlotsEnabled)
            parts.Add(Tuple.Create(slotDue[nextSlot],slotSites[nextSlot].Name+" 슬롯 예상"));
        parts.Add(Tuple.Create((s/300+1)*300,"다리 버프 확인"));
        return String.Join(" / ",parts.OrderBy(p=>p.Item1).Take(3).Select(p=>Stamp(p.Item1)+" "+p.Item2));
    }
    void CopyTeam(){
        string msg=TeamLine(clock.Time(Now));
        if(msg==""){Txt("GuideResult").Text="경기 시간을 다시 확인하세요.";return;}
        try{
            Clipboard.SetText(msg);
            Txt("GuideResult").Text="복사했어요. 필요한 채팅에 직접 붙여 넣으세요.";
        }catch(Exception){Txt("GuideResult").Text="클립보드를 사용할 수 없어요. 다시 눌러 주세요.";}
    }
    void Remind(int seconds,bool eligible,double now){
        int period=intervals[reminder];
        if(!eligible||period==0||seconds<reminderLast||seconds-reminderLast>4){
            reminderStart=-1;reminderEnd=-1;
        }
        reminderLast=seconds;
        if(eligible&&period>0){
            if(reminderStart<0)reminderStart=seconds;
            if(seconds-reminderStart>=period){reminderEnd=now+1.7;reminderStart=seconds;}
        }
        reminding=eligible&&period>0&&now<reminderEnd;
    }
    string DeathAdvice(int s){return "부활 "+RespawnLeft+"초 · "+RevivePlan();}
    string RevivePlan(){
        string buy=Waiting||!HasCash?"구매 확인":goalCost<=0?"다음 목표 확인":
            balance>=goalCost?(GoalName!=""?GoalName+" 구매":"구매 가능"):(goalCost-balance).ToString("N0")+" 부족";
        string back=tracking&&movement.Lane<0?"빈 라인 확인":(lane==0?"왼쪽":lane==1?"중앙":"오른쪽")+" 복귀";
        return buy+" · "+back;
    }
    void ClearGuidance(){
        ClearIntel();ClearAutoEvents();ClearCombat();ClearShopIntel();
        reminderStart=reminderLast=-1;reminderEnd=-1;reminding=false;
        profileVotes=0;
    }
    void ResetGuidance(){
        ClearGuidance();ResetAutoEvents();ResetIntel();ResetShopIntel();
        profilePinned=false;
    }
    void DisplayGuide(int s){
        var small=Txt("StructureLine");var info=Txt("LiveInfo");
        string structures=MapAligned?StructureHint:"";
        small.Text=structures;
        small.Visibility=structures==""?Visibility.Collapsed:Visibility.Visible;
        string combat=CombatHint(),cooldown=CooldownHint(s),forecast=Forecast(s);
        string missing=MapAligned&&showMissing?MissingHint:"";
        bool safe=!showingRisk&&returning<0&&!QuietMap&&!LowHealth&&!Respawning&&combat=="";
        bool objectivesSoon=rift.Near(s)||objectives.Landing(s)!=""||BridgeCountdown!="";
        Remind(s,safe&&MapAligned&&ClockMoving&&foreground&&!Blocking&&!objectivesSoon&&
            missing==""&&slotNotice==""&&!hidePins,Now);
        string tip=Respawning?"":combat!=""?combat:forecast!=""?forecast:
            cooldown!=""?cooldown:PurchaseHint!=""?PurchaseHint:IntelStatus;
        info.Text=tip;
        info.ToolTip=tip;
        info.Foreground=combat!=""?danger:forecast!=""?gold:green;
        info.Visibility=tip==""?Visibility.Collapsed:Visibility.Visible;
        if(Respawning&&deathPlan){
            Txt("Situation").Text="부활 준비 · "+RespawnLeft+"초";
            Txt("Situation").Foreground=gold;
            Get<Border>("Warning").Visibility=Visibility.Visible;
            Txt("WarningTitle").Text="부활까지 "+RespawnLeft+"초";
            Txt("WarningDetail").Text=RevivePlan()+"\n"+Txt("SmNext").Text;
            Txt("Destination").Text="부활 후 아군과 복귀할 라인을 확인하세요";
            Txt("SmTip").Text=DeathAdvice(s);
        }else if(!showingRisk&&returning<0&&!LowHealth){
            string banner=combat!=""?combat:objectivesSoon?"":missing!=""?missing:
                Now<noteUntil||slotNotice!=""?"":PurchaseHint!=""?PurchaseHint:reminding?"미니맵 확인 · 적 위치와 빈 라인":"";
            if(banner!=""){
                Txt("Situation").Text=banner;
                Txt("Situation").Foreground=combat!=""||missing!=""?gold:green;
                if(mini)Txt("SmTip").Text=banner;
            }
        }
        if(Shortfall>0&&forecast!="")Txt("Buy").Text=DeathHint+"  ·  "+forecast;
        if(Blocking&&Get<StackPanel>("GuidePane").Visibility==Visibility.Visible){
            Txt("DetectionInfo").Text=(hudOn?ProfileName+"   ·   "+(autoEvents?EventStatus:"목표 판독 끔"):"HUD 인식 꺼짐");
            Txt("DetectionMap").Text=MapSuspended?"지도 안내 일시 중지":IntelStatus!=""?IntelStatus:"지도   ·   위치와 지점 표식 확인 시 표시";
            Txt("DetectionShop").Text=PurchaseStatus!=""?PurchaseStatus:"구매   ·   확인된 항목 대기 중";
            var msg=TeamLine(s);
            Btn("CopyTeam").IsEnabled=msg!="";
            Txt("TeamMessage").Text=msg==""?"시계가 연결되면 가까운 목표를 경기 시각으로 정리해요.":msg;
        }
    }
 }
}
