using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LaneCoach {
 partial class Coach {
    // Broad tendencies, not detected builds or match-up win rates. The user can
    // override the inferred ordering with a problem they actually encountered.
    enum Threat { Gun, Spirit, Heal, Control, Mobility, Air, Tank, Channel }
    static readonly string[] threatNames={"총탄 공격","마법 피해","회복·흡혈","기절·속박","돌진·도주","공중 공격","높은 체력","정신 집중"};
    static readonly Dictionary<int,Threat[]> enemyTraits=new Dictionary<int,Threat[]>{
        {17,new[]{Threat.Air,Threat.Spirit}}, {76,new[]{Threat.Spirit,Threat.Control}},
        {87,new[]{Threat.Heal,Threat.Control}}, {11,new[]{Threat.Channel,Threat.Heal}},
        {78,new[]{Threat.Air,Threat.Spirit}}, {69,new[]{Threat.Control,Threat.Spirit}},
        {64,new[]{Threat.Mobility,Threat.Gun}}, {31,new[]{Threat.Mobility,Threat.Control}},
        {84,new[]{Threat.Tank,Threat.Spirit}}, {4,new[]{Threat.Spirit,Threat.Heal}},
        {7,new[]{Threat.Gun,Threat.Mobility}}, {79,new[]{Threat.Control,Threat.Heal}},
        {8,new[]{Threat.Heal,Threat.Gun}}, {18,new[]{Threat.Channel,Threat.Tank}},
        {63,new[]{Threat.Mobility,Threat.Heal}}, {52,new[]{Threat.Gun,Threat.Control}},
        {88,new[]{Threat.Spirit,Threat.Control}}, {86,new[]{Threat.Spirit,Threat.Mobility}},
        {58,new[]{Threat.Gun,Threat.Control}}, {65,new[]{Threat.Gun,Threat.Control}},
        {15,new[]{Threat.Spirit,Threat.Channel}}, {35,new[]{Threat.Heal,Threat.Mobility}},
        {66,new[]{Threat.Tank,Threat.Spirit}}, {3,new[]{Threat.Air,Threat.Gun}},
        {72,new[]{Threat.Control,Threat.Tank}}, {2,new[]{Threat.Channel,Threat.Spirit}},
        {81,new[]{Threat.Spirit,Threat.Control}}, {85,new[]{Threat.Spirit,Threat.Control}},
        {19,new[]{Threat.Tank,Threat.Mobility}}, {80,new[]{Threat.Gun,Threat.Control}},
        {60,new[]{Threat.Spirit,Threat.Control}}, {20,new[]{Threat.Control,Threat.Heal}},
        {77,new[]{Threat.Mobility,Threat.Spirit}}, {27,new[]{Threat.Mobility,Threat.Spirit}},
        {6,new[]{Threat.Heal,Threat.Tank}}, {25,new[]{Threat.Control,Threat.Heal}},
        {1,new[]{Threat.Spirit,Threat.Mobility}}, {16,new[]{Threat.Mobility,Threat.Spirit}},
        {12,new[]{Threat.Heal,Threat.Spirit}}, {10,new[]{Threat.Control,Threat.Spirit}},
        {67,new[]{Threat.Control,Threat.Spirit}}, {50,new[]{Threat.Mobility,Threat.Spirit}},
        {13,new[]{Threat.Gun,Threat.Control}}, {14,new[]{Threat.Gun,Threat.Mobility}}
    };
    sealed class ResponseItem {
        public readonly uint Id;
        public readonly Threat[] Against;
        public readonly string Method,Reason;
        public ShopItem Item{get{return ShopBook.ById[Id.ToString()];}}
        public ResponseItem(uint id,string method,string reason,params Threat[] threats){
            Id=id;Method=method;Reason=reason;Against=threats;
        }
    }
    // The game shop is the single source of names, prices and upgrade levels.
    // See deadlock.wiki pages named after each item's English label.
    static readonly ResponseItem[] responses={
        new ResponseItem(3140772621,"지속","총탄 저항을 높여요. 체력이 절반 아래일 때 더 강해져요.",Threat.Gun),
        new ResponseItem(2163598980,"지속","마법 저항을 높여요. 체력이 절반 아래면 추가로 버텨요.",Threat.Spirit),
        new ResponseItem(2603935618,"지속","마법 피해를 입히면 상대가 받는 회복이 줄어요. 아군과 같은 적을 노려요.",Threat.Heal),
        new ResponseItem(1644605047,"지속","기절·속박·수면·침묵 등에 걸리면 방벽이 생겨 후속 공격을 버텨요.",Threat.Control),
        new ResponseItem(1813726886,"사용","도주 직전에 걸어 이동 스킬과 이동 아이템을 막아요. 일반 대시는 가능해요.",Threat.Mobility),
        new ResponseItem(1254091416,"사용","적에게 걸면 2초 뒤 기절해요. 공중에 뜬 적은 더 오래 기절해요.",Threat.Air,Threat.Channel),
        new ResponseItem(3696726732,"지속","계속 맞혀 출혈을 쌓으면 최대 체력에 비례한 피해를 주고 회복을 줄여요.",Threat.Tank,Threat.Heal),
        new ResponseItem(1378931225,"사용","집중 사격을 받을 때 켜면 잠시 총탄에 면역이 돼요. 마법 피해는 피하세요.",Threat.Gun),
        new ResponseItem(112198670,"지속","짧은 시간에 적 영웅에게 큰 마법 피해를 받으면 방벽이 생겨요.",Threat.Spirit),
        new ResponseItem(805079544,"지속","짧은 시간에 적 영웅에게 큰 무기 피해를 받으면 방벽이 생겨요.",Threat.Gun),
        new ResponseItem(1047818222,"지속","나에게 걸리는 약화 효과의 지속 시간을 줄여요. 자주 묶일 때 유용해요.",Threat.Control),
        new ResponseItem(619484391,"사용","적이 스킬을 쓰기 전에 침묵시켜요. 이미 시작한 정신 집중은 끊지 못해요.",Threat.Channel,Threat.Mobility),
        new ResponseItem(2121044373,"지속","충전된 상태에서 큰 피해를 주는 스킬을 맞혀 현재 체력 비례 피해를 더해요.",Threat.Tank),
        new ResponseItem(2061878743,"사용","사격할 적에게 먼저 걸어 잠시 무장을 해제해요. 총탄 저항도 낮춰요.",Threat.Gun),
        new ResponseItem(1414025773,"받아치기","스킬이 닿기 직전에 받아치면 피해와 효과를 막아요. 타이밍 연습이 필요해요.",Threat.Spirit,Threat.Control),
        new ResponseItem(3357231760,"사용","제압을 당하기 전에 켜세요. 기절이나 수면 중에는 쓸 수 없어요.",Threat.Control),
        new ResponseItem(3144988365,"사용","현재 체력이 높을 때 걸어 지속 피해를 줘요. 이 효과만으로 처치할 수는 없어요.",Threat.Tank)
    };
    readonly List<int> counterEnemies=new List<int>();
    readonly Dictionary<int,Button> counterTiles=new Dictionary<int,Button>();
    readonly Button[] counterIssues=new Button[threatNames.Length+1];
    WrapPanel counterRoster,counterResults;
    TextBox counterQuery;
    TextBlock counterLine,counterHead,counterWallet,counterFoot;
    Button skillChip,autoFoesButton;
    int counterFocus=-1,counterCash=-2;
    bool CounterHasEnemy(int heroId){return counterEnemies.Contains(heroId);}
    bool ViewingCounters{get{return counterResults!=null&&Blocking&&Get<StackPanel>("CounterPane").Visibility==Visibility.Visible;}}
    void SetCounterEnemies(int[] heroIds){
        manualCounters=heroIds!=null;priorityEnemy=0;skillView=true;
        counterEnemies.Clear();
        if(heroIds!=null)counterEnemies.AddRange(heroIds.Where(enemyTraits.ContainsKey).Distinct().Take(6));
        counterFocus=-1;
        if(counterQuery!=null)counterQuery.Clear();
        if(ViewingCounters)ShowCounters();
    }
    int previousCash=-1;
    double previousCashUntil=-100;
    void RememberCounterCash(bool active,double time){
        previousCash=!active&&hudOn&&!manualCash&&HasCash?balance:-1;
        previousCashUntil=time+15;counterCash=-2;
    }
    int CounterBalance{get{return HasCash?balance:!foreground&&hudOn&&Now<previousCashUntil?previousCash:-1;}}
    void ResetCounters(){previousCash=-1;SetCounterEnemies(null);}
    void PickEnemy(int id){
        if(!counterEnemies.Remove(id)){
            if(counterEnemies.Count==6){
                counterLine.Text="적 6명을 모두 골랐어요. 교체하려면 선택한 영웅을 한 번 더 눌러 제외하세요.";
                return;
            }
            if(enemyTraits.ContainsKey(id))counterEnemies.Add(id);
        }
        manualCounters=true;
        if(!CounterHasEnemy(priorityEnemy))priorityEnemy=0;
        ShowCounters();
    }
    // Primary threat counts twice. Explicit focus is a filter, never inferred from an item price.
    int[] CounterWeights(int heroId){
        var weights=new int[threatNames.Length];
        if(heroId==0&&counterFocus>=0){weights[counterFocus]=2;return weights;}
        IEnumerable<int> ids=heroId==0?(IEnumerable<int>)counterEnemies:new[]{heroId};
        foreach(int id in ids){
            Threat[] pair;
            if(!enemyTraits.TryGetValue(id,out pair))continue;
            weights[(int)pair[0]]+=2;weights[(int)pair[1]]++;
        }
        return weights;
    }
    List<ResponseItem> RankCounters(int heroId){
        var weights=CounterWeights(heroId);
        var list=new List<ResponseItem>();
        var kinds=Enumerable.Range(0,weights.Length).Where(i=>weights[i]>0).OrderByDescending(i=>weights[i]).ToList();
        // Cover each major problem once before suggesting alternatives to an earlier pick.
        foreach(int kind in kinds){
            var first=responses.FirstOrDefault(r=>!list.Contains(r)&&r.Against.Contains((Threat)kind));
            if(first!=null)list.Add(first);
        }
        list.AddRange(responses.Where(r=>!list.Contains(r)&&r.Against.Any(t=>weights[(int)t]>0))
            .OrderByDescending(r=>r.Against.Sum(t=>weights[(int)t])));
        return list;
    }
    Threat ResponseType(ResponseItem r,int heroId){
        var weights=CounterWeights(heroId);
        return r.Against.OrderByDescending(t=>weights[(int)t]).First();
    }
    string[] CounterHints(int heroId){
        return RankCounters(heroId).Take(2).Select(r=>threatNames[(int)ResponseType(r,heroId)]+" · "+r.Item.Name).ToArray();
    }
    int CounterFit(uint itemId){
        var direct=MatchSkill(itemId);
        if(direct!=null)return direct.Hero==priorityEnemy?6:Coverage(itemId)>1?5:4;
        var r=responses.FirstOrDefault(x=>x.Id==itemId);
        if(r==null)return 0;
        var weights=CounterWeights(0);
        int w=r.Against.Sum(t=>weights[(int)t]);
        return counterFocus>=0&&w>0?3:Math.Min(3,w);
    }
    string CounterKind(uint itemId){
        var direct=MatchSkill(itemId);
        if(direct!=null)return LaneName(direct.Hero)+" "+direct.Slot+"번";
        if(CounterFit(itemId)==0)return "";
        return threatNames[(int)ResponseType(responses.First(x=>x.Id==itemId),0)];
    }
    string CounterReason(uint itemId){
        var direct=MatchSkill(itemId);
        if(direct!=null)return LaneName(direct.Hero)+" "+direct.Title+" · "+direct.Timing;
        var kind=CounterKind(itemId);
        return kind==""?"":kind+" 대응 · "+responses.First(x=>x.Id==itemId).Reason;
    }
    static Button CounterButton(string name,Action click){
        var button=new Button{Content=name,Padding=new Thickness(4,3,4,3),Margin=new Thickness(3),
            FontSize=15,Background=B("203438"),BorderBrush=B("33484A")};
        button.Click+=delegate{click();};
        return button;
    }
    static void CounterSelected(Button b,bool on){
        b.Foreground=on?green:B("DCE7E3");b.BorderBrush=on?green:B("344B4D");
        b.Background=B(on?"244A41":"203438");
    }
    void InitCounterCoach(){
        skillBook=ReadSkillCounters(ResourceText("skill-counters.tsv"),lessons);
        Bind("CounterBtn",OpenCounters);
        var body=Get<StackPanel>("CounterPane");
        var top=Row(-1,154,142,132,262,92,118);top.Height=54;
        Add(top,Text("상대 영웅   ·   최대 6명까지 선택하세요",19,green,true),0);
        counterQuery=new TextBox{Style=(Style)win.FindResource("Field"),Height=40,MaxLength=40,FontSize=16,
            ToolTip="상대 영웅 이름이나 초성으로 검색"};
        var draft=CounterButton("난투 비교  →",()=>OpenDraft());
        draft.ToolTip="선택한 적과 대응 상황을 유지한 채 길거리 난투 후보를 비교해요.";
        draft.Background=B("22423C");draft.Foreground=green;draft.Margin=new Thickness(3,4,15,4);
        autoFoesButton=CounterButton("적팀 자동 인식",AutoCounters);
        autoFoesButton.ToolTip="상단에서 확인한 적팀과 직접 지정한 라인 상대를 다시 불러와요.";
        Add(top,autoFoesButton,1);Add(top,draft,2);
        Add(top,Text("이름·초성 검색",15,grey),3);
        Add(top,counterQuery,4);
        Add(top,CounterButton("검색 해제",()=>counterQuery.Clear()),5);
        Add(top,CounterButton("모두 지우기",()=>SetCounterEnemies(new int[0])),6);
        body.Children.Add(top);
        counterRoster=new WrapPanel{Height=168};
        foreach(var hero in builds){
            var h=hero;
            var key=CounterButton(h.Korean,()=>PickEnemy(h.Id));key.Height=36;key.Width=108;
            key.FontSize=14;key.Tag=h;
            Threat[] traits;
            if(enemyTraits.TryGetValue(h.Id,out traits))
                key.ToolTip=h.English+"   ·   "+threatNames[(int)traits[0]]+" / "+threatNames[(int)traits[1]]+SkillToolTip(h.Id);
            else key.IsEnabled=false;
            counterRoster.Children.Add(key);counterTiles.Add(h.Id,key);
        }
        body.Children.Add(counterRoster);
        counterLine=Text("",16,grey);counterLine.Height=35;counterLine.Margin=new Thickness(4,0,0,0);
        body.Children.Add(counterLine);
        counterQuery.TextChanged+=delegate{
            var key=BuildHero.Normalize(counterQuery.Text);
            foreach(Button b in counterRoster.Children)b.Visibility=((BuildHero)b.Tag).Matches(key)?Visibility.Visible:Visibility.Collapsed;
            if(ViewingCounters)CounterStatus();
        };
        var issueRow=Row(132,-1);issueRow.Height=48;
        skillChip=CounterButton("스킬별 대응",delegate{counterFocus=-1;skillView=true;ShowCounters();});
        Add(issueRow,skillChip,0);
        var issues=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=counterIssues.Length};
        for(int i=0;i<counterIssues.Length;i++){
            int focus=i-1;
            var chip=CounterButton(focus<0?"조합 기준":threatNames[focus],delegate{
                skillView=false;counterFocus=counterFocus==focus?-1:focus;ShowCounters();
            });
            counterIssues[i]=chip;issues.Children.Add(chip);
        }
        Add(issueRow,issues,1);body.Children.Add(issueRow);
        var head=Row(-1,350);head.Height=48;
        counterHead=Text("",18,gold,true);Add(head,counterHead,0);
        counterWallet=Text("",16,green);counterWallet.HorizontalAlignment=HorizontalAlignment.Right;Add(head,counterWallet,1);
        body.Children.Add(head);
        counterResults=new WrapPanel{Height=310};
        body.Children.Add(counterResults);
        counterFoot=Text("",15,grey);
        counterFoot.Height=39;body.Children.Add(counterFoot);
    }
    void OpenCounters(){
        Modal("CounterPane","카운터 아이템 추천");
        counterQuery.Clear();
        ShowCounters();
    }
    void CounterStatus(){
        int n=counterEnemies.Count;
        bool missing=counterRoster.Children.Cast<Button>().All(b=>b.Visibility!=Visibility.Visible);
        counterLine.Text=(missing?"검색 결과 없음    ·    ":"")+(n==0?
            DraftActive?"난투에서는 상대 영웅이나 힘든 상황을 직접 골라 주세요.":
            manualCounters?"상대를 선택하거나 ‘적팀 자동 인식’으로 돌아가세요.":
            ScanEnabled?"경기 시작 후 상단에서 적을 확인해요. 영웅을 직접 선택할 수도 있어요.":"상단 인식이 꺼져 있어요. 상대 영웅을 직접 골라 주세요.":
            (manualCounters?"직접 선택  ":"적팀 연동  ")+n+" / 6     ·     "+string.Join("    ·    ",counterEnemies.Select(id=>((BuildHero)counterTiles[id].Tag).Korean)));
        counterLine.Foreground=missing?gold:n==0?grey:green;
    }
    void ShowCounters(){
        foreach(var pair in counterTiles)CounterSelected(pair.Value,CounterHasEnemy(pair.Key));
        CounterSelected(skillChip,SkillMode);
        autoFoesButton.IsEnabled=!DraftActive;
        autoFoesButton.Content=ScanEnabled||DraftActive?"적팀 자동 인식":"라인 상대 불러오기";
        CounterSelected(autoFoesButton,!manualCounters&&ScanEnabled);
        for(int i=0;i<counterIssues.Length;i++)CounterSelected(counterIssues[i],!SkillMode&&counterFocus==i-1);
        CounterStatus();CounterResults();
    }
    void PaintCounters(){
        if(ViewingCounters&&counterCash!=CounterBalance)CounterResults();
    }
    void CounterResults(){
        counterCash=CounterBalance;
        counterWallet.Text=counterCash<0?"보유 영혼 인식 대기":(HasCash?"보유 영혼  ":"전환 직전 영혼  ")+counterCash.ToString("N0");
        counterResults.Children.Clear();
        counterFoot.Text=UsingSkillCounters?
            "‘우선 표시’를 누르면 해당 적이 맨 앞에 나옵니다. 아이템을 누르면 구매 목표에서 검색만 합니다. 가격은 부품 할인 전 정가입니다.":
            "영웅의 기본 특성으로 추천해요. 실제 피해가 다르면 상황을 직접 고르세요. 가격은 부품 할인 전이며, 구매 목표 검색만으로는 예약이 바뀌지 않아요.";
        if(UsingSkillCounters){ShowSkillCounters();return;}
        var list=RankCounters(0).Take(6).ToList();
        if(list.Count==0){
            counterHead.Text="어떤 상황에서 자주 쓰러지나요?";
            foreach(var pair in new Dictionary<Threat,string>{
                {Threat.Heal,"상대가 계속 체력을 회복해요"},
                {Threat.Gun,"영웅에게 총을 맞고 금방 쓰러져요"},
                {Threat.Control,"속박이나 기절 뒤에 당해요"},
                {Threat.Air,"하늘에서 쏘는 적을 잡기 어려워요"},
                {Threat.Tank,"공격해도 적의 체력이 잘 안 줄어요"},
                {Threat.Channel,"여러 초 동안 이어지는 궁극기를 끊고 싶어요"}}){
                int issue=(int)pair.Key;
                var card=CounterButton("",delegate{skillView=false;counterFocus=issue;ShowCounters();});
                var labels=new StackPanel();
                labels.Children.Add(Text(pair.Value,16,white,true));
                var link=Text(threatNames[issue]+" 대응 보기  →",15,green);link.Margin=new Thickness(0,12,0,0);labels.Children.Add(link);
                card.Content=labels;card.Width=414;card.Height=144;counterResults.Children.Add(card);
            }
            return;
        }
        counterHead.Text=(counterFocus<0?"상대 조합":threatNames[counterFocus])+" 대응    ·    추천 순서대로 "+list.Count+"개";
        int index=0;
        foreach(var choice in list)counterResults.Children.Add(CounterCard(choice,++index));
    }
    Border CounterCard(ResponseItem choice,int position){
        var item=choice.Item;
        bool top=position==1;
        var body=new StackPanel();
        var row=Row(-1,150);row.Height=29;
        Add(row,Text(position+"   "+item.Name,18,top?green:white,true),0);
        var price=Text("T"+(item.Price==1600?2:item.Price==3200?3:4)+"   ·   "+item.Price.ToString("N0")+" 영혼",15,gold,true);
        price.HorizontalAlignment=HorizontalAlignment.Right;Add(row,price,1);
        body.Children.Add(row);
        Threat key=ResponseType(choice,0);
        var vs=counterEnemies.Where(id=>enemyTraits[id].Contains(key)).OrderByDescending(id=>enemyTraits[id][0]==key)
            .Select(id=>((BuildHero)counterTiles[id].Tag).Korean).ToArray();
        var foe=vs.Length>0?vs[0]+(vs.Length==1?"":" 외 "+(vs.Length-1)+"명"):item.Category;
        var meta=Text(threatNames[(int)key]+" 대응   ·   "+foe+"   ·   "+choice.Method,14,grey);
        meta.ToolTip=item.Category+"   ·   "+item.English+(vs.Length==0?"":"\n대상 예시   "+string.Join(" · ",vs));
        meta.Height=23;body.Children.Add(meta);
        var desc=Text(choice.Reason,15,white);
        desc.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        if(desc.DesiredSize.Width>380){
            int split=choice.Reason.IndexOf(". ",StringComparison.Ordinal);
            if(split<6||split>25)split=choice.Reason.LastIndexOf(' ',choice.Reason.Length*3/5)-1;
            if(split>0)desc.Text=choice.Reason.Substring(0,split+1)+"\n"+choice.Reason.Substring(split+2);
        }
        desc.TextWrapping=TextWrapping.Wrap;desc.LineHeight=21;desc.Height=46;
        body.Children.Add(desc);
        var actions=Row(-1,162);actions.Height=36;
        var budget=counterCash<0?"정가 기준":counterCash<item.Price?(item.Price-counterCash).ToString("N0")+" 영혼 부족":HasCash?"정가 구매 가능":"전환 시 정가 충족";
        Add(actions,Text(budget,14,counterCash>=item.Price?green:grey),0);
        var action=CounterButton("구매 목표에서 찾기",()=>LookUpCounter(item));
        action.FontSize=14;action.Foreground=green;action.ToolTip=item.English+" 검색 · 직접 선택하면 목표가 바뀌어요.";
        Add(actions,action,1);
        body.Children.Add(actions);
        return new Border{Tag=item,Background=B(top?"16322F":"101F22"),BorderBrush=top?green:rule,BorderThickness=new Thickness(1),
            Margin=new Thickness(3),Padding=new Thickness(13,6,13,6),CornerRadius=new CornerRadius(10),Width=414,Height=149,Child=body};
    }
 }
}
