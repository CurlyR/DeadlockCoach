using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Label=LaneCoach.DraftReader.Label;

namespace LaneCoach {
 // A frame can show all three modes (menu or match history). Read only
 // the active status, not a mode word in isolation. No OCR text is stored.
 internal static class ModeReader {
    const string ModeName="(?:rankedmatch|placementmatch|랭크(?:배정)?매치|streetbraw[li]|길거리난투|standardmatch|일반매치|match|매치)";
    const string Time=@"(?:\d{1,3}[:：]\d{2})?";
    static readonly Regex Queue=new Regex("^"+Time+"(?:finding|찾는중|searchingfor)("+ModeName+")"+Time+"$");
    static readonly Regex Progress=new Regex("^(?:matchinprogress|매치진행중)("+ModeName+"|ranked|랭크)$");
    static readonly Regex ChangeHero=new Regex(
        @"^(?:press[a-z0-9]{0,10}tochangehero|영웅을변경하려면[a-z0-9가-힣]{0,10}키를누르세요|cannotchangeheroagain|영웅을다시변경할수없습니다|\d{1,2}초동안영웅변경불가능|cannotchangeherofor\d{1,2}seconds?)$");
    static readonly Regex Cancel=new Regex(
        @"^(?:(?:hold)?[a-z0-9]{0,8}tocancelsearch|cancelsearch|[a-z0-9]{0,8}(?:길게눌러)?검색취소)$");
    static readonly Regex Round=new Regex(@"^(?:([1-5])라운드|라운드([1-5])|round([1-5]))(?:3선승제|firstto3wins)?$");
    static int RoundNumber(IEnumerable<Label> labels){
        int result=0;
        foreach(var a in labels.Where(Middle)){
            var match=Round.Match(Clean(a.Text));
            if(!match.Success)continue;
            int n=int.Parse(match.Groups[1].Value+match.Groups[2].Value+match.Groups[3].Value);
            if(result!=0&&result!=n)return 0;
            result=n;
        }
        return result;
    }
    static readonly Regex Rerolls=new Regex(@"^(?:남은리롤\d{1,2}회|\d{1,2}rero(?:ll|ii)s?remaining)$");
    static readonly Regex Choice=new Regex("^(?:[1-9]중[1-9]선택|cho[il1]ce[1-9il][o0]f[1-9il])$");

    static PlayMode FromName(string s){
        switch(s){
            case "ranked":case "랭크":case "rankedmatch":case "랭크매치":case "placementmatch":case "랭크배정매치":return PlayMode.Ranked;
            case "streetbrawl":case "streetbrawi":case "길거리난투":return PlayMode.Brawl;
            case "standardmatch":case "일반매치":case "매치":case "match":return PlayMode.Standard;
            default:return PlayMode.Unknown;
        }
    }
    static bool Near(Label a,Label b){
        return Math.Abs(a.X-b.X)<.22 && Math.Abs(a.Y-b.Y)<.135;
    }
    static bool Follows(Label a,Label b){
        if(!Near(a,b))return false;
        double line=Math.Max(a.H,b.H);
        return Math.Abs(a.Y-b.Y)<line*.65 ? b.X>a.X : b.Y>a.Y && b.Y-a.Y<line*3 && Math.Abs(a.X-b.X)<.12;
    }
    static bool Middle(Label a){return a.X>.2&&a.X<.8&&a.Y<.94;}
    static string Clean(string s){
        return Regex.Replace(s,@"[\[\](){}:：·•.…—–|]","");
    }
    static PlayMode Status(string text,Regex re){
        var m=re.Match(text.Trim('.','…',':','：','·','•','|','—','–'));
        return m.Success?FromName(m.Groups[1].Value):PlayMode.Unknown;
    }
    static bool Prefix(string text){
        return text=="ranked"||text=="랭크"||text=="랭크배정"||text=="placement"||
            text=="standard"||text=="일반"||text=="street"||text=="길거리";
    }
    internal static ModeRead Parse(IEnumerable<Label> labels,bool alreadyBrawl=false,bool inMatch=false){
        if(labels==null)return null;
        var all=labels.Where(a=>a!=null&&a.X>=0&&a.X<=1&&a.Y>=0&&a.Y<=1&&a.H>=.01&&a.H<=.19&&
            a.Text.Length>0&&a.Text.Length<80).Take(241).ToArray();
        if(all.Length==0||all.Length>240)return null;
        var words=new HashSet<string>(all.Select(a=>a.Text));
        bool archive=words.Overlaps(new[]{"매치기록","모든모드","모든매치","matchhistory","allmodes","allmatches"});
        // Avoid chat and the coach overlay. Menus and results may legitimately use the lower left.
        var ui=all.Where(a=>a.X>.30||a.Y<.44).ToArray();
        var excluded=new HashSet<string>{"private","privatematch","coop","bot","bots","coopbot","coopbotmatch",
            "herolabs","herolabsmatch","비공개","비공개매치","협동","봇","협동봇","협동봇매치","영웅실험실","영웅실험실매치"};
        var queues=new HashSet<PlayMode>();
        var active=new HashSet<PlayMode>();
        bool searching=false,playing=false,ranked=false,round=false;
        bool items=false,choice=false,roll=false,remaining=false,skip=false;
        bool draftTitle=false,draftOrdinal=false,roundStarts=false;
        foreach(var a in ui){
            string t=Clean(a.Text);
            bool cancel=Cancel.IsMatch(t);
            bool status=Regex.IsMatch(a.Text,"^"+Time+"(?:매치찾는중|searchingformatch)"+Time+"$");
            bool progress=t=="매치진행중"||t=="matchinprogress";
            bool finding=t=="finding"||t=="찾는중"||t=="searchingfor";
            searching|=cancel||status||finding;
            playing|=progress||t=="게임재개"||t=="resume"||t=="abandonmatch"||t=="매치포기"||t=="rejoin"||t=="다시참가";
            // The generic dashboard "Searching for Match" is also used in
            // ranked queues. Only "Finding Match" explicitly names Standard.
            if(!status)queues.Add(Status(a.Text,Queue));
            active.Add(Status(a.Text,Progress));
            // In the wheel layout the heading and pick number are on the
            // left and the round countdown caption sits on the far right.
            if(a.X<.28&&a.Y>.10&&a.Y<.39){
                draftTitle|=t=="아이템선택"||t=="selectitems";
                draftOrdinal|=Choice.IsMatch(t);
            }
            if(a.X>.70&&a.Y>.035&&a.Y<.36)
                roundStarts|=t=="라운드시작까지"||t=="roundbeginsin";
            if(Middle(a)){
                ranked|=ChangeHero.IsMatch(t);
                round|=Regex.IsMatch(t,"^(?:[1-5]라운드3선승제|round[1-5]firstto3wins)$");
                items|=t=="아이템선택"||t=="selectitems";
                choice|=Choice.IsMatch(t);
                roll|=t=="다시굴리기횟수사용"||t=="usereroll"||t=="usereroii";
                remaining|=Rerolls.IsMatch(t);
                skip|=t=="아이템건너뛰기"||t=="skipitem";
            }
            bool title=Middle(a)&&Round.IsMatch(t);
            bool prompt=Middle(a)&&(t=="press"||t=="영웅을변경하려면");
            if(!(cancel||status||progress||title||prompt||finding||t=="findingranked"||t=="찾는중랭크"))continue;
            foreach(var b in ui){
                if(a==b||!Near(a,b))continue;
                string u=Clean(b.Text);
                PlayMode named=FromName(u);
                if(!archive&&(cancel||status)&&u!="ranked"&&u!="랭크"&&u!="match"&&u!="매치")queues.Add(named);
                if(!archive&&progress&&u!="match"&&u!="매치")active.Add(named);
                if(title&&Middle(b)&&(u=="3선승제"||u=="firstto3wins"))round=true;
                if(!Follows(a,b))continue;
                if(prompt&&Middle(b))ranked|=ChangeHero.IsMatch(t+u);
                // A separate "Match" can be the tail of "Ranked Match".
                // Resolve the whole name before considering Standard.
                if(finding&&Prefix(u)){
                    foreach(var c in ui.Where(c=>Follows(b,c)))queues.Add(Status(t+u+c.Text,Queue));
                }
                if(finding&&(u=="매치"||u=="match")&&(t=="searchingfor"||
                    ui.Any(c=>Near(a,c)&&(Prefix(c.Text)||excluded.Contains(Clean(c.Text))||
                       (c!=a&&c!=b&&Follows(a,c)&&Follows(c,b))))))continue;
                if(finding||t=="findingranked"||t=="찾는중랭크")queues.Add(Status(t+b.Text,Queue));
            }
        }
        queues.Remove(PlayMode.Unknown);
        active.Remove(PlayMode.Unknown);
        bool scoreboard=ui.Any(a=>Round.IsMatch(a.Text))&&words.Overlaps(new[]{"총라운드시간","totalroundtime"});
        // Regular Broker offers also show reroll, remaining and skip.
        // Do not let those controls switch a lane game to Street Brawl.
        bool broker=ui.Any(a=>DraftReader.BrokerTitle(a.Text));
        bool brawl=round||scoreboard||roundStarts&&(draftTitle||draftOrdinal)||
            !broker&&(draftOrdinal&&draftTitle||(items||choice)&&new[]{items,choice,roll,remaining,skip}.Count(v=>v)>=2);
        if(archive&&queues.Count==0)return null;
        bool result=words.Overlaps(new[]{"victory","defeat","victorious","defeated","승리","패배","매치승리","매치패배","wonmatch","lostmatch"});
        bool again=words.Contains("playagain")||words.Contains("다시플레이");
        bool summary=words.Overlaps(new[]{"점수판","개인기록","그래프","매치id복사","핵심플레이어","scoreboard","personal","graphs","copymatchid","keyplayers"});
        bool cancelled=words.Overlaps(new[]{"매치취소됨","matchcancelled"})&&words.Overlaps(new[]{"은신처로돌아가는중","returningtohideout"});
        if(!searching&&!playing&&(cancelled||(again&&(result||summary))||(result&&summary)))return new ModeRead(PlayMode.Unknown,ModeCue.End);
        if(queues.Count+active.Count+(ranked?1:0)+(brawl?1:0)>1)return null;
        if(queues.Count==1)return new ModeRead(queues.First(),ModeCue.Queue);
        if(active.Count==1)return new ModeRead(active.First(),ModeCue.Live);
        if(ranked)return new ModeRead(PlayMode.Ranked,ModeCue.Pregame);
        if(brawl)return new ModeRead(PlayMode.Brawl,ModeCue.Brawl,RoundNumber(ui));
        if(searching||playing)return null;
        if((words.Contains("플레이")||words.Contains("play"))&&(words.Contains("관전")||words.Contains("watch"))&&
            words.Overlaps(new[]{"영웅","heroes","소식","news","프로필","profile"}))return new ModeRead(PlayMode.Unknown,ModeCue.Menu);
        // A match can return directly to the Atrium without a results screen.
        if((inMatch||alreadyBrawl)&&ui.Any(a=>Math.Abs(a.X-.5)<.065&&a.Y>.08&&a.Y<.15&&
                (Clean(a.Text)=="아트리움"||Clean(a.Text)=="atrium"))&&
            ui.Any(a=>Math.Abs(a.X-.5)<.065&&a.Y>.13&&a.Y<.21&&
                (Clean(a.Text)=="연습"||Clean(a.Text)=="연습공간"||Clean(a.Text)=="practicerange")))
            return new ModeRead(PlayMode.Unknown,ModeCue.Menu);
        int number=alreadyBrawl?RoundNumber(ui):0;
        return number>0?new ModeRead(PlayMode.Brawl,ModeCue.None,number):null;
    }
 }
}
