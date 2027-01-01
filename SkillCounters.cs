using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LaneCoach {
 partial class Coach {
    // Each entry answers one particular ability, not every build of a hero.
    sealed class SkillAnswer {
        internal readonly int Hero,Slot;
        internal readonly uint Id;
        internal readonly ShopItem Item;
        internal readonly string Method,Timing,Title;
        internal SkillAnswer(int hero,int slot,HeroLesson lesson,ShopItem item,string method,string timing){
            Hero=hero;Slot=slot;Item=item;Id=uint.Parse(item.Id);
            Method=method;Timing=timing;Title=slot+"번 "+lesson.Names[slot-1];
        }
    }
    static Dictionary<int,SkillAnswer[]> ReadSkillCounters(string source,Dictionary<int,HeroLesson> heroes){
        var entries=new Dictionary<int,List<SkillAnswer>>();
        var methods=new[]{"선제","차단","생존","해제","방어","억제"};
        foreach(var line in source.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
            if(line.StartsWith("#"))continue;
            var f=line.Split('\t');
            int hero,slot;
            ShopItem item;
            if(f.Length!=5||!int.TryParse(f[0],out hero)||!heroes.ContainsKey(hero)||
               !int.TryParse(f[1],out slot)||slot<1||slot>4||
               !ShopBook.ById.TryGetValue(f[2],out item)||item.Price<=0||
               !methods.Contains(f[3])||string.IsNullOrWhiteSpace(f[4])||f[4].Length>40)
                throw new InvalidDataException("Invalid skill counter: "+line);
            List<SkillAnswer> row;
            if(!entries.TryGetValue(hero,out row))entries.Add(hero,row=new List<SkillAnswer>());
            if(row.Any(a=>a.Slot==slot||a.Item==item))throw new InvalidDataException("Duplicate skill counter: "+line);
            row.Add(new SkillAnswer(hero,slot,heroes[hero],item,f[3],f[4]));
        }
        if(entries.Count!=heroes.Count||entries.Values.Any(row=>row.Count!=2))
            throw new InvalidDataException("Expected two skill counters per hero");
        return entries.ToDictionary(pair=>pair.Key,pair=>pair.Value.ToArray());
    }

    Dictionary<int,SkillAnswer[]> skillBook;
    bool skillView=true,manualCounters;
    int priorityEnemy;
    readonly int[] autoFoes=new int[6];
    bool SkillMode{get{return skillView&&counterFocus<0;}}
    bool UsingSkillCounters{get{return SkillMode&&counterEnemies.Count>0;}}
    string SkillToolTip(int id){
        return "\n"+String.Join("\n",skillBook[id].Select(a=>a.Title+"  →  "+a.Item.Name+"   ·   "+a.Timing));
    }
    void ClearDetectedCounters(){
        if(manualCounters||counterEnemies.Count==0)return;
        counterEnemies.Clear();priorityEnemy=0;
        if(ViewingCounters)ShowCounters();
    }
    void AddAutoFoe(int id,ref int n){
        if(n>=6||id==0||id==LaneId(0)||id==LaneId(1)||!skillBook.ContainsKey(id))return;
        for(int i=0;i<n;i++)if(autoFoes[i]==id)return;
        autoFoes[n++]=id;
    }
    // Reuse the two-sample portrait roster. Never infer enemies from the
    // left side, an unconfirmed portrait or the pregame assignment.
    void SyncSkillEnemies(int seconds){
        if(manualCounters||skillBook==null)return;
        int count=0;
        if(!DraftActive){
            for(int i=2;i<=3;i++)AddAutoFoe(lanePicks[i],ref count);
            if(ScanEnabled&&seconds>0){
                int self=LaneId(0);
                int pair=CurrentHero!=null&&CurrentHero.Id!=self?-1:topRoster.EnemyPair(self);
                for(int i=0;i<6;i++){
                    // Substitute explicit lane edits at their known slots.
                    int id=pair>=0&&(i==pair||i==pair+1)?LaneId(2+i-pair):topRoster.Enemy(i);
                    AddAutoFoe(id,ref count);
                }
            }
        }
        int same=0;
        while(same<count&&same<counterEnemies.Count&&counterEnemies[same]==autoFoes[same])same++;
        if(same==count&&same==counterEnemies.Count)return;
        counterEnemies.Clear();
        for(int i=0;i<count;i++)counterEnemies.Add(autoFoes[i]);
        if(!CounterHasEnemy(priorityEnemy))priorityEnemy=0;
        if(ViewingCounters)ShowCounters();
    }
    void AutoCounters(){
        manualCounters=false;counterFocus=-1;skillView=true;priorityEnemy=0;
        counterQuery.Clear();
        SyncSkillEnemies(clock.Time(Now));ShowCounters();
    }
    void TogglePriority(int hero){
        if(!CounterHasEnemy(hero))return;
        priorityEnemy=priorityEnemy==hero?0:hero;
        ShowCounters();
    }
    // Keep the order stable while reading. A pinned opponent comes first,
    // followed by the two lane opponents, then the remaining portraits.
    IEnumerable<int> SkillOrder(){
        return counterEnemies.OrderByDescending(id=>id==priorityEnemy).ThenByDescending(LaneEnemy);
    }
    SkillAnswer MatchSkill(uint item){
        if(!UsingSkillCounters)return null;
        SkillAnswer best=null;
        foreach(int id in counterEnemies){
            var pair=skillBook[id];
            for(int i=0;i<pair.Length;i++){
                if(pair[i].Id!=item)continue;
                if(id==priorityEnemy)return pair[i];
                if(best==null||LaneEnemy(id)&&!LaneEnemy(best.Hero))best=pair[i];
            }
        }
        return best;
    }
    int Coverage(uint item){
        int n=0;
        foreach(int id in counterEnemies){
            var pair=skillBook[id];
            if(pair[0].Id==item||pair[1].Id==item)n++;
        }
        return n;
    }
    string SharedCounter(){
        var group=counterEnemies.SelectMany(id=>skillBook[id]).GroupBy(a=>a.Item)
            .Where(g=>g.Count()>1).OrderByDescending(g=>g.Count())
            .ThenBy(g=>g.Key.Price).FirstOrDefault();
        return group==null?"":"공통 대응  "+group.Key.Name+"  ·  "+group.Count()+"명";
    }
 }
}
