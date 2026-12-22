using System;
using System.Collections.Generic;
using System.Windows.Controls;

namespace LaneCoach {
 // All three events are confirmed separately. An unrecorded use is unknown.
 sealed class ObjectiveClocks {
    public int LastBoost=-1,Crystal=-1,Kill=-1,Count;
    // A visible countdown gives an endpoint without establishing a use, kill
    // number, or capture. Keep these observations separate from manual events.
    readonly int[] readEnd={-1,-1,-1,-1,-1},readAt={-1,-1,-1,-1,-1};
    int activeBoostEnd=-1,lastBuffEnd=-1;
    public bool Automatic(int key){return readEnd[key]>=0;}
    public int Respawn {get{return Automatic(3)?readEnd[3]:Kill<0?-1:Kill+(Count==1?420:Count==2?360:300);}}
    public int RejuvEnd {get{return Automatic(4)?readEnd[4]:Crystal<0?-1:Crystal+180;}}
    public int BoostDue {get{return Automatic(2)?readEnd[2]:LastBoost<0?360:LastBoost+360;}}
    public void ForgetRead(int key){
        readAt[key]=readEnd[key]=-1;
        if(key==2)activeBoostEnd=-1;
    }
    // Unlike a fixed cooldown, the buff can run out of charges early.
    // Withdraw an unconfirmed estimate, but never extend the same buff.
    public void CheckCoverage(int s){
        if(Automatic(4)&&readEnd[4]>s&&s-readAt[4]>6)ForgetRead(4);
    }
    public void ReadEnd(int key,int s,int end,bool active){
        if(key<2||key>4||end<=s||end-s>(key==2?360:key==3?420:180))return;
        if(key==2&&(s<360||end<719))return;
        if(key==4&&lastBuffEnd>s){
            if(Math.Abs(lastBuffEnd-end)>2)return;
            end=lastBuffEnd;
        }
        int existing=key==2?BoostDue:key==3?Respawn:RejuvEnd;
        if(existing>s){
            // A new crystal does not extend the buff. Never restart a live
            // timer after a spurious OCR jump or replace a manual correction.
            if(!Automatic(key)||Math.Abs(existing-end)>2)return;
            end=existing;
        }
        readAt[key]=s;readEnd[key]=end;
        if(key==4)lastBuffEnd=end;
        if(key==2&&active)activeBoostEnd=end-328;
    }
    public void Reset(){
        LastBoost=Crystal=Kill=lastBuffEnd=-1;Count=0;
        for(int k=2;k<=4;k++)ForgetRead(k);
    }
    public void Rewind(int s){
        if(readAt[4]>s+2||lastBuffEnd>s+182)lastBuffEnd=-1;
        for(int k=2;k<=4;k++)if(readAt[k]>s+2)ForgetRead(k);
        if(LastBoost>s+2)LastBoost=-1;
        if(Crystal>s+2)Crystal=-1;
        if(Kill>s+2){Kill=-1;Count=0;}
    }
    public string Landing(int s){
        if(Automatic(3)||Kill<0||s<Kill||s>=Kill+12||Crystal>=Kill||RejuvEnd>s)return "";
        return s<Kill+7?"수정 착지 약 "+(Kill+7-s)+"초 · 입구 경계":"수정 착지 확인 · 강한 근접 공격";
    }
    public string Boost(int s){
        if(s<360)return "가속 개방 "+Playbook.Stamp(360-s);
        if(!Automatic(2)&&LastBoost<0)return "가속 상태 확인";
        int active=Automatic(2)?activeBoostEnd:LastBoost+32;
        if(s<active)return "가속 중 "+Playbook.Stamp(active-s);
        return s<BoostDue?"가속 대기 "+Playbook.Stamp(BoostDue-s):"가속 준비 예상";
    }
    public string Record(int key,int s,int count){
        if(key==2){
            if(s<360)return "집라인 가속은 06:00부터 기록할 수 있어요.";
            if(!Automatic(2)&&s<BoostDue)return "가속 대기 중이에요. 잘못 기록했다면 지운 뒤 다시 입력하세요.";
            ForgetRead(2);
            LastBoost=s;return "가속 사용 · "+Playbook.Stamp(s);
        }
        if(key==3){
            if(!Automatic(3)&&s<Respawn)return "보스 재등장 전이에요. 이전 기록을 먼저 확인하세요.";
            ForgetRead(3);
            Kill=s;Count=count>0?count:Count+1;
            if(Crystal<Kill)Crystal=-1;
            return "보스 "+Count+"회 처치 · "+Playbook.Stamp(Respawn)+" 재등장 예상";
        }
        if(s<Kill)return "수정 획득은 보스 처치 이후로 맞춰 주세요.";
        if(!Automatic(4)&&s<RejuvEnd)return "소생 시각을 고치려면 먼저 기록을 지우세요.";
        ForgetRead(4);lastBuffEnd=-1;
        Crystal=s;return "소생 수정 · "+Playbook.Stamp(RejuvEnd)+"까지 예상";
    }
    public void Clear(int key){
        ForgetRead(key);
        if(key==2)LastBoost=-1;
        if(key==3){Kill=-1;Count=0;}
        if(key==4)Crystal=lastBuffEnd=-1;
    }
    public string Nearest(int s,out int left){
        left=int.MaxValue;
        string title="";
        foreach(int key in new[]{4,3,2}){
            int due=key==4?RejuvEnd:key==3?Respawn:LastBoost>=0||Automatic(2)?BoostDue:-1;
            if(due<0||due-s< -5||due-s>=left)continue;
            left=due-s;
            title=key==4?"소생 종료 예상":key==3?"보스 재등장 예상":"가속 준비 예상";
        }
        return title;
    }
 }
 partial class Coach {
    readonly ObjectiveClocks objectives=new ObjectiveClocks();
    readonly bool[] eventKeys=new bool[6];
    bool eventBound;
    double noteUntil=-1;
    string eventNote="";
    void EventKeys(bool enable){
        if(eventBound==enable)return;
        eventBound=enable;
        var missing=new List<string>();
        for(int i=1;i<=5;i++){
            if(!enable&&eventKeys[i])GameClock.UnregisterHotKey(hwnd,90+i);
            eventKeys[i]=enable&&GameClock.RegisterHotKey(hwnd,90+i,0x4002,(uint)(0x6F+i));
            if(enable&&!eventKeys[i])missing.Add("F"+i);
        }
        if(enable)Txt("KeyConflicts").Text=missing.Count==0?"":"다른 앱에서 사용 중인 단축키  Ctrl + "+String.Join(", ",missing);
    }
    void GameEvent(int key){
        System.Drawing.Rectangle client;
        if(!eventKeys[key]||Blocking||!GameClock.ActiveClient(out client))return;
        if(key==5){CycleLoot();Feedback(LootModeText);}
        else if(key==1){
            PeekSnack();
            Feedback(hidePins?"표식 보이기를 먼저 선택하세요":!MapAligned?"간식 · 지도 확인 필요":LootTip==""?"간식 · 근처 위치 확인 중":LootTip);
        }else RecordNow(key,true);
    }
    void Feedback(string label){
        eventNote=label;noteUntil=Now+3;
        Txt("ToolsResult").Text=label;
        PaintHud(clock.Time(Now));
    }
    void RecordNow(int key,bool hot){
        int s=clock.Time(Now),stamp=s;
        string time=hot?"":Get<TextBox>("EventStamp").Text.Trim();
        bool frozen=!foreground&&clock.FreshAt(awayAt)&&Now-awayAt<=15;
        if(!ClockReady&&(!clock.Synced||(!frozen&&time==""))){
            Feedback("시계를 연결하거나 경기 시간을 직접 맞춰 주세요.");return;
        }
        if(time!=""){
            stamp=ReadTime(time);
            if(stamp<0||stamp>s){Feedback("현재 경기 시각까지의 분과 초를 입력하세요.");return;}
        }
        int count=hot?0:Get<ComboBox>("KillNumber").SelectedIndex;
        int before=key==2?objectives.LastBoost:key==3?objectives.Kill:objectives.Crystal;
        bool wasAuto=objectives.Automatic(key);
        string result=objectives.Record(key,stamp,count);
        int after=key==2?objectives.LastBoost:key==3?objectives.Kill:objectives.Crystal;
        if(before!=after||wasAuto&&!objectives.Automatic(key))EventEdited(key);
        Feedback(result);
        if(!hot){
            Get<TextBox>("EventStamp").Clear();
            Get<ComboBox>("KillNumber").SelectedIndex=0;
        }
    }
    void InitTools(){
        Bind("Tools",OpenTools);
        Bind("LootFilter",()=>{CycleLoot();PaintHud(clock.Time(Now));});
        Bind("Snack",()=>{PeekSnack();ClosePanel();});
        for(int i=2;i<=4;i++){
            int key=i;
            Bind("Stamp"+i,()=>RecordNow(key,false));
            Bind("Undo"+i,()=>{objectives.Clear(key);EventEdited(key);Feedback("기록을 지웠어요.");});
        }
        Bind("ApplyVitals",SetVitals);
        Bind("AutoVitals",()=>{entered=new VitalsSample();FillVitals();Feedback("네 항목 모두 화면 인식으로 전환했어요.");});
        Bind("MapPause",()=>{PauseMap(!mapPaused);PaintHud(clock.Time(Now));});
        InitProfiles();
    }
    void OpenTools(){
        Modal("ToolsPane","경기 도구");
        FillVitals();Get<TextBox>("EventStamp").Clear();Get<ComboBox>("KillNumber").SelectedIndex=0;
        Txt("ToolsResult").Text="자동 기록이 빠졌을 때만 보정하세요. 처치 시각을 직접 기록하면 수정 착지도 안내해요.";
        PaintHud(clock.Time(Now));
    }
    void ResetTools(){
        objectives.Reset();ResetGuidance();ResetPlan();ClearLoot();ClearVitals();entered=new VitalsSample();
        noteUntil=-1;eventNote="";currentDest="";
    }
    string ReturnGuide(int laneIndex,int s){
        return (laneIndex==0?"왼쪽":laneIndex==1?"중앙":"오른쪽")+" 복귀 확인 · "+objectives.Boost(s);
    }
    string Tagged(int key,string label){return AutoTag(key)==""?label:"자동 · "+label;}
    void DisplayTools(int s){
        if(ClockReady)objectives.Rewind(s);
        var o=objectives;
        string boost=o.Boost(s);
        string boss=o.Respawn<0?"보스 처치 미기록":s>=o.Respawn?"보스 재등장 확인":"보스 재등장 "+Stamp(o.Respawn-s);
        string crystal=o.RejuvEnd<0?"소생 수정 미기록":s>=o.RejuvEnd?"소생 종료 예상":"소생 최대 "+Stamp(o.RejuvEnd-s);
        Txt("Event2").Text=Tagged(2,boost);
        Txt("Event3").Text=Tagged(3,o.Count>0&&o.Kill>=0&&!o.Automatic(3)?o.Count+"회 · "+boss:boss);
        Txt("Event4").Text=Tagged(4,crystal);
        Txt("EventTime").Text=Stamp(s)+(ClockReady?" 기준":" 고정");
        Txt("BoostLine").Text=Tagged(2,boost);
        Txt("BossLine").Text=o.Respawn<0?"보스 처치   Ctrl+F3":Tagged(3,boss);
        Txt("CrystalLine").Text=o.Landing(s)!=""?o.Landing(s):o.RejuvEnd<0?"수정 획득   Ctrl+F4":Tagged(4,crystal);
        Txt("CrystalLine").Foreground=o.RejuvEnd>s?green:grey;
        Btn("LootFilter").Content=LootModeText;
        Btn("MapPause").Content=mapPaused?"지도 안내 켜기":"지도 안내 끄기";
        if(!showingRisk&&returning<0&&!LowHealth){
            if(o.Landing(s)!="")Txt("Situation").Text=o.Landing(s);
            else if(Now<noteUntil)Txt("Situation").Text=eventNote;
        }
        if(!mini||showingRisk||returning>=0)return;
        string hint=PersonalAction(s,MapAligned);
        if(hint!="")Txt("SmTip").Text=hint;
        int left;
        string title=o.Nearest(s,out left);
        if(ClockReady&&title!=""&&left<=30&&!rift.Near(s)&&left<=Playbook.Goals[currentGoal].Time-s)
            Txt("SmNext").Text=(left>0?Stamp(left)+" 후 · ":"지금 · ")+title;
    }
 }
}
