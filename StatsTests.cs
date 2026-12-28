using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace LaneCoach {
 partial class Coach {
    void CheckFeedFallback(){
        int calls=0;
        bool ranked=activePool.Ranked,sameMode=true;
        Func<string,int,Stream> feed=(url,limit)=>{
            calls++;
            sameMode&=url.Contains("?game_mode=normal&match_mode="+(ranked?"ranked":"unranked")+"&");
            string data;
            if(url.Contains("/game-stats?"))data="[{\"total_matches\":10000}]";
            else if(url.Contains("/hero-stats?"))
                data="["+string.Join(",",builds.Select(h=>"{\"hero_id\":"+h.Id+",\"bucket\":0,\"matches\":200,\"wins\":110,\"losses\":90}"))+"]";
            else if(url.Contains("/hero-build-stats?"))
                data="[{\"hero_id\":13,\"hero_build_id\":211035,\"bucket\":0,\"matches\":150,\"wins\":75,\"losses\":75}]";
            else throw new IOException("Unavailable event data");
            return new MemoryStream(System.Text.Encoding.UTF8.GetBytes(data));
        };
        // Exercise a partial seasonal cache even after the embedded data is final.
        var partialEnd=BrokerStopUtc.AddHours(-1);
        var next=StatsFeed.Collect(stats.End,feed,(long)(partialEnd-StatsBook.Epoch).TotalSeconds,stats.EventRows,ranked);
        var book=new StatsBook(next,builds,brokerItems,ranked);
        Assert(calls==4&&sameMode&&book.Games==10000&&book.EventRows==stats.EventRows&&book.EventEnd==partialEnd,
            "all four API requests use the same mode and keep its own event data on error");
        calls=0;
        StatsFeed.Collect(BrokerStopUtc.AddDays(10),feed,(long)(BrokerStopUtc-StatsBook.Epoch).TotalSeconds,stats.EventRows,ranked);
        Assert(calls==3&&sameMode,"no seasonal requests after final event data cached");
    }
    void CheckRankedStats(BuildHero haze){
        Assert(activePool==unrankedPool&&rankedPool.Filename!=unrankedPool.Filename,"separate ranked cache and default standard");
        foreach(bool ranked in new[]{true,false}){
            bool rejected=false;
            try{new StatsBook(ResourceText(ranked?"stats.tsv":"ranked-stats.tsv"),builds,brokerItems,ranked);}
            catch(InvalidDataException){rejected=true;}
            Assert(rejected,"mode mismatch in cache");
        }
        var original=stats;
        OpenBuilds();ShowHeroes(haze);
        unrankedPool.Fetching=true;
        UseRankedStats(true);
        Assert(stats!=original&&stats.Heroes.Count==44&&stats.Build(haze.Id,"211035")!=null&&stats.EventRows!=original.EventRows,
            "independent ranked heroes, builds and broker rows");
        var hero=stats.Heroes[haze.Id];
        Assert(Txt("StatsStamp").Text.StartsWith("랭크전")&&Txt("BuildName").Text.Contains(hero.Count.ToString("N0"))&&
            Btn("StatsRefresh").IsEnabled&&displayHero==haze,"visible hero refresh on ranked switch");
        var first=Get<WrapPanel>("BuildHeroes").Children[0];
        UseRankedStats(true);
        FinishStats(unrankedPool,original,"delayed result");
        Assert(Get<WrapPanel>("BuildHeroes").Children[0]==first&&!Txt("StatsStamp").Text.Contains("delayed result"),
            "same mode tick and late background completion leave current view untouched");
        unrankedPool.Message="";
        CheckFeedFallback();
        OpenBroker(haze);
        var item=brokerItems.First(i=>i.Tier==brokerTier&&BrokerStat(i)!=null);
        ToggleBrokerItem(item);
        var rankedStat=BrokerStat(item);
        var card=brokerCards.Children[0];
        Assert(Txt("BrokerStamp").Text.StartsWith("랭크전")&&rankedStat==rankedPool.Book.Item(haze.Id,item.Id),"ranked broker source");
        UseRankedStats(false);
        Assert(stats==original&&Txt("BrokerStamp").Text.StartsWith("일반전")&&BrokerStat(item)!=rankedStat&&
            brokerCards.Children[0]!=card&&brokerSelected.Single()==item,"standard restores own data and preserves candidate");
        ResetBroker();ClosePanel();
    }
    void CheckStats(){
        var haze=builds.Single(x=>x.Korean=="헤이즈");
        var f=stats.Heroes[haze.Id];
        Assert(stats.Heroes.Count==44&&f.Count>100&&Math.Abs(f.Share-100.0*f.Count/stats.Games)<.0001,"hero denominator");
        Assert(stats.Build(haze.Id,"211035")!=null&&stats.Build(haze.Id,"211035").Share<100,"known builds beyond shortlist");
        var one=new Figure(99,99){Share=70};
        var two=new Figure(100,75){Share=10};
        var same=new Figure(100,75){Share=10};
        var three=new Figure(900,500){Share=20};
        Figure.Rank(new[]{one,two,three,same},100);
        Assert(one.Score<0&&two.Score==same.Score&&two.Score>three.Score,"min sample, tie, win rate vs popularity");
        Assert(Math.Abs(two.Smoothed-175.0/300)<.00001,"smoothing");
        Assert(brokerItems.Count==67&&brokerItems.Select(i=>i.Id).Distinct().Count()==67,"broker catalogue");
        foreach(int h in new[]{0,haze.Id})
            foreach(var stage in brokerItems.GroupBy(i=>i.Tier)){
                var data=stage.Select(i=>stats.Item(h,i.Id)).Where(x=>x!=null);
                Assert(Math.Abs(data.Sum(x=>x.Share)-100)<.0001,"broker denominator per hero and stage");
                Assert(data.All(x=>x.Count>=50||x.Grade=="보류"),"broker sample threshold");
            }
        var pairs=new System.Collections.Generic.List<BuildHero>{
            new BuildHero("1\t가\tA\t\t123|a||"),new BuildHero("2\t나\tB\t\t123|b||")};
        string sample="V1\t1797991200\t10000\t1797991200\nH\t1\t1100\t500\t1000\nH\t2\t600\t300\t500\n"+
            "B\t1\t123\t400\t200\nB\t2\t123\t100\t70\nI\t1\t"+brokerItems[0].Id+"\t12\t6\n";
        var subset=new StatsBook(sample,pairs,brokerItems);
        Assert(subset.Build(1,"123").Share==40&&subset.Build(2,"123").Share==20&&subset.Item(2,brokerItems[0].Id)==null,
            "same build code for distinct heroes and absent offers");
        var original=stats;
        bool rejected=false;
        try{new StatsBook(ResourceText("stats.tsv")+"\nH\t1\t9\t10\t1",builds,brokerItems);}
        catch(InvalidDataException){rejected=true;}
        Assert(rejected&&stats==original,"malformed cache cannot replace snapshot");

        CheckFeedFallback();
        CheckRankedStats(haze);
        OpenBuilds();ShowHeroes(haze);
        for(int j=1;j<=4;j++){
            Btn("BuildSort").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var first=(Button)Get<WrapPanel>("BuildHeroes").Children[0];
            var expected=j==4?builds[0]:builds.OrderByDescending(x=>j==1?stats.Heroes[x.Id].Score:
                j==2?stats.Heroes[x.Id].Win:stats.Heroes[x.Id].Share).First();
            Assert(first.ToolTip.ToString().StartsWith(expected.English)&&displayHero==haze&&haze.Choices[0].Id=="743477","sort preserves selected hero and copy order");
            if(j==1)Shot("build-stats");
        }
        Btn("BuildBroker").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(BrowsingBroker&&BrokerHeroId==haze.Id&&brokerTier==1,"hero to broker");
        for(int tier=1;tier<=4;tier++){
            SelectBrokerTier(tier);
            Assert(brokerGrid.Children.Count==brokerItems.Count(i=>i.Tier==tier),"items per tier");
            Assert(brokerCards.Children.Count==3&&brokerSelected.Count==0,"examples before selection");
            if(tier==3)Shot("broker");
        }
        Assert(Get<StackPanel>("BrokerPane").ActualHeight<800,"broker fits");
        SelectBrokerTier(1);
        for(int j=1;j<=3;j++){
            brokerOrder.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var first=(BrokerItem)((Button)brokerGrid.Children[0]).Tag;
            var order=brokerItems.Where(x=>x.Tier==1&&BrokerStat(x)!=null).OrderByDescending(x=>
                j==1?BrokerStat(x).Win:j==2?BrokerStat(x).Share:BrokerScore(x));
            Assert(first==order.First(),"broker sort by win rate, acquisition and score");
        }
        foreach(var i in brokerItems.Take(4))ToggleBrokerItem(i);
        Assert(brokerSelected.Count==3&&brokerCards.Children.Count==3,"three candidate limit");
        brokerQuery.Text="hand warmers";
        Assert(brokerGrid.Children.Count==1&&brokerCards.Children.Count==3,"filter preserves selection");
        brokerQuery.Clear();
        Shot("broker-selected");
        var item=brokerSelected[0];
        int before=goalCost;
        ToggleBrokerClaim(item);
        Assert(BrokerClaimed(1)&&before==goalCost,"broker independent of shop");
        ToggleBrokerClaim(item);Assert(!BrokerClaimed(1),"undo");
        ToggleBrokerClaim(item);SelectBrokerTier(2);
        Assert(BrokerClaimed(1)&&!BrokerClaimed(2)&&brokerSelected.Count==0,"independent stages");
        brokerHero.SelectedIndex=0;Shot("broker-all");
        ResetBroker();Assert(!BrokerClaimed(1),"reset broker at next match");
        ClosePanel();
        Console.WriteLine("Hero/build stats, tiers, sorting, broker comparison and lifecycle passed");
    }
 }
}
