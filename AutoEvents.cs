using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace LaneCoach {
 sealed class EventSample {
    // Values are remaining seconds, never a guessed timestamp.
    public int Death=-1,Boost=-1,Boss=-1,Crystal=-1;
    public bool BoostActive;
 }
 sealed class EventTrack {
    int previous=-1,at=-1,first=-1;
    double frame=-100;
    public void Clear(){previous=first=at=-1;frame=-100;}
    // Require a falling timer, not a static score. Allow one second of
    // disagreement between the match and the displayed countdown.
    public int Confirm(int s,int remaining,double stamp){
        if(remaining<=0){Clear();return -1;}
        bool near=previous>=0&&stamp>frame&&stamp-frame<=1.8&&s>=at&&s-at<=2&&
            remaining<=previous&&Math.Abs(s+remaining-first)<=1;
        if(!near)first=s+remaining;
        bool accepted=near&&s>at&&previous>remaining;
        // Keep the first half of a pair while one display is between ticks.
        if(near&&s>at&&previous==remaining&&s-at==1)return -1;
        previous=remaining;at=s;frame=stamp;
        return accepted?s+remaining:-1;
    }
 }
 static partial class GameClock {
    static readonly EventHud eventHud=new EventHud();
    internal static EventSample EventSnapshot(Region map,bool detail,bool clocked,bool mapUsable){
        IntPtr old=IntPtr.Zero;
        try{
            var win=ForegroundGame();
            if(win==IntPtr.Zero)return null;
            old=SetThreadDpiAwarenessContext(new IntPtr(-4));
            Rect rc;Point p=new Point();
            if(!GetClientRect(win,out rc)||!ClientToScreen(win,ref p)||rc.B<720||rc.R<rc.B)return null;
            var sample=eventHud.Measure(rc.R,rc.B,map,detail,clocked,mapUsable,
                b=>ReadPart(win,p.X+b.X,p.Y+b.Y,b.Width,b.Height));
            return GetForegroundWindow()==win?sample:null;
        }catch(Exception){return null;}
        finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
    }
 }

 // The native layout uses 1080-height coordinates. Crop only the status
 // panels in the foreground client. The same path runs over offline fixtures.
 sealed class EventHud {
    readonly SoulReader number=new SoulReader();
    readonly ClockReader clock=new ClockReader();
    OcrEngine captions;
    internal EventSample Measure(int w,int h,Region map,bool detail,bool clocked,bool mapUsable,Func<Rectangle,Bitmap> capture){
        var r=new EventSample();
        double f=h/1080.0;
        Func<double,int> px=d=>(int)Math.Round(d*f);
        Func<int,int,int,int,int,Bitmap> part=(anchor,x,y,width,height)=>{
            var box=new Rectangle(anchor+px(x),px(y),px(width),px(height));
            if(!new Rectangle(0,0,w,h).Contains(box))return null;
            return capture(box);
        };
        var bounds=new Rectangle(0,0,w,h);
        var normal=DeathArea(w,h,false);
        var shop=DeathArea(w,h,true);
        if(bounds.Contains(normal))using(var panel=capture(normal))r.Death=DeathSeconds(panel);
        if(r.Death<0&&bounds.Contains(shop))using(var panel=capture(shop))r.Death=DeathSeconds(panel);
        if(!clocked)return r;
        using(var top=part(w/2,-107,84,139,62)){
            // Only the friendly (left) charge panel. Never read the enemy
            // timer and never start a buff merely because the boss died.
            r.Crystal=ReadPanel(top,36,48,180,false);
            r.Boss=ReadPanel(top,105,44,420,true);
        }
        if(detail){
            using(var badge=part(w,-407,995,45,45))r.Boost=ZipCooldown(badge);
            if(mapUsable){
                int side=(int)Math.Round(h*.49);
                var crop=map.Box(h);
                int cx=w-side+crop.Left+crop.Width/2,cy=h-side+crop.Top+crop.Height/2;
                int half=Math.Max(16,(int)Math.Round(crop.Width*.065));
                var box=new Rectangle(cx-half,cy-half/2,half*2,half);
                if(new Rectangle(0,0,w,h).Contains(box))using(var center=capture(box)){
                    int value=ClockDigits(center,420);
                    if(value>0)r.Boss=r.Boss>0&&Math.Abs(r.Boss-value)>1?-1:value;
                }
            }
        }
        if(r.Boost<0&&r.Death<0)using(var qol=part(w/2,-350,1008,190,58)){
            bool active;
            r.Boost=QolBoost(qol,out active);r.BoostActive=active;
        }
        return r;
    }
    static bool Red(Color c){return c.R>=200&&c.G<=125&&c.B<=125&&c.R-c.G>=100&&Math.Abs(c.B-c.G)<33;}
    static bool White(Color c){return c.G>=155&&Math.Abs(c.R-c.G)<32&&Math.Abs(c.B-c.G)<32;}
    static bool Black(Color c){return Math.Max(c.R,Math.Max(c.G,c.B))<55;}
    internal static Rectangle DeathArea(int w,int h,bool shop){
        double scale=h/1080.0;
        Func<int,int> px=value=>(int)Math.Round(value*scale);
        return shop?new Rectangle(px(20),px(16),px(300),px(60)):
            new Rectangle(w/2-px(150),px(755),px(300),px(175));
    }
    // A spectator can see someone else's ability bar even without a match
    // clock. Checking the banner shape does not require the OCR engine.
    internal static Rectangle DeathDigits(Bitmap panel){
        if(panel==null)return Rectangle.Empty;
        // Validate the red respawn banner and the adjoining black number
        // panel, also when the open shop has moved the banner to top-left.
        int start=-1,last=-1,good=0;
        double scale=panel.Width/300.0;
        for(int y=0;y<panel.Height;y+=2){
            int red=0,black=0;
            for(int i=0;i<14;i++)
                if(Red(panel.GetPixel((int)((6+13*i)*scale),y)))red++;
            if(red<6)continue;
            for(int i=0;i<12;i++)
                if(Black(panel.GetPixel((int)((222+6*i)*scale),y)))black++;
            if(black<5)continue;
            if(start<0)start=y;
            last=y;good++;
        }
        if(start<0||good<13*scale||last-start>55*scale)return Rectangle.Empty;
        var area=new Rectangle((int)(218*scale),start,(int)(80*scale),last-start+1);
        var digits=Ink(panel,area,White);
        if(digits.Height<16*scale||digits.Height>34*scale||digits.Width>64*scale)return Rectangle.Empty;
        return digits;
    }
    internal int DeathSeconds(Bitmap panel){
        var digits=DeathDigits(panel);
        if(digits.IsEmpty)return -1;
        int value=ReadNumber(panel,digits);
        return value>0&&value<=150?value:-1;
    }
    static Rectangle Ink(Bitmap src,Rectangle region,Func<Color,bool> accept){
        int x0=src.Width,y0=src.Height,x1=-1,y1=-1;
        for(int y=Math.Max(region.Top,0);y<Math.Min(region.Bottom,src.Height);y++)
        for(int x=Math.Max(region.Left,0);x<Math.Min(region.Right,src.Width);x++){
            if(!accept(src.GetPixel(x,y)))continue;
            x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);
        }
        return x1<x0?Rectangle.Empty:Rectangle.FromLTRB(x0,y0,x1+1,y1+1);
    }
    int ReadNumber(Bitmap src,Rectangle digits){
        if(digits.IsEmpty)return -1;
        // OCR can ignore a narrow two-glyph string such as "21". Appending
        // a fixed zero pair gives a longer word with a verifiable suffix.
        int h=digits.Height;
        if(digits.Width>h*.90&&digits.Width<h*2.7){
            using(var image=new Bitmap(digits.Width+h*2+6,h+6)){
                using(var g=Graphics.FromImage(image))
                using(var pen=new Pen(Brushes.White,Math.Max(2,h*.17f))){
                    g.Clear(Color.Black);
                    g.DrawImage(src,3,3,digits,GraphicsUnit.Pixel);
                    for(int i=0;i<2;i++)g.DrawEllipse(pen,3+digits.Width+h*(.19f+i*.78f),3+.08f*h,h*.5f,h*.84f);
                }
                int extended=number.Read(image);
                if(extended>0&&extended%100==0)return extended/100;
            }
        }
        digits.Inflate(2,2);
        digits.Intersect(new Rectangle(0,0,src.Width,src.Height));
        using(var patch=src.Clone(digits,PixelFormat.Format32bppRgb))return number.Read(patch);
    }
    internal int ItemSeconds(Bitmap strip,Rectangle box){
        var ink=Ink(strip,box,White);
        if(ink.Height<box.Height*.33||ink.Height>box.Height*.92||ink.Width<ink.Height*.23||
           ink.Width>ink.Height*2.7||Math.Abs(ink.Left+ink.Width*.5-box.Left-box.Width*.5)>box.Width*.18||
           Math.Abs(ink.Top+ink.Height*.5-box.Top-box.Height*.5)>box.Height*.21)return 0;
        int n=ReadNumber(strip,ink);
        return n>0&&n<=180?n:0;
    }
    internal int ZipCooldown(Bitmap badge){
        if(badge==null)return -1;
        int ring=0;
        double f=badge.Width/45.0;
        for(int i=0;i<22;i++){
            double angle=i*Math.PI/11;
            Color c=badge.GetPixel((int)((22.5+20*Math.Cos(angle))*f),(int)((22.5+20*Math.Sin(angle))*f));
            if(c.G>=115&&Math.Abs(c.R-c.G)<65&&Math.Abs(c.B-c.G)<65)ring++;
        }
        if(ring<14)return -1;
        var roi=new Rectangle((int)(6*f),(int)(16*f),(int)(33*f),(int)(19*f));
        var digits=Ink(badge,roi,White);
        if(digits.Height<8*f||digits.Height>17*f)return -1;
        int n=ReadNumber(badge,digits);
        return n>0&&n<=360?n:-1;
    }
    int ReadPanel(Bitmap top,int cx,int cy,int max,bool dim){
        if(top==null)return -1;
        double scale=top.Width/139.0;
        Func<int,int> px=x=>(int)Math.Round(x*scale);
        var area=new Rectangle(px(cx-19),px(cy-7),px(38),px(15));
        // A timer is a short bright or muted line inside a dark outline.
        var box=Ink(top,area,c=>Math.Abs(c.R-c.G)<30&&Math.Abs(c.B-c.G)<34&&
            (dim?c.G>=54&&c.G<=136:c.G>=128));
        if(box.Height<5*scale||box.Height>12*scale||box.Width<12*scale||box.Width>35*scale||
           Math.Abs(box.Left+box.Width*.5-px(cx))>7*scale)return -1;
        box.Inflate(1,1);box.Intersect(new Rectangle(0,0,top.Width,top.Height));
        using(var chip=top.Clone(box,PixelFormat.Format32bppRgb)){
            if(dim)for(int y=0;y<chip.Height;y++)for(int x=0;x<chip.Width;x++){
                Color c=chip.GetPixel(x,y);int g=Math.Min(255,Math.Max(0,3*(c.G-16)));
                chip.SetPixel(x,y,Color.FromArgb(g,g,g));
            }
            return ClockDigits(chip,max);
        }
    }
    int ClockDigits(Bitmap crop,int max){
        int time=clock.Read(crop);
        return time>0&&time<=max?time:-1;
    }
    internal static int BoostCaption(string input,out bool active){
        active=false;
        if(String.IsNullOrWhiteSpace(input)||input.Length>130)return -1;
        string value=Regex.Replace(input.Normalize(NormalizationForm.FormKC).ToUpperInvariant(),@"\s","");
        // Some Windows language packs read the narrow Boost title as 8005t.
        // Keep the state word, units and countdown mandatory.
        var m=Regex.Match(value,@"Z[I1]P[B8][O0][O0][S5]T(ACTIVE|COOLDOWN)([0-9]{1,3})[S5](?:$|[^A-Z0-9])");
        if(!m.Success)return -1;
        int seconds=int.Parse(m.Groups[2].Value);
        if(seconds<=0||seconds>360)return -1;
        if(m.Groups[1].Value=="ACTIVE"){
            if(seconds>32)return -1;
            active=true;return 328+seconds;
        }
        return seconds;
    }
    int QolBoost(Bitmap chip,out bool active){
        active=false;
        if(chip==null)return -1;
        int color=0;
        for(int y=0;y<chip.Height;y+=2)for(int x=0;x<chip.Width;x+=2){
            Color c=chip.GetPixel(x,y);
            if((c.R>195&&c.R-c.B>75&&c.R-c.G>75&&Math.Abs(c.G-c.B)<40)||
                (c.B>195&&c.B-c.R>45&&c.G-c.R>24&&c.G>155))color++;
        }
        if(color<12||color>chip.Width*chip.Height*.065)return -1;
        if(captions==null){
            foreach(var lang in OcrEngine.AvailableRecognizerLanguages){
                if(!lang.LanguageTag.StartsWith("en",StringComparison.OrdinalIgnoreCase))continue;
                captions=OcrEngine.TryCreateFromLanguage(lang);
                if(captions!=null)break;
            }
            if(captions==null)captions=OcrEngine.TryCreateFromUserProfileLanguages();
        }
        if(captions==null)return -1;
        const int w=570,h=174;
        var raw=new byte[w*h*4];var mono=new byte[w*h];
        using(var flat=new Bitmap(w,h,PixelFormat.Format32bppRgb)){
            using(var g=Graphics.FromImage(flat)){
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.DrawImage(chip,0,0,w,h);
            }
            var bits=flat.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            try{Marshal.Copy(bits.Scan0,raw,0,raw.Length);}
            finally{flat.UnlockBits(bits);}
        }
        for(int i=0;i<mono.Length;i++){
            int b=raw[4*i],g=raw[4*i+1],r=raw[4*i+2];
            mono[i]=(byte)(255-Math.Max(0,Math.Min(255,2*(Math.Max(r,Math.Max(g,b))-60))));
        }
        using(var writer=new DataWriter()){
            writer.WriteBytes(mono);
            using(var bmp=SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),BitmapPixelFormat.Gray8,w,h)){
                var op=captions.RecognizeAsync(bmp);var watch=Stopwatch.StartNew();
                while(op.Status==AsyncStatus.Started&&watch.ElapsedMilliseconds<320)Thread.Sleep(3);
                if(op.Status==AsyncStatus.Started){op.Cancel();return -1;}
                if(op.Status!=AsyncStatus.Completed)return -1;
                return BoostCaption(op.GetResults().Text,out active);
            }
        }
    }
 }

 partial class Coach {
    bool autoEvents=true,eventBusy;
    int eventVersion,respawnEnd=-1,autoReadAt=-1;
    double nextEvent,deathSeen=-100;
    readonly EventTrack[] reads={new EventTrack(),new EventTrack(),new EventTrack(),new EventTrack(),new EventTrack()};
    readonly int[] ignoreEnd={-1,-1,-1,-1,-1};
    int RespawnLeft{get{
        int delta=respawnEnd-clock.Time(Now);
        return deathPlan&&hudOn&&foreground&&ClockReady&&Now-deathSeen<1.9&&delta>0?delta:-1;
    }}
    bool Respawning{get{return RespawnLeft>0;}}
    string AutoTag(int key){return objectives.Automatic(key)?"자동":"";}
    string EventStatus{get{
        if(!autoEvents)return "자동 기록 꺼짐";
        if(!hudOn)return "HUD 인식 꺼짐";
        if(Respawning)return "부활까지 "+RespawnLeft+"초";
        var keys=new System.Collections.Generic.List<string>();
        int s=clock.Time(Now);
        if(objectives.Automatic(2)&&objectives.BoostDue>s)keys.Add("가속");
        if(objectives.Automatic(3)&&objectives.Respawn>s)keys.Add("보스");
        if(objectives.Automatic(4)&&objectives.RejuvEnd>s)keys.Add("소생");
        return keys.Count>0?"자동 기록 · "+String.Join(" / ",keys):"연속 확인 대기 · Alt 또는 Tab으로 가속과 보스 시간 확인";
    }}
    void EventEdited(int key){
        eventVersion++;reads[key].Clear();
        // Ignore the same displayed countdown after an explicit erase.
        ignoreEnd[key]=autoReadAt>=0?lastAutoDue[key]:-1;
        lastAutoDue[key]=-1;
    }
    readonly int[] lastAutoDue={-1,-1,-1,-1,-1};
    void ClearAutoEvents(){
        eventVersion++;nextEvent=0;deathSeen=-100;respawnEnd=-1;
        foreach(var read in reads)read.Clear();
        if(!autoEvents)for(int key=2;key<=4;key++)objectives.ForgetRead(key);
    }
    void ResetAutoEvents(){
        ClearAutoEvents();
        for(int key=2;key<=4;key++){
            ignoreEnd[key]=lastAutoDue[key]=-1;objectives.ForgetRead(key);
        }
        autoReadAt=-1;
    }
    void PollAutoEvents(double now){
        if((!autoEvents&&!deathPlan)||!hudOn||!foreground||!ClockReady||eventBusy||now<nextEvent)return;
        bool detail=expandedMap||GetAsyncKeyState(0x12)<0;
        var area=map;bool usable=!mapPaused&&!badLayout;
        int gen=clock.Generation,frames=framesVersion,version=eventVersion,s=clock.Time(now);
        bool clocked=autoEvents&&s>=15;
        eventBusy=true;nextEvent=now+(detail?.32:.55);
        ThreadPool.QueueUserWorkItem(delegate{
            var sample=GameClock.EventSnapshot(area,detail,clocked,usable);
            if(!closing)win.Dispatcher.BeginInvoke(new Action(delegate{
                eventBusy=false;
                if(gen!=clock.Generation||frames!=framesVersion||version!=eventVersion||!hudOn||!foreground||
                   (!autoEvents&&!deathPlan)||!ClockReady||Now-now>1.3||Math.Abs(clock.Time(Now)-s)>2)return;
                ApplyEvents(sample,s,now);
            }));
        });
    }
    void ApplyEvents(EventSample sample,int s,double stamp){
        if(autoReadAt>s+2)ResetAutoEvents();
        if(sample==null){foreach(var r in reads)r.Clear();objectives.CheckCoverage(s);return;}
        autoReadAt=s;
        int death=reads[0].Confirm(s,deathPlan?sample.Death:-1,stamp);
        if(death>0){respawnEnd=death;deathSeen=stamp;}
        else if(sample.Death>0&&Math.Abs(respawnEnd-sample.Death-s)<=1)deathSeen=stamp;
        if(!autoEvents)return;
        for(int key=2;key<=4;key++){
            int left=key==2?sample.Boost:key==3?sample.Boss:sample.Crystal;
            int due=reads[key].Confirm(s,left,stamp);
            if(due<0||Math.Abs(ignoreEnd[key]-due)<=3)continue;
            objectives.ReadEnd(key,s,due,key==2&&sample.BoostActive);
            if(objectives.Automatic(key)&&Math.Abs(due-(key==2?objectives.BoostDue:key==3?objectives.Respawn:objectives.RejuvEnd))<=2)
                lastAutoDue[key]=due;
        }
        objectives.CheckCoverage(s);
    }
 }
}
