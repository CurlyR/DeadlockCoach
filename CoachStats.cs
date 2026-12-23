using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LaneCoach {
 sealed class Figure {
    public readonly int Count,Wins;
    public double Share,Score=-1;
    public double Win{get{return 100.0*Wins/Count;}}
    public double Smoothed{get{return (Wins+100.0)/(Count+200.0);}}
    public string Grade{get{return Score<0?"보류":Score>=80?"S":Score>=65?"A":Score>=45?"B":Score>=25?"C":"D";}}
    public Figure(int n,int wins){
        if(n<1||wins<0||wins>n)throw new InvalidDataException();
        Count=n;Wins=wins;
    }
    public string Pick{get{return Share>0&&Share<.1?"<0.1%":Share.ToString("F1")+"%";}}
    public string Rate{get{return Win.ToString("F1")+"%";}}
    public string Tooltip{get{return Count.ToString("N0")+"경기 중 "+Wins.ToString("N0")+"승 · "+
        (Score<0?"표본 부족으로 등급 보류":"코치 점수 "+Score.ToString("F1")+" / 100");}}
    // Midrank percentiles. Ties get identical scores, independent of catalog order.
    public static void Rank(IEnumerable<Figure> group,int minimum){
        var valid=group.Where(x=>x.Count>=minimum).ToArray();
        if(valid.Length<2)return;
        foreach(var x in valid){
            double wr=0,pick=0;
            foreach(var y in valid){
                wr+=x.Smoothed==y.Smoothed?.5:x.Smoothed>y.Smoothed?1:0;
                pick+=x.Share==y.Share?.5:x.Share>y.Share?1:0;
            }
            x.Score=(80*wr+20*pick)/valid.Length;
        }
    }
 }

 sealed class StatsBook {
    public readonly Dictionary<int,Figure> Heroes=new Dictionary<int,Figure>();
    readonly Dictionary<long,Figure> choices=new Dictionary<long,Figure>();
    readonly Dictionary<long,Figure> items=new Dictionary<long,Figure>();
    public static readonly DateTime Epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
    public readonly DateTime End,EventEnd;
    public readonly int Games;
    public readonly string EventRows;
    static long Pair(int h,uint id){return ((long)h<<32)|id;}
    public Figure Build(int h,string id){Figure f;choices.TryGetValue(Pair(h,uint.Parse(id)),out f);return f;}
    public Figure Item(int h,uint id){Figure f;items.TryGetValue(Pair(h,id),out f);return f;}
    static int Num(string value){return int.Parse(value,NumberStyles.None,CultureInfo.InvariantCulture);}
    public StatsBook(string text,List<BuildHero> roster,List<BrokerItem> catalog,bool ranked=false){
        if(text==null||text.Length>350000)throw new InvalidDataException();
        var lines=text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        if(lines.Length==0)throw new InvalidDataException();
        var meta=lines[0].Split('\t');
        if(meta.Length!=4||meta[0]!=(ranked?"R1":"V1"))throw new InvalidDataException();
        End=Epoch.AddSeconds(Num(meta[1]));Games=Num(meta[2]);EventEnd=Epoch.AddSeconds(Num(meta[3]));
        if(End>DateTime.UtcNow.AddHours(48)&&End>Epoch.AddSeconds(ranked?1798020000:1797991200)||Games<1000||
           EventEnd>End||EventEnd<Epoch.AddSeconds(1797976474))throw new InvalidDataException();
        var totals=new Dictionary<int,int>();
        var allowed=new HashSet<long>(roster.SelectMany(h=>h.Choices.Select(b=>Pair(h.Id,uint.Parse(b.Id)))));
        var ids=new HashSet<uint>(catalog.Select(i=>i.Id));
        var heroIds=new HashSet<int>(roster.Select(h=>h.Id));
        foreach(var line in lines.Skip(1)){
            var p=line.Split('\t');
            if(p.Length!=5)throw new InvalidDataException();
            int h=Num(p[1]);
            if(!heroIds.Contains(h))throw new InvalidDataException();
            if(p[0]=="H"){
                var f=new Figure(Num(p[2]),Num(p[3]));
                if(f.Count>Games)throw new InvalidDataException();
                f.Share=100.0*f.Count/Games;
                Heroes.Add(h,f);totals.Add(h,Num(p[4]));
            }else{
                uint id=uint.Parse(p[2],NumberStyles.None,CultureInfo.InvariantCulture);
                long key=Pair(h,id);
                var f=new Figure(Num(p[3]),Num(p[4]));
                if(p[0]=="I"&&ids.Contains(id))items.Add(key,f);
                else if(p[0]=="B"&&allowed.Contains(key))choices.Add(key,f);
                else throw new InvalidDataException();
            }
        }
        if(Heroes.Count!=roster.Count||choices.Count==0||items.Count==0)throw new InvalidDataException();
        EventRows=string.Join("\n",lines.Where(line=>line.StartsWith("I\t",StringComparison.Ordinal)))+"\n";
        foreach(var pair in choices){
            int count=totals[(int)(pair.Key>>32)];
            if(count<pair.Value.Count)throw new InvalidDataException();
            pair.Value.Share=100.0*pair.Value.Count/count;
        }
        Figure.Rank(Heroes.Values,100);Figure.Rank(choices.Values,100);
        foreach(var i in catalog){
            var data=roster.Select(h=>Item(h.Id,i.Id)).Where(x=>x!=null).ToList();
            if(data.Count>0)items.Add(Pair(0,i.Id),new Figure(data.Sum(x=>x.Count),data.Sum(x=>x.Wins)));
        }
        foreach(int id in heroIds.Concat(new[]{0}))
            foreach(var tier in catalog.GroupBy(x=>x.Tier)){
                var group=tier.Select(i=>Item(id,i.Id)).Where(x=>x!=null).ToList();
                double sum=group.Sum(x=>x.Count);
                foreach(var f in group)f.Share=100.0*f.Count/sum;
                Figure.Rank(group,50);
            }
    }
 }

 partial class Coach {
    // Each request keeps its original queue, even when detection changes mid-download.
    sealed class StatsPool {
        public readonly bool Ranked;
        public StatsBook Book;
        public bool Fetching=false;
        public string Message="";
#if !TEST
        public DateTime Attempt=DateTime.MinValue;
#endif
        public StatsPool(bool ranked){Ranked=ranked;}
        public string Filename{get{return Ranked?"ranked-stats-v1.tsv":"stats-v1.tsv";}}
    }
    readonly StatsPool unrankedPool=new StatsPool(false),rankedPool=new StatsPool(true);
    StatsPool activePool;
    StatsBook stats{get{return activePool.Book;}}
    string StatsModeLabel{get{return activePool.Ranked?"랭크전":"일반전";}}
    string ResourceText(string name){
        using(var r=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))return r.ReadToEnd();
    }
    static Brush GradeBrush(Figure f){
        return f==null||f.Score<0?grey:f.Grade=="S"?gold:f.Grade=="A"?green:f.Grade=="B"?B("95C9F4"):B("BDC4D1");
    }
    const string GradeHelp="코치 등급 · 승률 백분위 80% + 픽률 백분위 20%\n승률에 200경기 50%를 더해 표본이 적을수록 보수적으로 평가해요.\nS 80점 이상 · A 65 · B 45 · C 25 · D 25 미만\n등급은 공식 순위가 아니며 실제 승률은 보정 없이 표시해요.";
    void LoadStats(StatsPool pool){
        pool.Book=new StatsBook(ResourceText(pool.Ranked?"ranked-stats.tsv":"stats.tsv"),builds,brokerItems,pool.Ranked);
#if !TEST
        try{
            var path=Path.Combine(profileFolder,pool.Filename);
            if(File.Exists(path)&&new FileInfo(path).Length<=350000){
                var saved=new StatsBook(File.ReadAllText(path),builds,brokerItems,pool.Ranked);
                if(saved.End>pool.Book.End&&saved.EventEnd>=pool.Book.EventEnd)pool.Book=saved;
            }
        }catch(Exception){}
#endif
    }
    void InitStats(){
        LoadStats(unrankedPool);
        LoadStats(rankedPool);
        activePool=unrankedPool;
        Bind("StatsRefresh",()=>RefreshStats(true));Bind("BrokerRefresh",()=>RefreshStats(true));
        StatsLabels();
    }
    void UseRankedStats(bool ranked){
        var target=ranked?rankedPool:unrankedPool;
        if(target==activePool)return;
        activePool=target;
        StatsLabels();
        RedrawStats();
        if(BrowsingBuilds||BrowsingBroker)RefreshStats(false);
    }
    void RedrawStats(){
        if(BrowsingBuilds)ShowHeroes(displayHero);
        if(BrowsingBroker)ShowBrokerList();
    }
    void StatsLabels(){
        bool fetchingStats=activePool.Fetching;
        foreach(var n in new[]{"StatsRefresh","BrokerRefresh"}){
            Btn(n).IsEnabled=!fetchingStats;
            Btn(n).Content=fetchingStats?"갱신 중…":"통계 갱신";
            Btn(n).ToolTip="Deadlock API · 전 세계 "+StatsModeLabel+" · 한국 시간 기준\n"+GradeHelp;
        }
        Txt("StatsStamp").Text=StatsModeLabel+" 7일  ·  "+stats.Games.ToString("N0")+"경기  ·  "+stats.End.AddHours(9).ToString("MM.dd HH:mm")+" KST  "+activePool.Message;
        Txt("StatsStamp").ToolTip="영웅 픽률 = 등장 경기 / 전체 경기\n빌드 픽률 = 해당 번호 / 같은 영웅의 시작 빌드를 확인한 경기 (도중 변경 제외)\n영웅끼리, 추천 빌드끼리 각각 비교 · 100경기 미만 등급 보류\n"+GradeHelp;
        Txt("BrokerStamp").Text=StatsModeLabel+" · 12.23 06:54 ~ "+stats.EventEnd.AddHours(9).ToString("MM.dd HH:mm")+" KST  "+activePool.Message;
        Txt("BrokerStamp").ToolTip="같은 영웅과 입고 단계에서 집계된 브로커 아이템 획득 건수 기준입니다.\n제안에 등장한 횟수와 무작위 불이익은 공개되지 않아요. 50건 미만은 등급을 보류해요.\n"+GradeHelp;
    }
    void FinishStats(StatsPool pool,StatsBook next,string message){
        pool.Fetching=false;
        pool.Message=message;
        if(next!=null)pool.Book=next;
        if(activePool!=pool)return;
        StatsLabels();
        if(next!=null)RedrawStats();
    }
    void RefreshStats(bool force){
#if !TEST
        var pool=activePool;
        var previous=pool.Book;
        var now=DateTime.UtcNow;
        if(pool.Fetching||(!force&&((now-previous.End).TotalHours<6||(now-pool.Attempt).TotalMinutes<20)))return;
        if((now-pool.Attempt).TotalSeconds<60){
            pool.Message="· 1분 후 재시도";StatsLabels();return;
        }
        pool.Fetching=true;pool.Attempt=now;pool.Message="";StatsLabels();
        string path=Path.Combine(profileFolder,pool.Filename);
        Task.Run(delegate{
            StatsBook next=null;string message="· 갱신 실패, 이전 자료";
            try{
                var raw=StatsFeed.Fetch(now,(long)(previous.EventEnd-StatsBook.Epoch).TotalSeconds,previous.EventRows,pool.Ranked);
                var parsed=new StatsBook(raw,builds,brokerItems,pool.Ranked);
                if(parsed.End>=previous.End&&parsed.EventEnd>=previous.EventEnd){
                    next=parsed;message=next.EventEnd<next.End&&next.EventEnd<BrokerStopUtc?
                        "· 영웅 갱신, 브로커 이전 자료":"· 갱신 완료";
                    string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try{
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        File.WriteAllText(tmp,raw);
                        if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
                    }catch(Exception){message="· 이번 실행만 반영";}
                    finally{try{File.Delete(tmp);}catch(Exception){}}
                }
            }catch(Exception){}
            if(!closing)win.Dispatcher.BeginInvoke(new Action(delegate{
                if(closing)return;
                FinishStats(pool,next,message);
            }));
        });
#endif
    }
 }
}
