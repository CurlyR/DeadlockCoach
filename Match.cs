using System;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Drawing;

namespace LaneCoach {
    // All seconds passed to this class use a monotonic time source.
    sealed class MatchClock {
        public bool Manual, Running, Synced, Game, Paused;
        double basis, at, sampled=-100, changed=-100, prevAt;
        int previous=-1, candidateCount, first;
        public int Generation { get; private set; }
        public bool Lost(double now){ return Synced && now-sampled>5.0; }
        public int Time(double now){
            double dt = Manual ? (Running?now-at:0) :
                (Synced && !Paused? Math.Min(5.0,now-at) : 0);
            return Math.Max(0,Math.Min(59999,(int)(basis+Math.Max(0,dt))));
        }
        public void Reset(){
            Generation++;
            Manual=Running=Synced=Paused=Game=false;
            basis=0;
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
            if(Manual)return;
            Game=game;
            if(!game||s<0||s>=6000)return;
            bool stale=Lost(now);
            int delta=s-previous;
            double interval=now-prevAt;
            if(previous>=0 && interval<=3.6 && delta>=0 && Math.Abs(interval-delta)<1.2) candidateCount++;
            else {candidateCount=1;first=s;}
            previous=s;prevAt=now;

            // Initial lock needs a forward-moving clock. Larger changes need an
            // independent sequence, so one misread never skips an objective.
            bool lockable=candidateCount>=2 && s>first;
            bool near=Synced && !stale && (s==basis || (s>basis && Math.Abs(s-(basis+now-at))<=1.45) ||
                  (Paused && s>basis && s-basis<=2));
            if(!near && !(lockable && (!Synced||stale||candidateCount>=3)))return;
            if(Synced && !stale && s==basis){
                if(now-changed>1.85)Paused=true;
            } else {
                Paused=false;changed=now;
            }
            basis=s;at=sampled=now;Synced=true;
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
        static IntPtr ForegroundGame(){
            IntPtr win=GetForegroundWindow();
            uint pid;
            if(win==IntPtr.Zero||IsIconic(win)||GetWindowThreadProcessId(win,out pid)==0)return IntPtr.Zero;
            using(var process=Process.GetProcessById((int)pid)){
                string name=process.ProcessName.ToLowerInvariant();
                if(name!="deadlock" && name!="project8" && name!="citadel")return IntPtr.Zero;
            }
            return win;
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
                var box=Roi(rc.R,rc.B);
                if(GetForegroundWindow()!=win)return -1;
                using(Bitmap img=new Bitmap(box.Width,box.Height)){
                    using(var g=Graphics.FromImage(img))g.CopyFromScreen(origin.X+box.X,origin.Y+box.Y,0,0,box.Size);
                    if(GetForegroundWindow()!=win)return -1;
                    if(reader==null) reader=new ClockReader();
                    return reader.Read(img);
                }
            }catch(Exception){return -1;}
            finally{if(previous!=IntPtr.Zero) SetThreadDpiAwarenessContext(previous);}
        }
    }
}

