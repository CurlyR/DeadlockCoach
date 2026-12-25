using System;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Drawing;

namespace LaneCoach {
    // All seconds passed to this class use a monotonic time source.
    sealed class MatchClock {
        public bool Manual, Running, Synced, Game, Paused;
        double basis, at, sampled=-100, changed=-100, prevAt, firstAt;
        double focusAt=double.NegativeInfinity, lastCapture=double.NegativeInfinity;
        bool held;
        int frozen;
        int previous=-1, candidateCount, first;
        public int Generation { get; private set; }
        public bool Reconnecting { get { return held && Game; } }
        public bool FreshAt(double now){return Synced&&now>=sampled&&now-sampled<=3;}
        public bool Lost(double now){ return Synced && (held || now-sampled>5.0); }
        // Focus comes from the UI tick, independent of slow or failed OCR.
        // Keep the last trusted basis for validating new reads after Alt+Tab.
        public bool SetFocused(bool active,double now) {
            if(Game==active || now<focusAt)return false;
            if(Synced&&!held){frozen=Time(now);held=true;}
            Generation++;
            Game=active;
            focusAt=now;
            previous=-1;candidateCount=0;
            return true;
        }
        public int Time(double now){
            if(held)return frozen;
            double dt = Manual ? (Running?now-at:0) :
                (Synced && !Paused? Math.Min(5.0,now-at) : 0);
            return Math.Max(0,Math.Min(59999,(int)(basis+Math.Max(0,dt))));
        }
        public void Reset(){
            Generation++;
            Manual=Running=Synced=Paused=Game=held=false;
            basis=0;
            focusAt=lastCapture=double.NegativeInfinity;
            previous=-1;candidateCount=0;
            sampled=changed=-100;
        }
        public void Set(int seconds, bool run, double now){
            Reset(); Manual=true;Running=run;basis=Math.Max(0,Math.Min(59999,seconds));at=now;
        }
        public void Toggle(double now) {
            if(!Manual) {
                Set(Time(now),!Synced || Paused || Lost(now),now);
                return;
            }
            if(Running) basis+=Math.Max(0,now-at);
            at=now;Running=!Running;
        }
        public void Observe(int s,double now,bool game) {
            Observe(s,now,game,now);
        }
        public void Observe(int s,double now,bool game,double received) {
            if(Manual||now<focusAt||now<=lastCapture||received-now>1.6)return;
            lastCapture=now;
            SetFocused(game,game?now:received);
            if(!game||s<0||s>=6000)return;
            bool stale=Lost(now);
            int delta=s-previous;
            double interval=now-prevAt;
            if(previous>=0 && interval<=3.6 && delta>=0 && (delta==0 || Math.Abs(interval-delta)<1.2))candidateCount++;
            else {candidateCount=1;first=s;firstAt=now;}
            previous=s;prevAt=now;

            // Never bridge a focus change with one read. Accept a paused return
            // only after repeated agreement within the possible elapsed time.
            bool plausible=!Synced||s<=basis+(now-sampled)+1.45;
            // A persistently bad initial minute must not prevent future recovery.
            // A physically impossible jump requires a longer, advancing series.
            bool corrected=candidateCount>=4 && s-first>=3 &&
                Math.Abs((s-first)-(now-firstAt))<1.2;
            bool lockable=(plausible||corrected) && candidateCount>=2 && s>first;
            bool fixedClock=stale && plausible && s>=basis && s==first &&
                candidateCount>=3 && now-firstAt>=1.65;
            bool near=Synced && !stale && (s==basis || (s>basis && Math.Abs(s-(basis+now-at))<=1.45) ||
                  (Paused && s>basis && s-basis<=2));
            if(!near && !fixedClock && !(lockable && (!Synced||stale||candidateCount>=3)))return;
            if(fixedClock){
                Paused=true;changed=now;
            } else if(Synced && !stale && s==basis){
                if(now-changed>1.85)Paused=true;
            } else {
                Paused=false;changed=now;
            }
            basis=s;at=sampled=now;Synced=true;held=false;
        }
    }
    // The .NET Framework ProcessName lookup enumerates process information.
    // Share only the name decision, never the focus check or a process handle.
    internal sealed class WindowOwner {
        readonly Func<uint,bool> isGame;
        IntPtr window;
        uint owner,thread;
        bool allowed;
        double checkedAt;
        public WindowOwner(Func<uint,bool> lookup){isGame=lookup;}
        public bool Matches(IntPtr win,uint pid,uint tid,double now){
            lock(this){
                if(win==IntPtr.Zero||pid==0||tid==0){window=IntPtr.Zero;return false;}
                if(window!=win||owner!=pid||thread!=tid||now<checkedAt||now-checkedAt>=1){
                    window=IntPtr.Zero; // a failed lookup must invalidate the previous result
                    allowed=isGame(pid);
                    owner=pid;thread=tid;checkedAt=now;window=win;
                }
                return allowed;
            }
        }
    }
    static partial class GameClock {
        [StructLayout(LayoutKind.Sequential)] struct Rect {public int L,T,R,B;}
        [StructLayout(LayoutKind.Sequential)] struct Point {public int X,Y;}
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out Rect rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window,ref Point pt);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpi);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr handle,int id,uint mods,uint key);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr handle,int id);
        static ClockReader reader;
        public static Rectangle Roi(int w,int h){
            int width=(int)Math.Round(h*.058);
            return new Rectangle((w-width)/2,(int)Math.Round(h*.012),width,(int)Math.Round(h*.019));
        }
        static readonly WindowOwner foregroundOwner=new WindowOwner(IsGameProcess);
        static bool IsGameProcess(uint pid){
            using(var process=Process.GetProcessById((int)pid)){
                string name=process.ProcessName.ToLowerInvariant();
                return name=="deadlock"||name=="project8"||name=="citadel";
            }
        }
        static IntPtr ForegroundGame(){
            IntPtr win=GetForegroundWindow();
            uint pid=0;
            uint tid=win==IntPtr.Zero||IsIconic(win)?0:GetWindowThreadProcessId(win,out pid);
            if(!foregroundOwner.Matches(win,pid,tid,Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency))return IntPtr.Zero;
            uint current;
            return GetForegroundWindow()==win&&GetWindowThreadProcessId(win,out current)==tid&&current==pid?win:IntPtr.Zero;
        }
        internal static Rectangle ClockBox(int w,int h,Func<Rectangle,Bitmap> capture){
            var layout=Layout;
            if(!layout.Clock.Equals(ExtraLayout.ClockDefault))return layout.Area(false,w,h);
            int offset=PortraitReader.HudInset(w,h,capture);
            var box=Roi(w,h-2*offset);
            box.Offset(0,offset);
            return box;
        }
        public static int Sample(out bool game) {
            game=false;
            IntPtr previous=IntPtr.Zero;
            try{
                IntPtr win=ForegroundGame();
                if(win==IntPtr.Zero)return -1;
                game=true;
                previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
                Rect rc;Point origin=new Point();
                if(!GetClientRect(win,out rc) || !ClientToScreen(win,ref origin) || rc.R<600 || rc.B<400)return -1;
                var box=ClockBox(rc.R,rc.B,r=>ReadPart(win,origin.X+r.X,origin.Y+r.Y,r.Width,r.Height));
                if(GetForegroundWindow()!=win)return -1;
                using(Bitmap img=new Bitmap(box.Width,box.Height)){
                    using(var g=Graphics.FromImage(img))g.CopyFromScreen(origin.X+box.X,origin.Y+box.Y,0,0,box.Size);
                    if(GetForegroundWindow()!=win)return -1;
                    if(reader==null) reader=new ClockReader();
                    int result=reader.Read(img);
                    if(GetForegroundWindow()!=win){game=false;return -1;}
                    return result;
                }
            }catch(Exception){return -1;}
            finally{if(previous!=IntPtr.Zero) SetThreadDpiAwarenessContext(previous);}
        }
    }
}

