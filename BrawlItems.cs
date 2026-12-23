using System;
using System.Collections.Generic;
using System.Linq;

namespace LaneCoach {
 partial class Coach {
    bool draftArc;
    string miniRecommendation="";
    sealed class PickAdvice {
        public uint Id;
        public int Cohort;
        public string Reason="";
    }
    static string DraftPosition(int index,bool arc){
        return arc&&index>=0&&index<3?new[]{"왼쪽","위쪽","오른쪽"}[index]:(index+1)+"번";
    }
    string PickLine(PickAdvice advice,IList<uint> ids,bool arc){
        if(advice.Id==0)return "";
        return DraftPosition(ids.IndexOf(advice.Id),arc)+"  "+draftItems[advice.Id].Name;
    }
    PickAdvice PickDraft(IList<uint> ids,Func<uint,bool> enhanced,int hero){
        var advice=new PickAdvice{Cohort=hero};
        if(ids.Count<2)return advice;
        int bestFit=ids.Max(id=>CounterFit(id));
        var pool=ids.Where(id=>CounterFit(id)==bestFit).ToArray();
        // Compare one cohort at a time. A single sparse row must not suppress
        // advice or silently mix a hero percentile with a global percentile.
        if(pool.Any(id=>{
            var f=draftStats.Stat(hero,id,enhanced(id));return f==null||f.Score<0;
        }))advice.Cohort=0;
        Func<uint,Figure> stat=id=>draftStats.Stat(advice.Cohort,id,enhanced(id));
        bool graded=pool.All(id=>stat(id)!=null&&stat(id).Score>=0);
        if(graded){
            var top=pool.Max(id=>stat(id).Score);
            pool=pool.Where(id=>Math.Abs(stat(id).Score-top)<.001).ToArray();
        }
        bool tied=pool.Length>1;
        // With incomplete data prefer a relevant item category. If still tied,
        // prefer the enhanced version and the better supported option.
        string group=hero>0?lessons[hero].Group:"";
        string type=group=="지속 사격"?"무기":group=="마법 공격"||group=="구역 장악"?"정신력":"활력";
        uint pick=pool.OrderByDescending(id=>draftItems[id].Type==type)
            .ThenByDescending(id=>enhanced(id)).ThenByDescending(id=>stat(id)==null?0:stat(id).Count).First();
        advice.Id=pick;
        advice.Reason=bestFit>0?CounterKind(pick)+" 대응":
            tied?(graded?"동점 · ":"표본 부족 · ")+(draftItems[pick].Type==type?type+" 우선":enhanced(pick)?"강화 우선":"획득 수 참고"):
            advice.Cohort==0?"전체 영웅 난투 통계":DraftWho(hero)+" 난투 통계";
        return advice;
    }
    uint BestDraft(IList<uint> ids,Func<uint,bool> enhanced,int hero){
        return PickDraft(ids,enhanced,hero).Id;
    }
 }
}
