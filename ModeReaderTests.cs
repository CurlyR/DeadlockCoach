using System;
using Label=LaneCoach.DraftReader.Label;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    static Label ModeLine(string s,double y=.08,double x=.50){
        return new Label(s,x,y,.036);
    }
    static bool ReadsMode(PlayMode expected,ModeCue cue,params Label[] labels){
        var r=ModeReader.Parse(labels);
        return r!=null&&r.Mode==expected&&r.Cue==cue;
    }
    static bool NoMode(params Label[] labels){return ModeReader.Parse(labels)==null;}
    void CheckModeRead(){
        Assert(ReadsMode(PlayMode.Standard,ModeCue.Queue,ModeLine("찾는 중 - 매치 00:25")),"normal queue with elapsed time");
        Assert(ReadsMode(PlayMode.Standard,ModeCue.Queue,ModeLine("Finding"),ModeLine("Match",.14)),"split standard status");
        Assert(ReadsMode(PlayMode.Ranked,ModeCue.Queue,ModeLine("Finding Ranked Match")),"ranked queue");
        Assert(ReadsMode(PlayMode.Ranked,ModeCue.Queue,ModeLine("찾는 중 -"),ModeLine("랭크 배정 매치",.14)),"placement queue");
        Assert(ReadsMode(PlayMode.Ranked,ModeCue.Queue,ModeLine("Finding",.1,.40),ModeLine("Ranked",.1,.50),ModeLine("Match",.1,.59)),"three separate words");
        Assert(ReadsMode(PlayMode.Ranked,ModeCue.Queue,ModeLine("랭크 매치"),ModeLine("ESC: 검색 취소",.16)),"queue secondary hint");
        Assert(ReadsMode(PlayMode.Brawl,ModeCue.Queue,ModeLine("Finding Street Brawl")),"English street brawl queue");
        Assert(ReadsMode(PlayMode.Brawl,ModeCue.Queue,ModeLine("찾는 중 - 길거리 난투")),"Korean street brawl queue");
        Assert(ReadsMode(PlayMode.Ranked,ModeCue.Live,ModeLine("매치 진행 중"),ModeLine("랭크",.145)),"in-progress ranked");
        Assert(ReadsMode(PlayMode.Standard,ModeCue.Live,ModeLine("Standard Match"),ModeLine("Match in Progress",.145)),"in-progress standard");
        Assert(ReadsMode(PlayMode.Ranked,ModeCue.Pregame,ModeLine("영웅을 변경하려면 [F] 키를 누르세요",.69)),"Korean pregame");
        Assert(ReadsMode(PlayMode.Ranked,ModeCue.Pregame,ModeLine("Press",.7,.37),ModeLine("to Change Hero",.7,.55)),"prompt with binding image");
        Assert(ReadsMode(PlayMode.Ranked,ModeCue.Pregame,ModeLine("Cannot Change Hero Again",.68)),"ranked lock");
        Assert(ReadsMode(PlayMode.Brawl,ModeCue.Brawl,ModeLine("2 라운드",.32),ModeLine("3선승제",.40)),"Korean brawl round");
        Assert(ReadsMode(PlayMode.Brawl,ModeCue.Brawl,ModeLine("Round 4",.32),ModeLine("First to 3 wins",.40)),"English brawl round");
        Assert(ReadsMode(PlayMode.Brawl,ModeCue.Brawl,ModeLine("아이템 선택",.17),ModeLine("남은 리롤: 1회",.72)),"draft without item names");
        Assert(ReadsMode(PlayMode.Brawl,ModeCue.Brawl,ModeLine("Choice 1 of 3",.19),ModeLine("Use Re-Roll",.71)),"English brawl reroll");
        Assert(ReadsMode(PlayMode.Brawl,ModeCue.Brawl,ModeLine("SELECT ITEMS",.19,.12),ModeLine("Cholce 3 0f 3",.27,.09)),"wheel draft title and ordinal");
        Assert(ReadsMode(PlayMode.Brawl,ModeCue.Brawl,ModeLine("아이템 선택",.19,.12),ModeLine("라운드 시작까지...",.17,.86)),"wheel left and right captions");
        Assert(NoMode(ModeLine("아이템 선택",.19,.12),ModeLine("다시 굴리기",.88,.12)),"broker still ambiguous");
        Assert(NoMode(ModeLine("남은 리롤: 1회",.72),ModeLine("아이템 건너뛰기",.78)),"shared controls without Broker logo");
        Assert(NoMode(ModeLine("브로커",.22,.16),ModeLine("아이템 선택",.23),ModeLine("남은 리롤: 1회",.72))&&
            NoMode(ModeLine("The Broker's Offer",.20),ModeLine("Select Items",.26),ModeLine("Skip Item",.78)),
            "regular Broker is not a Brawl mode vote");
        Assert(ReadsMode(PlayMode.Brawl,ModeCue.Brawl,ModeLine("브로커",.23),ModeLine("2 라운드",.32),ModeLine("3선승제",.40)),
            "independent round evidence still works while choosing a Broker offer");
        Assert(ReadsMode(PlayMode.Unknown,ModeCue.End,ModeLine("점수판"),ModeLine("다시 플레이",.91)),"postmatch");
        Assert(ReadsMode(PlayMode.Unknown,ModeCue.Menu,ModeLine("Play"),ModeLine("Heroes"),ModeLine("Watch")),"idle menu");
        Assert(ReadsMode(PlayMode.Brawl,ModeCue.Brawl,ModeLine("총 라운드 시간"),ModeLine("4 라운드",.56)),"mid-round scoreboard");
        Assert(ReadsMode(PlayMode.Unknown,ModeCue.End,ModeLine("Round 3"),ModeLine("Total Round Time"),ModeLine("Defeat"),ModeLine("Play Again")),"brawl scoreboard at game end");
        Assert(ReadsMode(PlayMode.Unknown,ModeCue.End,ModeLine("Match Cancelled"),ModeLine("Returning to Hideout")),"cancelled match");
        foreach(var s in new[]{"Searching for Match 00:03","랭크","영웅 변경","매치","Match","Searching for Match","매치 찾는 중","길거리 난투","승리",
            "Select Items","아이템 선택","Round 2","Finding Private Match","Finding Coop Bot Match","찾는 중 - 영웅 실험실 매치",
            "Finding Ranked Match tutorial","기존 매치 진행 중","Finding Ranked Match (Bots)"}){
            Assert(NoMode(ModeLine(s)),"ignore ambiguous text: "+s);
        }
        Assert(NoMode(ModeLine("Finding",.1,.4),ModeLine("Private",.1,.5),ModeLine("Match",.1,.59)),"split private mode");
        Assert(NoMode(ModeLine("찾는 중",.1,.4),ModeLine("협동 봇",.1,.5),ModeLine("매치",.1,.59)),"split bots");
        Assert(NoMode(ModeLine("랭크 매치"),ModeLine("일반 매치"),ModeLine("길거리 난투")),"mode menu is not active play");
        Assert(NoMode(ModeLine("All Modes"),ModeLine("Ranked Match"),ModeLine("Cancel Search")),"archive cannot name a queue");
        Assert(NoMode(ModeLine("Finding Ranked Match"),ModeLine("Finding Street Brawl")),"reject conflicting modes");
        Assert(NoMode(ModeLine("Finding Ranked Match",.8,.18),ModeLine("Press F to Change Hero",.78,.16)),"ignore chat");
        Assert(NoMode(ModeLine("찾는 중 -",.08,.14),ModeLine("랭크 매치",.74,.76)),"no remote pairing");
        Assert(NoMode(ModeLine("Press F to Change Hero",.65),ModeLine("아이템 선택"),ModeLine("다시 굴리기 횟수 사용",.7)),"conflicting active signals");
        Assert(NoMode(ModeLine("Play"),ModeLine("Heroes"),ModeLine("Watch"),ModeLine("Resume")),"do not end on pause");
        if(Environment.GetEnvironmentVariable("COACH_OCR_TESTS")=="1"){
            var reader=new CombatReader();
            foreach(bool ko in new[]{true,false}){
                using(var frame=new D.Bitmap(1440,810)){
                    using(var g=D.Graphics.FromImage(frame))
                    using(var font=new D.Font(ko?"Malgun Gothic":"Arial",36,D.FontStyle.Bold,D.GraphicsUnit.Pixel))
                    using(var mid=new D.StringFormat{Alignment=D.StringAlignment.Center}){
                        g.Clear(D.Color.FromArgb(24,37,41));
                        g.DrawString(ko?"찾는 중 - 랭크 매치":"Finding Street Brawl",font,D.Brushes.White,720,55,mid);
                    }
                    var ocr=reader.Recognize(frame);
                    var vote=ocr==null?null:ModeReader.Parse(DraftReader.Labels(ocr,frame.Width,frame.Height));
                    Assert(vote!=null&&vote.Cue==ModeCue.Queue&&vote.Mode==(ko?PlayMode.Ranked:PlayMode.Brawl),
                        "Windows queue OCR "+(ocr==null?"unavailable":ocr.Text));
                }
            }
            Console.WriteLine("Windows OCR Korean and English matchmaking banners passed");
        }
        Console.WriteLine("Game mode queue, pregame, brawl, results, menu and ambiguity checks passed");
    }
 }
}
