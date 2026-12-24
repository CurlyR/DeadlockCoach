using System;
using System.IO;
using System.Linq;

namespace LaneCoach {
 partial class Coach {
    void CheckLaneAnalysis() {
        var lanes=new LaneAnalysis(ResourceText("lane-profiles.tsv"),builds);
        Assert(builds.Count==44&&lanes.Get(0)==null&&lanes.Get(-1)==null,"lane hero lookup");
        for(int i=0;i<builds.Count;i++) {
            var hero=builds[i];
            var p=lanes.Get(hero.Id);
            Assert(p!=null&&p.Name==hero.Korean,"lane profile identity");
            foreach(string s in new[]{p.Strength,p.Weakness,p.Follow,p.Danger,p.Open})
                Assert(s.Length<=31&&!s.Contains("4번")&&!s.Contains("궁극기"),"early skills "+p.Name);
            for(int j=0;j<builds.Count;j++) {
                if(i==j)continue;
                var duo=builds[j];
                var enemies=builds.Where(h=>h!=hero&&h!=duo).Skip((i+j)%(builds.Count-3)).Take(2).ToArray();
                int a=enemies[0].Id,b=enemies[1].Id;
                var plan=lanes.Compare(hero.Id,duo.Id,a,b);
                var swap=lanes.Compare(hero.Id,duo.Id,b,a);
                Assert((plan.Target==a||plan.Target==b)&&swap.Target==plan.Target&&
                       swap.Comparison==plan.Comparison&&swap.Engage==plan.Engage&&swap.Caution==plan.Caution,
                       "lane target independent of opponent slot order");
                Assert(plan.Engage.Contains(hero.Korean)&&plan.Engage.Contains(duo.Korean),"both heroes participate");
                foreach(string s in new[]{plan.Comparison,plan.Engage,plan.Caution})
                    Assert(!String.IsNullOrWhiteSpace(s)&&s.Length<=56,"lane instruction length");
            }
        }

        var pick=lanes.Compare(13,15,87,6);
        var protect=lanes.Compare(13,67,87,6);
        Assert(pick.Target==87&&pick.Engage.Contains("비밥이 3번")&&pick.Engage.Contains("헤이즈는"),"pull healer instead of diver");
        Assert(lanes.Compare(13,1,87,6).Target==6,"two exposed shooters focus the diver");
        Assert(protect.Target==87&&protect.Engage.Contains("페이지가 2번")&&protect.Caution.Contains("에이브럼스"),
               "ally shield changes focus while the diver is still dangerous");
        var rescue=lanes.Compare(13,35,15,87);
        Assert(rescue.Target==87&&rescue.Comparison.Contains("비스쿠스의 2번")&&rescue.Caution.Contains("비밥"),
               "distinguish first target and threat");
        Assert(lanes.Compare(15,87,13,35).Comparison.Contains("큐브가 빠진"),"play around the cube");
        Assert(lanes.Compare(65,15,12,3).Engage.Contains("베네터가 1번"),"antiheal before burst");
        Assert(lanes.Compare(12,3,65,15).Comparison.Contains("회복을 줄여요"),"avoid enemy antiheal");
        Assert(lanes.Compare(13,67,18,58).Comparison.Contains("모와 크릴의 3번"),"disarm versus sustained fire");

        var blank=lanes.Compare(0,0,0,0);
        var partial=lanes.Compare(13,0,0,15);
        Assert(blank.Target==0&&partial.Target==15&&partial.Caution.Contains("비밥")&&!partial.Engage.Contains("헤이즈"),
               "partial lane does not invent a partner");
        Assert(lanes.Compare(13,13,13,9999).Target==0&&
               lanes.Compare(13,0,15,15).Comparison==partial.Comparison,"unknown and duplicate slots");
        bool rejected=false;
        try {new LaneAnalysis("",builds);}catch(InvalidDataException){rejected=true;}
        Assert(rejected,"missing profiles rejected");
        Console.WriteLine("Lane profiles, all ally pairs, matchup interactions and partial lineups passed");
    }
 }
}
