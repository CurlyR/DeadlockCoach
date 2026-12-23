using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Path=System.IO.Path;

namespace LaneCoach {
 internal static partial class StatsFeed {
    // Street Brawl has a draft instead of the normal shop. Enhanced variants
    // have the same asset ID, so the two queries must never overlap.
    internal static string DraftStats(DateTime utc,HashSet<uint> ids,HashSet<int> heroes){
        ServicePointManager.SecurityProtocol|=(SecurityProtocolType)3072;
        long end=(long)(utc-StatsBook.Epoch).TotalHours*3600;
        string query=Api+"item-stats?game_mode=street_brawl&match_mode=unranked&min_unix_timestamp="+(end-86400)+
            "&max_unix_timestamp="+end+"&bucket=hero&min_matches=1&corrupted_items=include&enhanced_items=";
        var output=new StringBuilder("D1\t"+end+"\n");
        for(int flag=0;flag<2;flag++){
            var url=query+(flag==0?"exclude":"only");
            foreach(var row in Rows<Row>(Download(url,12000000),80000)){
                Validate(row);
                if(row.matches>0&&ids.Contains(row.item_id)&&heroes.Contains(row.bucket))
                    output.AppendFormat(Inv,"{0}\t{1}\t{2}\t{3}\t{4}\n",row.bucket,row.item_id,flag,row.matches,row.wins);
            }
        }
        return output.ToString();
    }
 }
 sealed class DraftItem {
    public readonly uint Id;
    public readonly string Name,English,Type,Tip;
    public readonly int Tier;
    public DraftItem(string line){
        var p=line.Split('\t');Id=uint.Parse(p[0]);Name=p[1];English=p[2];
        Tier=int.Parse(p[3]);Type=p[4];Tip=p[5];
    }
    public DraftItem(BrokerItem item){
        Id=item.Id;Name=item.Name;English=item.English;Tier=6;Type=item.Kind;Tip=item.Tip;
    }
    public string Label{get{return Tier==6?"브로커":Tier==5?"전설":"T"+Tier;}}
 }
 sealed class DraftBook {
    public readonly DateTime End;
    readonly Dictionary<long,Figure> figures=new Dictionary<long,Figure>();
    static long Key(int hero,uint item,bool enhanced){return ((2L*hero+(enhanced?1:0))<<32)|item;}
    public Figure Stat(int hero,uint id,bool up){
        Figure f;figures.TryGetValue(Key(hero,id,up),out f);return f;
    }
    public DraftBook(string raw,List<BuildHero> heroes,Dictionary<uint,DraftItem> catalog){
        if(raw==null||raw.Length>1300000)throw new InvalidDataException();
        var lines=raw.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        if(lines.Length<2)throw new InvalidDataException();
        var header=lines[0].Split('\t');
        if(header.Length!=2||header[0]!="D1")throw new InvalidDataException();
        End=StatsBook.Epoch.AddSeconds(long.Parse(header[1],CultureInfo.InvariantCulture));
        if(End>StatsBook.Epoch.AddSeconds(1797994800)&&End>DateTime.UtcNow.AddHours(1))throw new InvalidDataException();
        var roster=new HashSet<int>(heroes.Select(x=>x.Id));
        foreach(var line in lines.Skip(1)){
            var a=line.Split('\t');
            if(a.Length!=5)throw new InvalidDataException();
            int h=int.Parse(a[0]);uint id=uint.Parse(a[1]);
            if(!roster.Contains(h)||!catalog.ContainsKey(id)||(a[2]!="0"&&a[2]!="1"))throw new InvalidDataException();
            var stat=new Figure(int.Parse(a[3]),int.Parse(a[4]));
            if(stat.Count>10000000)throw new InvalidDataException();
            figures.Add(Key(h,id,a[2]=="1"),stat);
        }
        foreach(bool up in new[]{false,true}){
            foreach(var item in catalog.Values){
                var group=roster.Select(h=>Stat(h,item.Id,up)).Where(f=>f!=null).ToList();
                if(group.Count>0)figures.Add(Key(0,item.Id,up),new Figure(group.Sum(f=>f.Count),group.Sum(f=>f.Wins)));
            }
            var tiers=catalog.Values.GroupBy(i=>i.Tier).ToArray();
            foreach(int hero in roster.Concat(new[]{0})){
                int coverage=0;
                foreach(var tier in tiers){
                    var set=tier.Select(i=>Stat(hero,i.Id,up)).Where(f=>f!=null).ToArray();
                    if(tier.Key<=5)coverage+=set.Length;
                    double total=set.Sum(f=>(double)f.Count);
                    foreach(var f in set)f.Share=f.Count*100.0/total;
                    Figure.Rank(set,50);
                }
                if(coverage<50)throw new InvalidDataException();
            }
        }
    }
 }
 partial class Coach {
    DraftBook draftStats;
    bool draftFetching=false;
    string draftStatus="";
#if !TEST
    DateTime draftAttempt=DateTime.MinValue;
#endif
    string DraftFile{get{return Path.Combine(profileFolder,"street-v1.tsv");}}
    void LoadDraftStats(){
        draftStats=new DraftBook(ResourceText("draft-stats.tsv"),builds,draftItems);
#if !TEST
        try{
            if(File.Exists(DraftFile)&&new FileInfo(DraftFile).Length<1300000){
                var next=new DraftBook(File.ReadAllText(DraftFile),builds,draftItems);
                if(next.End>draftStats.End)draftStats=next;
            }
        }catch(Exception){}
#endif
    }
    void DraftStamp(){
        draftRefresh.IsEnabled=!draftFetching;
        draftRefresh.Content=draftFetching?"갱신 중…":"통계 갱신";
        draftStamp.Text="난투 24시간  ·  "+draftStats.End.AddHours(9).ToString("MM.dd HH:mm")+" KST  "+draftStatus;
    }
    void RefreshDraft(bool force){
#if !TEST
        var now=DateTime.UtcNow;
        if(draftFetching||(!force&&((now-draftStats.End).TotalHours<6||(now-draftAttempt).TotalMinutes<20)))return;
        if((now-draftAttempt).TotalMinutes<1){draftStatus="· 1분 후 재시도";DraftStamp();return;}
        draftFetching=true;draftAttempt=now;draftStatus="";DraftStamp();
        string path=DraftFile;
        Task.Run(delegate{
            DraftBook next=null;string status="· 갱신 실패, 이전 자료";
            try{
                var raw=StatsFeed.DraftStats(now,new HashSet<uint>(draftItems.Keys),new HashSet<int>(builds.Select(x=>x.Id)));
                var parsed=new DraftBook(raw,builds,draftItems);
                if(parsed.End>=draftStats.End){
                    next=parsed;status="· 갱신 완료";
                    string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try{
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        File.WriteAllText(tmp,raw);
                        if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
                    }catch(Exception){status="· 이번 실행만 반영";}
                    finally{try{File.Delete(tmp);}catch(Exception){}}
                }
            }catch(Exception){}
            if(!closing)win.Dispatcher.BeginInvoke(new Action(delegate{
                if(closing)return;
                if(next!=null)draftStats=next;
                draftFetching=false;draftStatus=status;DraftStamp();
                if(BrowsingDraft)PaintDraft();
                draftOverlayKey="";
            }));
        });
#endif
    }
 }
}
