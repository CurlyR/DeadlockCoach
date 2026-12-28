using System;
using System.Drawing;

namespace LaneCoach {
 internal enum PlayMode { Unknown, Standard, Ranked, Brawl }
 internal enum ModeCue { None, Queue, Pregame, Brawl, Live, End, Menu }
 internal sealed class ModeRead {
    internal readonly PlayMode Mode;
    internal readonly ModeCue Cue;
    internal readonly int Round;
    internal bool Scoreboard {get;private set;}
    internal bool Countdown {get;private set;}
    internal static ModeRead FromScore(int round,bool countdown=false){
        return new ModeRead(PlayMode.Brawl,ModeCue.Brawl,round){Scoreboard=true,Countdown=countdown};
    }
    internal ModeRead(PlayMode mode,ModeCue cue,int round=0){Mode=mode;Cue=cue;Round=round;}
 }

 // Clock and three-lane evidence can rule out a brawl. Neither says whether
 // the players queued for Ranked. Hold the positive hint across focus changes.
 internal sealed class ModeTracker {
    internal PlayMode Mode {get;private set;}
    internal ModeCue Cue {get;private set;}
    internal bool InMatch {get;private set;}
    ModeRead pending;
    double pendingAt,priorAt=-100;
    int priorSeconds=-1;
    internal bool Pending {get{return pending!=null;}}
    internal void Break(){
        pending=null;priorSeconds=-1;
    }
    internal void Clear(){
        Break();Mode=PlayMode.Unknown;Cue=ModeCue.None;InMatch=false;
    }
    internal void Started(){
        if(Cue==ModeCue.Menu||Cue==ModeCue.End)Cue=ModeCue.None;
        InMatch=true;
    }
    internal bool Vote(ModeRead read,double at,bool priorClock=false){
        if(read==null||read.Cue==ModeCue.None){pending=null;return false;}
        bool another=(InMatch&&read.Cue==ModeCue.Queue)||(priorClock&&read.Cue==ModeCue.Pregame);
        if(read.Mode==Mode&&read.Cue==Cue&&!another){
            pending=null;return false;
        }
        if(pending==null||pending.Mode!=read.Mode||pending.Cue!=read.Cue||at<=pendingAt||at-pendingAt>3.6){
            pending=read;pendingAt=at;return false;
        }
        if(at-pendingAt<.28)return false;
        return Confirm(read)||another;
    }
    internal bool Confirm(ModeRead read){
        bool changed=Mode!=read.Mode||Cue!=read.Cue||(InMatch&&read.Cue==ModeCue.Queue);
        Break();
        Mode=read.Mode;Cue=read.Cue;
        InMatch=Cue==ModeCue.Brawl||Cue==ModeCue.Live||Cue==ModeCue.Pregame;
        return changed;
    }
    internal bool LaneReturn(int seconds,double at){
        double dt=at-priorAt;
        bool valid=Mode==PlayMode.Brawl&&seconds>=0&&priorSeconds>=0&&dt>=.4&&dt<=8&&
            seconds>priorSeconds&&Math.Abs(seconds-priorSeconds-dt)<1.45;
        priorAt=at;priorSeconds=seconds;
        if(valid)Clear();
        return valid;
    }
 }

 static partial class GameClock {
    static readonly CombatReader modeOcr=new CombatReader();
    internal static ModeRead MatchScreen(Bitmap image,bool alreadyBrawl=false,bool inMatch=false){
        // Sample only the current game's client. Return enum values, never raw text.
        // Score geometry is visible during combat even if the opening prompt
        // was missed while another window had focus. It does not require OCR.
        int round=BrawlHud.Round(image);
        if(round>0){
            using(var caption=image.Clone(BrawlHud.CountdownBox(image.Width,image.Height),image.PixelFormat))
                return ModeRead.FromScore(round,BrawlHud.CountdownVisible(caption));
        }
        int width=Math.Max(1440,Math.Min(1750,image.Width));
        int height=(int)Math.Round(image.Height*(double)width/image.Width);
        using(var scaled=new Bitmap(image,width,height)){
            var ocr=modeOcr.Recognize(scaled);
            return ocr==null?null:ModeReader.Parse(DraftReader.Labels(ocr,width,height),alreadyBrawl,inMatch);
        }
    }
    internal static ModeRead ReadMode(IntPtr expected,Region radar,bool checkReturn,bool scoreOnly,bool inMatch,out int seconds){
        seconds=-1;
        IntPtr prev=IntPtr.Zero;
        try{
            if(expected==IntPtr.Zero||ForegroundGame()!=expected)return null;
            prev=SetThreadDpiAwarenessContext(new IntPtr(-4));
            Rect rc;Point p=new Point();
            if(!GetClientRect(expected,out rc)||!ClientToScreen(expected,ref p)||rc.B<720||
               rc.B>4320||rc.R<rc.B||rc.R>rc.B*4||rc.R>8192)return null;
            // A confirmed Brawl normally needs just the score strip. If it
            // is hidden, still check the full client for a menu or lane HUD.
            if(checkReturn||scoreOnly){
                var box=BrawlHud.ScoreBox(rc.R,rc.B);
                using(var score=ReadPart(expected,p.X+box.X,p.Y+box.Y,box.Width,box.Height)){
                    int round=BrawlHud.CroppedRound(score,rc.B);
                    if(GetForegroundWindow()!=expected)return null;
                    if(round>0){
                        var area=BrawlHud.CountdownBox(rc.R,rc.B);
                        using(var caption=ReadPart(expected,p.X+area.X,p.Y+area.Y,area.Width,area.Height)){
                            if(GetForegroundWindow()!=expected)return null;
                            return ModeRead.FromScore(round,BrawlHud.CountdownVisible(caption));
                        }
                    }
                }
            }
            if(scoreOnly)return null;
            using(var full=ReadPart(expected,p.X,p.Y,rc.R,rc.B)){
                if(GetForegroundWindow()!=expected)return null;
                var result=MatchScreen(full,checkReturn,inMatch);
                if(result==null&&checkReturn){
                    int side=(int)Math.Round(rc.B*.49);
                    var r=radar.Box(rc.B);r.Offset(rc.R-side,rc.B-side);
                    using(var crop=full.Clone(r,full.PixelFormat)){
                        if(MapGuard.Inspect(crop)==1){
                            using(var clock=full.Clone(AdjustedClock(rc.R,rc.B),full.PixelFormat))
                                seconds=new ClockReader().Read(clock);
                        }
                    }
                }
                if(GetForegroundWindow()!=expected){seconds=-1;return null;}
                return result;
            }
        }catch(Exception){seconds=-1;return null;}
        finally{if(prev!=IntPtr.Zero)SetThreadDpiAwarenessContext(prev);}
    }
    internal static uint ProcessOf(IntPtr handle){
        uint pid;
        return GetWindowThreadProcessId(handle,out pid)==0?0:pid;
    }
    // A minimized window still belongs to the game. If the window was
    // destroyed, confirm that the process itself has gone away as well.
    internal static bool GameExited(IntPtr window,uint pid){
        if(pid==0||ProcessOf(window)==pid)return false;
        try{return !IsGameProcess(pid);}
        catch(ArgumentException){return true;}
        catch(Exception){return false;}
    }
    internal static IntPtr GameHandle(){
        try{return ForegroundGame();}catch(Exception){return IntPtr.Zero;}
    }
 }
}
