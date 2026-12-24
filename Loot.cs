using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Runtime.InteropServices;
using D=System.Drawing;
using DI=System.Drawing.Imaging;

namespace LaneCoach {
 // Detect the coloured medallion on the visible minimap, never a pickup.
 // HUD coordinates are screen-relative. Both bridges rotate into the same
 // two windows when the team changes. A covered or missing icon is unknown.
 static class BridgeReader {
    static int Hue(int r,int g,int b){
        if(r-g>10&&g-b>13&&r-g<g-b+22)return 1; // amber
        if(g-r>14&&g-b>7)return 2;              // mint / green
        if(b-g>14&&r-g>6)return 3;              // violet
        return 0;
    }
    static bool Badge(int[] pixels,int stride,int x,int y,double scale){
        // Compare the central glyph, its dim surround and matching outer
        // arcs. Reject bright solid disks, lane dots and partial shop icons.
        int[] center=new int[4],rim=new int[4],sides=new int[4];
        int dark=0;
        for(int j=-10;j<=10;j++)for(int i=-10;i<=10;i++){
            int d=i*i+j*j;
            if(d>110)continue;
            int p=pixels[(y+(int)Math.Round(j*scale))*stride+x+(int)Math.Round(i*scale)];
            int r=(p>>16)&255,g=(p>>8)&255,b=p&255;
            int lum=Math.Max(r,Math.Max(g,b));
            int hue=Hue(r,g,b);
            if(d<=16&&lum>=166)center[hue]++;
            if(d>=22&&d<=37&&lum<112)dark++;
            if(d>=49&&lum>=98&&lum<205){
                rim[hue]++;
                sides[hue]|=1<<((i<0?1:0)+(j<0?2:0));
            }
        }
        if(dark<27)return false;
        for(int c=1;c<=3;c++)
            if(center[c]>=13&&rim[c]>=75&&sides[c]==15)return true;
        return false;
    }
    static bool Visible(D.Bitmap crop,double cx,double cy) {
        double scale=crop.Width/424.0;
        int span=(int)Math.Ceiling(14*scale), n=2*span+1;
        int x=(int)Math.Round(cx*scale),y=(int)Math.Round(cy*scale);
        int[] data=new int[n*n];
        var bits=crop.LockBits(new D.Rectangle(x-span,y-span,n,n),DI.ImageLockMode.ReadOnly,DI.PixelFormat.Format32bppRgb);
        try{
            for(int j=0;j<n;j++)Marshal.Copy(IntPtr.Add(bits.Scan0,bits.Stride*j),data,n*j,n);
        }finally{crop.UnlockBits(bits);}
        int delta=Math.Max(1,(int)Math.Round(scale*1.5));
        for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)
            if(Badge(data,n,span+i*delta,span+j*delta,scale))return true;
        return false;
    }
    public static int Find(D.Bitmap crop) {
        if(crop==null||crop.Width<244||crop.Width!=crop.Height)return 0;
        return (Visible(crop,143,209)?1:0)|(Visible(crop,283,213)?2:0);
    }
 }
}

namespace LaneCoach {
 partial class Coach {
    // Stored preference. 0 auto, 1 healing, 2 tough crates, 3 statues, 4 off.
    const int Snack=1,Crate=2,Statue=3;
    int lootMode;
    static readonly string[] lootLabels={"자동","간식","강화 상자","황금상","끔"};
    string LootModeText {get{return "주변 · "+lootLabels[lootMode];}}
    double peekUntil=-100,lootAt=-100;
    Point lootMe;
    int lootHits,bridgeSample,bridgeSeen,lootRound=-1;
    bool lootFlip;
    LootSite snackTarget;

    void ClearLoot(bool keepPeek=false){
        snackTarget=null;
        if(!keepPeek)peekUntil=-100;
        lootAt=-100;lootHits=bridgeSample=bridgeSeen=0;lootRound=-1;
    }
    void CycleLoot(){snackTarget=null;peekUntil=-100;lootMode=(lootMode+1)%lootLabels.Length;}
    void PeekSnack(){snackTarget=null;peekUntil=Now+5;}
    void ObserveLoot(ViewFrame frame,double now){
        if(!ClockReady||!MapAligned||frame==null){ClearLoot(true);return;}
        int round=clock.Time(now)/300;
        bool continued=now>lootAt&&now-lootAt<=.8&&lootFlip==flipped;
        int mask=round>0?frame.BridgeMask&3:0;
        bridgeSeen=continued&&round==lootRound?mask&bridgeSample:0;
        bridgeSample=mask;lootRound=round;
        var p=new Point(frame.Me.X*424,frame.Me.Y*424);
        bool valid=p.X>18&&p.X<410&&p.Y>18&&p.Y<406&&
            (manualFlip||((frame.Flip<0||frame.Flip==(flipped?1:0))&&
            (flipped?directionVotes>=2:directionVotes<=-2)));
        lootHits=!valid?0:continued&&lootHits>0&&(p-lootMe).LengthSquared<24*24?2:1;
        if(lootHits<2||now>=peekUntil)snackTarget=null;
        lootMe=p;lootAt=now;lootFlip=flipped;
    }
    bool LootFresh(double now){
        return MapAligned&&ClockReady&&!showingRisk&&returning<0&&!hidePins&&!manualPin.HasValue&&
               now>=lootAt&&now-lootAt<.8&&lootFlip==flipped;
    }
    int VisibleBridges(int seconds){
        if(seconds<300||!LootFresh(Now)||!IntelSafe||seconds/300!=lootRound)return 0;
        return bridgeSeen;
    }
    string BridgeTip {
        get{
            int visible=VisibleBridges(clock.Time(Now));
            if(visible==0)return "";
            return (visible==1?"왼쪽":visible==2?"오른쪽":"양쪽")+" 다리 버프 추정";
        }
    }

    // Site positions, NOT live spawns. Rounded world XY from
    // https://api.deadlock-api.com/v1/assets/map (dl_midtown).
    // Earliest hint windows are conservative approximations for tunnels,
    // the plaza, bell tower and central pit. No timers guessed from absence.
    sealed class LootSite {
        public Point Center;
        public int Kind,Start;
    }
    static void AddLoot(System.Collections.Generic.List<LootSite> sites,int kind,int start,params int[] xy){
        for(int i=0;i<xy.Length;i+=2)
            sites.Add(new LootSite{Kind=kind,Start=start,Center=new Point(
                SlotCenterX+xy[i]*SlotScale,SlotCenterY-xy[i+1]*SlotScale)});
    }
    static LootSite[] MakeLoot(){
        var sites=new System.Collections.Generic.List<LootSite>();
        AddLoot(sites,Snack,150,
            -8576,-3136, -8016,2560, -7946,4000, -7878,4000, -7040,4416, -6240,-3552, -6176,-1680,
            -6048,-3680, -5808,432, -5632,-3088, -5440,2636, -4944,-3712, -4896,-1088, -4128,-4448,
            -3696,-3424, -2496,4992, -1664,1280, 1792,-1152, 1888,-4352, 2560,-5120, 2752,4992,
            3136,-3872, 3232,1184, 4000,-4384, 4192,4480, 4288,-3136, 5024,1240, 5248,3488,
            5248,3936, 5632,-6208, 5691,-356, 5926,4096, 7280,-4992, 7616,4160, 7944,-2960,
            8512,3039);
        AddLoot(sites,Crate,180,
            -9616,592, -9376,-560, -9282,3006, -8704,-2240, -7536,3888, -7192,-5650, -6033,-3520,
            -5960,-880, -5710,1896, -5376,-1232, -5212,-2292, -5119,-3762, -5024,2360, -4384,-4224,
            -4215,6623, -3904,960, -3824,4688, -3744,-640, -3640,-2912, -3288,-2040, -3232,-1296,
            -2544,-4284, -2516,756, -2384,-5248, -1936,5264, -1872,-616, -1584,3608, -650,-3926,
            -536,2792, 536,-2792, 630,3876, 1664,-1920, 2032,592, 2240,-5056, 2768,5264,
            3400,-4864, 3480,1112, 3904,-992, 4040,-4624, 4372,3960, 4464,-3008, 4666,3289,
            4754,3957, 5152,1608, 5364,4368, 5396,2999, 5568,-5968, 5792,-1871, 6000,880,
            6300,3212, 8784,2240, 8962,-3113, 9112,-480, 9184,512);
        AddLoot(sites,Crate,300,
            -4624,-560, -3656,1432, -3056,1968, -2944,3152, -2936,-2448, -2696,3152, -2576,1968,
            2960,-2428, 2960,-1344, 3216,-2428, 3216,-1344, 3752,-1512);
        AddLoot(sites,Crate,600,
            -784,-704, -596,308, -592,-352, -512,944, -480,-944, -272,691, 272,-700,
            432,936, 512,-944, 592,352, 592,-308, 784,712);
        AddLoot(sites,Statue,180,
            -9280,2939, -8784,-2256, -8416,-224, -8416,224, -7936,4144, -7517,2178, -7504,3312,
            -7282,-5657, -7008,0, -6920,-2168, -6288,1144, -6192,-1904, -5824,-2040, -5525,-5503,
            -5377,3345, -5376,-1136, -5296,1488, -5157,-1112, -5140,-2304, -5104,2368, -5032,-912,
            -4896,-832, -4800,1152, -4728,2040, -4672,-3784, -4576,-3552, -4576,-3240, -4576,-2576,
            -4455,3202, -4376,-4144, -4328,-1448, -4256,-2896, -4200,2560, -4160,1120, -3988,-687,
            -3836,-393, -3699,7106, -3680,768, -3680,832, -3663,5040, -3584,-448, -3424,-1296,
            -3356,-2036, -3344,5416, -3280,-4608, -3152,-1792, -3141,-1312, -3040,4496, -2784,-2904,
            -2448,4864, -1808,-1496, -1696,3836, -1696,4744, -1584,3680, -1381,4836, -1312,2272,
            -1248,0, -928,3640, -816,-2240, -528,2816, -339,4060, -160,1672, 240,-4176,
            544,-2800, 768,2192, 1248,-16, 1487,-4575, 1552,-1632, 1776,1496, 1812,-2308,
            2291,-2410, 2608,-4992, 2768,-5344, 2784,-4864, 2880,-1340, 2975,2544, 3003,3096,
            3072,-5488, 3072,-2272, 3088,-1440, 3104,-4210, 3144,2520, 3155,3428, 3168,-4210,
            3184,-3534, 3396,4064, 3480,-4851, 3560,840, 3648,-800, 3768,-600, 3801,2836,
            4019,-2472, 4160,2441, 4160,2984, 4208,768, 4253,1652, 4312,-1952, 4385,-2350,
            4438,6082, 4584,-2376, 4586,4441, 4784,3296, 4792,-2968, 4816,-832, 4896,-1632,
            5024,-2968, 5024,1024, 5088,-5904, 5114,3422, 5136,3424, 5152,1536, 5188,2901,
            5440,2144, 5504,-1360, 5856,2384, 6051,-1157, 6128,6051, 6264,2024, 6336,5568,
            6592,0, 6596,1935, 6904,-5610, 7416,-3872, 7728,-2016, 7952,-4040, 8160,-2656,
            8416,-224, 8416,224, 8592,-4480, 8704,2240, 8953,-3033);
        AddLoot(sites,Statue,300,
            -5632,-1184, -4384,-1976, -4256,-1600, -4208,1440, -3808,-2400, -3456,2560, -3368,2560,
            -3352,-1248, -3080,-2456, -2960,1392, -2816,1952, -2326,-2185, -2016,2368, -2016,2752,
            2208,1848, 3080,2408, 3088,-2428, 3088,-1344, 3808,2400, 3984,768, 4216,-1440,
            4320,1520, 4384,1976, 4608,736);
        AddLoot(sites,Statue,600,
            -616,-1208, -400,-608, -232,-968, -188,240, -184,-245, -112,96, 0,-635,
            0,635, 115,-100, 184,245, 188,-240, 232,968, 400,608);
        return sites.ToArray();
    }
    static readonly LootSite[] lootSites=MakeLoot();
    static LootSite PickLoot(Point player,bool flip,int seconds,int mode,bool low,LootSite first,int bridges=0,
                             bool focus=false,LootSite keep=null){
        // Team base is always at the bottom of the rendered HUD. Rotate
        // coordinates before checking the retreat direction, never after.
        if(mode==4||seconds<150||player.Y<85||player.Y>339)return null;
        if(low)mode=Snack;
        if(first!=null&&mode==Snack)return null;
        double range=low?56*56:mode==Snack?68*68:48*48,best=range;
        Point origin=flip?slotTurn.Transform(player):player;
        LootSite result=null;
        foreach(var site in lootSites){
            if(site.Start>seconds||(mode!=0&&site.Kind!=mode))continue;
            double distance=(site.Center-origin).LengthSquared;
            // The focus ring leaves the player eye visible, even on arrival.
            if(!focus&&distance<16*16||distance>=range||distance>=best&&site!=keep)continue;
            if(first!=null&&(site.Center-first.Center).LengthSquared<19*19)continue;
            double screenY=flip?2*SlotCenterY-site.Center.Y:site.Center.Y;
            if(low&&(screenY<SlotCenterY+5||screenY<player.Y&&
                     !(focus&&distance<=snackNear*snackNear)))continue;
            // Leave room for the native bridge medallions and their reader.
            int bridge=(site.Center.X<SlotCenterX)!=flip?1:2;
            if((bridges&bridge)!=0&&Math.Abs(Math.Abs(site.Center.X-SlotCenterX)-70)<15&&
                Math.Abs(site.Center.Y-SlotCenterY)<17)continue;
            if(site==keep)return site;
            result=site;best=distance;
        }
        return result;
    }
    LootSite NearbyLoot(int seconds,LootSite first){
        double now=Now;
        if(now<peekUntil){
            string status;
            return first==null?FocusSnack(seconds,MapAligned,out status):null;
        }
        if(QuietMap||lootHits<2||!LootFresh(now)||(!LowHealth&&(rift.Near(seconds)||objectives.Landing(seconds)!="")))return null;
        return PickLoot(lootMe,flipped,seconds,lootMode,LowHealth,first,bridgeSample);
    }
    string LootTip {
        get{
            var site=NearbyLoot(clock.Time(Now),null);
            if(site==null)return "";
            return site.Kind==Snack?"＋ 회복 간식 위치":site.Kind==Crate?"■ 강화 상자 · 강한 근접":"◆ 황금상 위치";
        }
    }
    // Coordinates are sampled on the visible HUD. Only the static site
    // needs rotating. The player and the resulting bearing stay screen-relative.
    const double snackNear=7; // about 10 horizontal metres, including HUD jitter
    static Point SnackPoint(LootSite site,bool flip){return flip?slotTurn.Transform(site.Center):site.Center;}
    LootSite FocusSnack(int seconds,bool aligned,out string status){
        double now=Now;
        status="";
        if(now>=peekUntil||DraftActive||hidePins||manualPin.HasValue||showingRisk||returning>=0||QuietMap)return null;
        if(!foreground)status="회복 간식 · 게임 화면으로 돌아가세요";
        else if(!ClockReady||!clock.Manual&&!clock.FreshAt(now))status="회복 간식 · 경기 시간 확인 중";
        else if(seconds<150)status="회복 간식 · 02:30부터 위치를 안내해요";
        else if(!hudOn)status="회복 간식 · HUD 인식을 켜 주세요";
        else if(!aligned||!MapAligned||guardVotes<0||now-goodTime>=.8)status="회복 간식 · 미니맵 정렬 확인 필요";
        else if(!KnownOrientation||lootFlip!=flipped)status="회복 간식 · 지도 방향 확인 중";
        else if(lootHits<2||!LootFresh(now))status="회복 간식 · 내 위치 확인 중";
        else{
            snackTarget=PickLoot(lootMe,flipped,seconds,Snack,LowHealth,null,bridgeSample,true,snackTarget);
            if(snackTarget==null)status=LowHealth?"아군 쪽에 가까운 간식 후보가 없어요":"근처에 회복 간식 후보가 없어요";
            return snackTarget;
        }
        return null;
    }
    bool SnackFocused(int seconds,bool aligned){
        string status;
        return FocusSnack(seconds,aligned,out status)!=null;
    }
    static readonly string[] snackDirections={"오른쪽","오른쪽 아래","아래","왼쪽 아래","왼쪽","왼쪽 위","위","오른쪽 위"};
    static string SnackBearing(Vector delta,bool compact=false){
        double length=delta.Length;
        if(length<=snackNear)return compact?"간식 근처 · 위쪽 초록 사과 확인":"간식 후보 근처 · 위를 봐요 · 실물 확인";
        int sector=(int)Math.Round(Math.Atan2(delta.Y,delta.X)*4/Math.PI);
        // Source units are inches. https://deadlock.wiki/Universal_Tech
        int metres=(int)Math.Round(length/SlotScale*.0254);
        string direction=snackDirections[(sector+8)%8];
        if(compact)return "간식 후보 "+direction+" · 수평 약 "+metres+"m";
        return "간식 후보 · 미니맵 "+direction+" · 수평 약 "+metres+"m · 실물 확인";
    }
    string SnackHint(int seconds,bool aligned,bool compact=false){
        string status;
        var site=FocusSnack(seconds,aligned,out status);
        return site==null?status:SnackBearing(SnackPoint(site,flipped)-lootMe,compact);
    }

    // A single transparent drawing on the existing minimap, never a second
    // capture. Dash and arrow indicate a bearing, not a walkable route.
    sealed class SnackMarker:FrameworkElement {
        static readonly Brush mint=B("82FFAD"),outline=B("F307191B");
        static readonly Pen edge=new Pen(outline,5),ring=new Pen(mint,2.7),trim=new Pen(outline,1.8),
            dash=new Pen(mint,2.4){DashStyle=new DashStyle(new double[]{1.7,1.3},0)};
        static readonly Geometry plus=Geometry.Parse("M-3 -8 H3 V-3 H8 V3 H3 V8 H-3 V3 H-8 V-3 H-3 Z");
        Point player,target;
        public SnackMarker(){Width=Height=424;IsHitTestVisible=false;}
        public void Place(Point me,Point at){
            if(player==me&&target==at)return;
            player=me;target=at;InvalidateVisual();
        }
        protected override void OnRender(DrawingContext d){
            var dir=target-player;
            double distance=dir.Length;
            if(distance>34){
                dir.Normalize();
                var start=player+dir*10;
                var end=target-dir*17;
                var side=new Vector(-dir.Y,dir.X)*4;
                d.DrawLine(edge,start,end);
                d.DrawLine(dash,start,end);
                foreach(var p in new[]{edge,ring}){
                    d.DrawLine(p,end-dir*6+side,end);
                    d.DrawLine(p,end-dir*6-side,end);
                }
            }
            // Keep a hole around the native player icon as the two converge.
            bool close=distance<24;
            if(close)d.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude,
                new RectangleGeometry(new Rect(0,0,424,424)),new EllipseGeometry(player,8,8)));
            d.DrawEllipse(null,edge,target,13,13);
            d.DrawEllipse(null,ring,target,13,13);
            double dy=close?(target.Y<=player.Y?-14:14):0;
            d.PushTransform(new TranslateTransform(target.X,target.Y+dy));
            d.DrawGeometry(mint,trim,plus);
            d.Pop();
            if(close)d.Pop();
        }
    }
    static readonly Geometry[] lootGlyphs={null,
        Geometry.Parse("M3 0 H7 V3 H10 V7 H7 V10 H3 V7 H0 V3 H3 Z"),
        Geometry.Parse("M1 1 H9 V9 H1 Z M3 4 H7 V6 H3 Z"),
        Geometry.Parse("M5 0 L10 5 5 10 0 5 Z")};
    static readonly Brush[] lootColors={null,B("79FFAA"),B("6BDAFF"),B("FFD665")};
    static readonly Brush lootEdge=B("E6091921");
    static void DrawLoot(Canvas layer,int index,LootSite site){
        if(layer.Children.Count<=index)
            layer.Children.Add(new Path{IsHitTestVisible=false,Stroke=lootEdge,StrokeThickness=1.25,
                StrokeLineJoin=PenLineJoin.Round});
        var mark=(Path)layer.Children[index];
        mark.Data=lootGlyphs[site.Kind];mark.Fill=lootColors[site.Kind];
        Canvas.SetLeft(mark,site.Center.X-5);Canvas.SetTop(mark,site.Center.Y-5);
    }
    void PaintLoot(Canvas layer,int seconds,bool aligned){
        if(Now<peekUntil){
            string status;
            var site=FocusSnack(seconds,aligned,out status);
            layer.RenderTransform=Transform.Identity;
            if(site==null){layer.Children.Clear();layer.Visibility=Visibility.Collapsed;return;}
            var marker=layer.Children.Count==1?layer.Children[0] as SnackMarker:null;
            if(marker==null){
                layer.Children.Clear();marker=new SnackMarker();layer.Children.Add(marker);
            }
            marker.Place(lootMe,SnackPoint(site,flipped));
            layer.Visibility=Visibility.Visible;
            return;
        }
        if(layer.Children.Count>0&&layer.Children[0] is SnackMarker)layer.Children.Clear();
        var a=aligned?NearbyLoot(seconds,null):null;
        var b=a==null?null:NearbyLoot(seconds,a);
        int count=a==null?0:b==null?1:2;
        while(layer.Children.Count>count)layer.Children.RemoveAt(count);
        layer.Visibility=count==0?Visibility.Collapsed:Visibility.Visible;
        if(count==0)return;
        layer.RenderTransform=flipped?slotTurn:Transform.Identity;
        DrawLoot(layer,0,a);
        if(b!=null)DrawLoot(layer,1,b);
    }
 }
}
