using System.Collections.Generic;

namespace LaneCoach {
 partial class Coach {
    // A deliberate "나" selection can correct the HUD. Browsing another
    // build or remembering an expired portrait is not a hero selection.
    int ActionHeroId{get{
        if(lanePicks[0]!=0)return lanePicks[0];
        var hero=CurrentHero;
        return hero==null||LaneOccupied(hero.Id,0)?0:hero.Id;
    }}

    // Compact actions for the two-line overlay. The dashboard pairs the
    // same action with the mission and longer guidance from role-guide.tsv.
    enum RoleStep { Rotate, Pressure, Fight, Base, Urn, Boss, Defend, None }
    static readonly string[] roleTopics={
        "합류 준비","구조물 압박","한타 준비","후반 운영","단지와 다리","보스 재등장 준비","팀 영혼 열세"
    };
    static readonly Dictionary<string,string[]> roleMoves=new Dictionary<string,string[]>{
        {"하드캐리",new[]{
            "병사를 밀고 아군 쪽 캠프를 돌아요",
            "아군 병사가 닿으면 건물을 쏴요",
            "앞줄 뒤에서 가까운 적부터 쏴요",
            "아군과 함께 병사를 밀고 건물을 쏴요",
            "단지 쪽 라인을 밀고 뒤에서 엄호해요",
            "가까운 병사를 밀고 보스 쪽에 합류해요",
            "우리 건물 앞에서 막타로 영혼을 모아요"}},
        {"소프트캐리",new[]{
            "핵심 아이템을 사면 옆 라인에 합류해요",
            "병사를 밀고 아군과 빈 라인을 압박해요",
            "아군이 묶은 적에게 화력을 모아요",
            "교전에서 이기면 열린 라인을 밀어요",
            "가까운 아군과 단지 운반자를 엄호해요",
            "아군과 보스 입구로 오는 적을 막아요",
            "건물 근처에서 아군과 한 명을 노려요"}},
        {"프론트라인",new[]{
            "아군이 따라오면 길목을 먼저 잡아요",
            "아군이 건물을 쏠 동안 입구를 막아요",
            "아군 사수 앞에서 적의 진입을 막아요",
            "아군과 거리를 맞춰 한 엄폐물씩 전진해요",
            "운반자 앞에서 적의 접근을 막아요",
            "아군과 보스 입구의 엄폐물을 잡아요",
            "건물 앞에서 아군의 퇴로를 지켜요"}},
        {"암살자",new[]{
            "퇴로를 정하고 옆길로 돌아가요",
            "건물을 지키러 혼자 오는 적을 노려요",
            "앞줄이 붙으면 적 후방 한 명을 노려요",
            "홀로 나온 적을 잡고 아군에게 돌아가요",
            "운반자를 쫓는 적을 옆에서 노려요",
            "퇴로를 남기고 보스 옆길을 살펴요",
            "깊이 들어온 적을 아군과 끊어내요"}},
        {"픽",new[]{
            "아군과 길목에서 혼자 오는 적을 노려요",
            "수비하러 나온 적을 아군 앞에 묶어요",
            "아군이 쏠 수 있는 적을 찍고 묶어요",
            "먼저 나온 적을 묶고 빗나가면 빠져요",
            "단지 길목에서 먼저 나온 적을 묶어요",
            "보스 입구로 먼저 오는 적을 묶어요",
            "우리 건물 쪽에 들어온 적을 묶어요"}},
        {"서포터",new[]{
            "가까운 아군과 함께 옆 라인에 합류해요",
            "건물을 치는 아군 곁에서 퇴로를 봐요",
            "먼저 물린 아군을 위해 보호기를 아껴요",
            "주력 사수 곁에서 적의 진입을 끊어요",
            "운반자 곁에서 추격을 끊을 스킬을 아껴요",
            "보스 입구를 지키는 아군을 엄호해요",
            "후퇴하는 아군 곁에서 추격을 끊어요"}}
    };
    RoleStep RoleMoment(int s){
        if(s<480||DraftActive||!ClockReady||ActionHeroId==0)return RoleStep.None;
        // Match the 5% team comparison in DisplayVitals. A missing total
        // does not imply a deficit. No additional captures are required.
        var teams=entered.Allies>0?entered:FreshVitals?vitals.Reading:null;
        if(teams!=null&&teams.Allies>0&&teams.Enemies>0&&
            100L*teams.Allies<=95L*teams.Enemies)return RoleStep.Defend;
        int boss=objectives.Respawn;
        if(boss>s&&boss-s<=45)return RoleStep.Boss;
        // Check routes around the five-minute window. This isn't evidence
        // of a carrier, a live buff, or a particular enemy position.
        if(s>=555&&(s%300>=255||s%300<45))return RoleStep.Urn;
        return s<720?RoleStep.Rotate:s<1200?RoleStep.Pressure:s<1800?RoleStep.Fight:RoleStep.Base;
    }
    void PaintRolePanel(RoleStep step){
        int id=ActionHeroId;
        string role=lessons[id].Role;
        var plan=roles[role];
        Txt("LanePlanTitle").Text=LaneName(id)+"  ·  "+role+" 행동 추천";
        Txt("LaneTarget").Text=roleTopics[(int)step];
        laneTitles[0].Text="역할";laneTitles[1].Text="지금";laneTitles[2].Text=step==RoleStep.Fight?"승리 후":"한타";
        laneLines[0].Text=plan[0];
        laneLines[1].Text=roleMoves[role][(int)step];
        laneLines[2].Text=step==RoleStep.Fight?roleMoves[role][(int)RoleStep.Base]:plan[3];
    }
    int stripHero;
    bool TryRoleNotice(int s){
        if(s<480||!OverlayEnabled||!ClockMoving||DraftActive||LaneBrokerShowing||MapSuspended||
           showingRisk||LowHealth||QuietMap||returning>=0||Now<peekUntil||Now<noteUntil||
           Shortfall>0||manualPin.HasValue||CombatHint()!=""||rift.Near(s)||objectives.Landing(s)!=""||
           BridgeLeft(s)>0||MapAligned&&MissingHint!=""||SlotsEnabled&&slotNotice!="")return false;
        var step=RoleMoment(s);
        if(step==RoleStep.None)return false;
        int id=ActionHeroId;
        string role=lessons[id].Role;
        string action=roleMoves[role][(int)step];
        if(stripHero==id&&laneStripText.Text==action)return true;
        stripHero=id;
        laneStripHead.Foreground=step==RoleStep.Defend?foeBrush:green;
        laneStripHead.Text=LaneName(id)+"  ·  "+role+"  ·  "+roleTopics[(int)step];
        laneStripText.Text=action;
        return true;
    }
 }
}
