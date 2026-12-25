using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Globalization;
namespace LaneCoach {
 partial class Coach {
    static readonly Point[] Crossings={new Point(76,214),new Point(212,214),new Point(350,214)};
    // Match the blue lane's guardian in MapIntel.Read, closer to the river than the walker.
    static readonly Point[] Guardians={new Point(89,178),new Point(210,180),new Point(355,180)};
    static readonly Point[] Walkers={new Point(118,125),new Point(235,117),new Point(326,127)};
    static readonly Point[] HomeGuards={new Point(68,245),new Point(214,244),new Point(340,247)};
    static readonly Point[] Camps={new Point(109,236),new Point(178,229),new Point(304,244)};
    static readonly Point[] Shops={new Point(48,247),new Point(230,237),new Point(312,247)};
    // Screen-relative centres used by BridgeReader. Never rotate a detected
    // left/right marker a second time when the yellow lane changes sides.
    static readonly Point[] Bridges={new Point(143,209),new Point(283,213)};
    static readonly Point[] Pads={new Point(89,212),new Point(333,212)};
    void MakeMap(){
        Btn("Flip").Content=flipped?"노랑 오른쪽 ⇄":"노랑 왼쪽 ⇄";
#if TEST
        var v=new DrawingGroup();
        var amber=B("F0C467");var blue=B("72C4ED");var lime=B("8FD28B");
        var colors=new Brush[]{flipped?lime:amber,blue,flipped?amber:lime};
        using(var d=v.Open()){
           d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,424,424));
           d.DrawEllipse(new RadialGradientBrush(Color.FromRgb(30,58,57),Color.FromRgb(14,28,31)),new Pen(B("365255"),1.3),new Point(212,212),202,202);
           d.PushClip(new EllipseGeometry(new Point(212,212),201,201));
           for(int i=0;i<17;i++){
              d.DrawLine(new Pen(B("112B3738"),1),new Point(i*26+4,0),new Point(i*26+4,424));
              d.DrawLine(new Pen(B("65304140"),.6),new Point(0,i*26+4),new Point(424,i*26+4));
           }
           for(int i=0;i<3;i++)d.DrawEllipse(null,new Pen(B("2A4646"),1),new Point(212,212),58+i*50,58+i*50);
           for(int j=0;j<2;j++){
             d.PushTransform(new RotateTransform(j*180,212,212));
             foreach(var path in new[]{"M105 171 H129 V158 H154 V130 H175 V194 H156 V182 H105Z","M196 104 L211 92 V133 L199 171 H186 V149Z","M247 201 V174 H267 V152 H292 V145 H321 V174 H313 V188 H270 V201Z","M117 145 L153 109 172 122 149 145Z","M306 145 L265 135 260 118 309 127Z"}){
                d.DrawGeometry(B("213737"),new Pen(B("37504F"),1),Geometry.Parse(path));
             }
             foreach(var p in new[]{new Point(108,233),new Point(178,227),new Point(304,244),new Point(121,266),new Point(145,293),new Point(282,277)}){
               d.DrawLine(new Pen(B("5E8179"),4),p,new Point(p.X,p.Y+4));
             }
             d.Pop();
           }
           string[] paths={"M191 374 L191 338 150 328 103 296 69 247 76 214 89 178 118 125 180 89 235 51",
             "M191 374 L191 274 Q191 256 211 246 L212 214 213 178 Q235 169 235 150 L235 51",
             "M191 374 L191 338 231 328 307 301 335 248 350 214 355 180 326 127 276 89 235 51"};
           for(int i=0;i<3;i++){
              var geo=Geometry.Parse(paths[i]);d.DrawGeometry(null,new Pen(B("0C191C"),9),geo);d.DrawGeometry(null,new Pen(colors[i],3),geo);
              foreach(var p in new[]{Guardians[i],Walkers[i],HomeGuards[i],new Point(424-Walkers[2-i].X,424-Walkers[2-i].Y)}){
                 d.PushTransform(new RotateTransform(45,p.X,p.Y));d.DrawRectangle(B("11272B"),new Pen(p.Y<212?B("CE735F"):colors[i],3),new Rect(p.X-6,p.Y-6,12,12));d.Pop();
              }
           }
           foreach(var p in Bridges){
             d.PushTransform(new TranslateTransform(p.X,p.Y));
             d.DrawEllipse(B("183437"),new Pen(B("80C5B3"),1.4),new Point(0,0),13,13);
             d.DrawGeometry(B("A1D8B8"),null,Geometry.Parse("M2 -9 L-6 1 -1 1 -2 9 6 -1 1 -1Z"));d.Pop();
           }
           d.DrawEllipse(B("193B3A"),new Pen(B("47625E"),1.4),new Point(212,212),22,22);
           d.DrawGeometry(B("B8C6A6"),null,Geometry.Parse("M212 199 L215 209 225 212 215 215 212 225 209 215 199 212 209 209 Z"));
           MapWord(d,"적 기지",235,46,"F3A48F");MapWord(d,"우리 기지",191,377,"A9E7D7");
           MapWord(d,"다리",132,188,"BFD1CD");MapWord(d,"다리",292,188,"BFD1CD");
           d.Pop();
        }
        v.Freeze();diagram=new DrawingImage(v);
#endif
    }
#if TEST
    void MapWord(DrawingContext d,string text,int x,int y,string hex){
        var t=new FormattedText(text,CultureInfo.GetCultureInfo("ko-KR"),FlowDirection.LeftToRight,new Typeface("Malgun Gothic"),13,B(hex),1);
        d.DrawRoundedRectangle(B("173133"),null,new Rect(x-t.Width/2-8,y-12,t.Width+16,24),6,6);
        d.DrawText(t,new Point(x-t.Width/2,y-10));
    }
#endif
    int FirstCampTarget(int seconds){
        if(!MapAligned||!IntelSafe||!KnownOrientation||!CampTimersEnabled)return -1;
        int choice=-1;double distance=78;
        for(int i=0;i<jungle.Length;i++){
            if(jungle[i].Tier!=0||!campWatch[i].Visible(Now)||CampCooling(i,seconds))continue;
            Point site=jungle[i].At(flipped);
            double d=(site-HomeGuards[lane]).Length;
            if(site.Y>212&&d<distance){choice=i;distance=d;}
        }
        return choice;
    }
    string previousStage="",targetHint="";
    Point[] mapTargets=new Point[0];
    void DrawTarget(int t) {
        int beat=t%300;
        int bridgeFilter=0;
        Point[] targets;
        string label;
        if(t<120){targets=new[]{Crossings[lane]};label=t<45?"내 라인 모퉁이에서 첫 병사 맞이하기":"내 라인에서 병사와 영혼 확보";}
        else if(t<150){targets=new[]{Camps[lane]};label="병사를 밀었다면 아군 쪽 소형 캠프";}
        else if(t<180){targets=emptyPins;label="간식 찾기 Ctrl+F1 · 위쪽 초록 사과 확인";}
        else if(t<240){targets=new[]{HomeGuards[lane]};label="안전할 때만 우리 가디언 근처 상자";}
        else if(t<270){
            targets=lane==1?new[]{Crossings[0],Crossings[2]}:new[]{Crossings[1]};
            label="옆 라인 확인 · 밀었을 때만 이동";
        }
        else if(t<360 || (t>=600 && beat>=270)){
            bridgeFilter=lane==1?3:lane==0?1:2;
            targets=Bridges;label=lane==1?"아군이 있는 쪽 다리 선택":"가까운 다리 버프 자리";
        }
        else if(t<450){targets=new[]{Guardians[lane]};label="적 가디언이 남았다면 병사 뒤에서 공격";}
        else if(t<480){targets=new[]{Crossings[lane]};label="8분 전 내 라인 병사와 체력 확인";}
        else if(t<570){targets=lane==1?new[]{Crossings[0],Crossings[2]}:new[]{Crossings[1]};label="파트너가 안전하면 옆 라인 지원";}
        else if(t<660){targets=new[]{Pads[flipped?1:0]};label="노란 라인 단지 근처에서 엄호";}
        else if(t<720){targets=emptyPins;label="균열 예고가 뜨면 해당 다리 확인";}
        else if(beat<45&&t>=900){bridgeFilter=3;targets=Bridges;label="단지 위치와 다리 버프 확인";}
        // Enemy structures are not tracked. Do not mark three unverified targets.
        else if(t<1080){targets=emptyPins;label="아군 병사가 닿은 라인에 적 가디언 확인";}
        else if(t<1200){targets=emptyPins;label="아군 병사가 닿은 라인에 적 워커 확인";}
        else if(beat<155){targets=HomeGuards;label="우리 진영으로 밀린 라인 먼저 확인";}
        else {targets=new[]{new Point(212,212)};label="수적 우위라면 중앙 보스 확인";}
        if(ShopWindow(t)){
            targets=new[]{Shops[lane]};label="목표 금액 도달 · 열린 상점 확인";
        }
        if(MapLive&&RoamWindow(t)&&movement.VisibleHere>=2&&(!tracking||Now-movement.LastPlayer<4)) {
            targets=new[]{HomeGuards[lane]};label="파트너와 함께 라인 수비";
        }
        if(objectives.Respawn>t&&label.Contains("중앙 보스")){
            targets=emptyPins;label=Stamp(objectives.Respawn)+" 보스 재등장 예상 · 라인 정리";
        }
        if(ClockReady&&rift.Near(t)){
            targets=new Point[0];label="게임에 균열이 표시된 다리와 아군 확인";
        }
        if(ClockReady&&objectives.Landing(t)!=""){targets=emptyPins;label=objectives.Landing(t);}
        if(InCombat){targets=emptyPins;label="엄폐하며 교전 상황 확인";}
        if(LowHealth){targets=emptyPins;label="아군 쪽으로 후퇴하고 회복하기";}
        if(Respawning){targets=emptyPins;label="복귀할 라인 확인";}
        if(MapSuspended){targets=emptyPins;label="지도 안내 일시 중지";}
        if(previousStage!=label){manualPin=null;previousStage=label;}
        // The schedule can suggest a destination but cannot prove that
        // a pickup is still there. Keep the manual pin on evidence changes.
        int evidence=-1;
        if(targets==Bridges){
            evidence=VisibleBridges(t)&bridgeFilter;
            targets=evidence==3?Bridges:evidence==0?emptyPins:new[]{Bridges[evidence-1]};
            if(evidence==0)label=t%300>=270?"다음 다리 버프 시간 확인":"다리 버프 미확인 · 라인 확인";
            else if(evidence!=3)label=(evidence==1?"왼쪽":"오른쪽")+" 다리 버프 확인";
        }else if(t>=120&&t<150&&targets.Length==1&&targets[0]==Camps[lane]&&(foreground||MapLive)){
            evidence=FirstCampTarget(t);
            targets=evidence<0?emptyPins:new[]{jungle[evidence].At(flipped)};
            if(evidence<0)label="소형 캠프 미확인 · 라인 확인";
        }
        targetHint=label;
        string key=label+"-"+lane+"-"+flipped+"-"+hidePins+"-"+evidence+"-"+manualPin.HasValue;
        if(currentDest==key)return;
        currentDest=key;
        for(int i=0;i<3;i++){
          Btn("Lane"+i).Background=i==lane?B("294442"):Brushes.Transparent;
          Btn("Lane"+i).Foreground=i==lane?green:grey;
        }
        var cv=Get<Canvas>("Markers");cv.Children.Clear();
        Btn("Pins").Content=hidePins?"표식 보이기":"표식 숨기기";
        Btn("Slots").IsEnabled=!hidePins;
        Txt("Destination").Text=manualPin.HasValue?"내 핀 · 우클릭으로 해제":label;
        mapTargets=QuietMap||hidePins||MapSuspended?new Point[0]:manualPin.HasValue?new[]{manualPin.Value}:targets;
        if(hidePins)return;
        foreach(var pos in mapTargets){
           var c=manualPin.HasValue?green:gold;
           double x=pos.X,y=pos.Y;
           Ring(cv,x,y,24,B("CA081414"),5);Ring(cv,x,y,24,c,2.6);
           var p=new Path{Data=Geometry.Parse("M0 0 L16 0 8 10 Z"),Stroke=B("172020"),StrokeThickness=1,Fill=c};
           Canvas.SetLeft(p,x-8);Canvas.SetTop(p,y-39);cv.Children.Add(p);
        }
    }
    bool ShopWindow(int t){
        return !Waiting&&goalCost>0&&HasCash&&balance>=goalCost&&t>=30&&t<480&&(t<260||t>340);
    }
    void Ring(Canvas cv,double x,double y,double rad,Brush color,double width) {
        var e=new Ellipse{Width=rad*2,Height=rad*2,Stroke=color,StrokeThickness=width};
        Canvas.SetTop(e,y-rad);Canvas.SetLeft(e,x-rad);cv.Children.Add(e);
    }
 }
}

