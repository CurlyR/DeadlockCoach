using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

namespace LaneCoach {
 partial class Coach {
    // Counts and wins for the three offers, first for hero 1 then hero 2.
    StatsBook BrokerRateFixture(uint[] ids,params int[] pairs){
        var roster=new List<BuildHero>{
            new BuildHero("1\t가\tA\t\t123|a||"),new BuildHero("2\t나\tB\t\t123|b||")};
        string rows="V1\t1797991200\t1000000\t1797991200\nH\t1\t500000\t200000\t1000\n"+
            "H\t2\t500000\t200000\t1000\nB\t1\t123\t400\t200\n";
        for(int i=0;i<pairs.Length/2;i++)
            rows+="I\t"+(i/3+1)+"\t"+ids[i%3]+"\t"+pairs[2*i]+"\t"+pairs[2*i+1]+"\n";
        return new StatsBook(rows,roster,brokerItems);
    }
    void CheckBrokerRates(){
        var c=new Coach();c.Init(false);
        try{
            var items=c.brokerItems.Where(i=>i.Tier==1).Take(3).ToArray();
            var ids=items.Select(i=>i.Id).ToArray();
            uint other=c.brokerItems.First(i=>i.Tier==2).Id;
            foreach(var invalid in new uint[][]{null,new uint[0],ids.Take(2).ToArray(),ids.Concat(new[]{other}).ToArray(),
                new[]{ids[0],ids[1],ids[1]},new[]{ids[0],ids[1],0u},new[]{ids[0],ids[1],other}})
                Assert(c.BrokerOfferTier(invalid)==0&&c.BestBroker(invalid,1).Index<0,"invalid regular Broker offers");

            c.unrankedPool.Book=c.BrokerRateFixture(ids,1000,580,50,30,100,42,200,180,49,4,200,150);
            var pick=c.BestBroker(ids,1);
            Assert(pick.Hero==1&&pick.Index==1&&pick.Rates[1].Count==50&&pick.Rates[0].Score>pick.Rates[1].Score,
                "highest actual win rate wins over grade at the 50-observation boundary");
            var all=c.BestBroker(ids,2);
            Assert(all.Hero==0&&all.Index==2&&c.BestBroker(ids,0).Index==2&&
                all.Rates.SequenceEqual(ids.Select(id=>c.stats.Item(0,id))),"49 observations switches all offers to the shared population");
            c.OpenBroker(c.builds.First(h=>h.Id==2));c.SelectBrokerTier(1);
            foreach(var item in items)c.ToggleBrokerItem(item);
            Assert(c.brokerCompare.Text.Contains("전체 영웅")&&c.brokerCompare.Text.Contains(items[2].Name)&&
                c.brokerCompare.Text.Contains(all.Rates[2].Rate),"manual comparison shows the same population and winning offer");
            for(int i=0;i<3;i++){
                var card=(Border)c.brokerCards.Children[i];
                var text=(TextBlock)((StackPanel)card.Child).Children[1];
                Assert(card.Tag==items[i]&&text.Text==BrokerNumbers(all.Rates[i]),"card rates and input order");
            }
            c.UseRankedStats(true);
            var ranked=c.BestBroker(ids,0);
            Assert(ranked.Index>=0&&ranked.Rates.SequenceEqual(ids.Select(id=>c.rankedPool.Book.Item(0,id))),
                "ranked Broker comparisons use their own pool");
            c.UseRankedStats(false);
            Assert(c.BestBroker(ids,2).Index==2&&c.brokerClaims.All(id=>id==0),"restoring regular stats never claims an offer");
            c.ClosePanel();
            c.unrankedPool.Book=c.BrokerRateFixture(ids,50,25,200,100,200,100);
            Assert(c.BestBroker(ids,1).Index==1,"ties prefer more games then the earlier offer");
            c.unrankedPool.Book=c.BrokerRateFixture(ids,100000,50001,300000,150001,200,95);
            pick=c.BestBroker(ids,1);
            Assert(pick.Index==0&&pick.Rates[0].Rate==pick.Rates[1].Rate,"avoid rounding and 32-bit overflow");
            c.unrankedPool.Book=c.BrokerRateFixture(ids,2,0,1,1,3,2);
            pick=c.BestBroker(ids,1);
            Assert(pick.Hero==0&&pick.Index==1&&pick.Rates[1].Count==1,"small pooled samples retain their actual counts");
            c.unrankedPool.Book=c.BrokerRateFixture(ids,100,60,100,40);
            pick=c.BestBroker(ids,1);
            Assert(pick.Index<0&&pick.Rates[2]==null,"an absent pooled offer cannot be compared");
            Console.WriteLine("Regular Broker raw win rates, pooled fallback, queue separation and manual cards passed");
        }finally{c.win.Close();}
    }
 }
}
