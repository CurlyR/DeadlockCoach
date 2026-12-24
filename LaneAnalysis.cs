using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LaneCoach {
 internal sealed class LaneProfile {
    internal readonly int Id;
    internal readonly string Name, Strength, Weakness, Open, Follow, Danger;
    readonly HashSet<string> traits;

    internal LaneProfile(BuildHero hero,string[] cells) {
        Id=hero.Id; Name=hero.Korean;
        traits=new HashSet<string>(cells[1].Split(' '));
        Open=cells[2]; Follow=cells[3]; Strength=cells[4]; Weakness=cells[5]; Danger=cells[6];
    }

    internal bool Has(string trait) {return traits.Contains(trait);}
    internal string Subject(bool first) {
        bool consonant=(Name[Name.Length-1]-'가')%28!=0;
        return Name+(first?(consonant?"이":"가"):(consonant?"은":"는"));
    }
 }

 internal sealed class LanePlan {
    internal string Comparison, Engage, Caution;
    internal int Target;
 }

 // Early skills only. Trait priorities choose a suggestion, never a win probability.
 internal sealed class LaneAnalysis {
    const int Bebop=15, Viscous=35, Venator=65, Haze=13, Paige=67, RatKing=84, Kelvin=12, Mo=18;
    readonly Dictionary<int,LaneProfile> profiles=new Dictionary<int,LaneProfile>();

    internal LaneAnalysis(string data,List<BuildHero> heroes) {
        foreach(string line in data.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)) {
            if(line.StartsWith("#",StringComparison.Ordinal))continue;
            string[] cells=line.Split('\t');
            int id;
            if(cells.Length!=7||cells.Any(String.IsNullOrWhiteSpace)||!Int32.TryParse(cells[0],out id))
                throw new InvalidDataException("lane-profiles.tsv");
            var hero=heroes.Find(h=>h.Id==id);
            if(hero==null||id<=0||profiles.ContainsKey(id))
                throw new InvalidDataException("Unknown or duplicate lane hero "+id);
            profiles.Add(id,new LaneProfile(hero,cells));
        }
        if(heroes.Any(h=>!profiles.ContainsKey(h.Id)))throw new InvalidDataException("Missing lane profile");
    }

    internal LaneProfile Get(int heroId) {
        LaneProfile p;
        return profiles.TryGetValue(heroId,out p)?p:null;
    }

    sealed class Pair {
        internal readonly LaneProfile A,B;
        internal Pair(LaneProfile a,LaneProfile b) {A=a; B=b;}
        internal bool Full {get{return A!=null&&B!=null;}}
        internal bool Has(string trait) {return A!=null&&A.Has(trait)||B!=null&&B.Has(trait);}
        internal bool Has(int id) {return A!=null&&A.Id==id||B!=null&&B.Id==id;}
        internal bool Both(string trait) {return Full&&A.Has(trait)&&B.Has(trait);}
        internal bool Combo(string x,string y) {
            return Full&&(A.Has(x)&&B.Has(y)||A.Has(y)&&B.Has(x));
        }

        // Ties have the same outcome if the user swaps the two enemy slots.
        internal LaneProfile Pick(Func<LaneProfile,int> priority) {
            if(A==null||B==null)return A??B;
            int a=priority(A),b=priority(B);
            return a>b||a==b&&A.Id<B.Id?A:B;
        }
    }

    static int Priority(LaneProfile foe,Pair us) {
        // Protect the shooter before chasing a distant support.
        if(foe.Has("rush")&&foe.Has("lock")&&us.Has("gun")&&!us.Has("save")&&!us.Has(Bebop))return 8;
        if(foe.Has("antiheal")&&us.Has("heal"))return 7;
        if(foe.Has("save")&&foe.Has("heal"))return 6;
        if(foe.Has("heal")||foe.Has("save"))return 5;
        if(foe.Has("air")&&us.Has("close")&&!us.Has("range"))return 0;
        if(foe.Has("bulk"))return 1;
        if(foe.Has("escape")&&!us.Has("lock"))return 2;
        if(foe.Has("gun")||foe.Has("range"))return 4;
        return 3;
    }

    static int Danger(LaneProfile foe,Pair us) {
        if(foe.Id==Bebop)return 9;
        if(foe.Has("antiheal")&&us.Has("heal"))return 8;
        if(foe.Has("suppress")&&us.Has("gun"))return 7;
        if(foe.Has("rush")&&(us.Has("range")||us.Has("gun")||us.Has("heal")))return 6;
        if(foe.Has("lock"))return 5;
        if(foe.Has("zone")&&us.Has("close"))return 4;
        if(foe.Has("gun")||foe.Has("range"))return 3;
        return 2;
    }

    static int Opener(LaneProfile hero,LaneProfile other,Pair enemies) {
        if(hero.Id==Venator&&enemies.Has("heal"))return 10;
        if(hero.Id==Bebop)return 9;
        if(hero.Id==Paige&&other.Has("gun"))return 8;
        if(hero.Id==RatKing&&other.Has("gun"))return 8;
        if(hero.Has("lock")&&!hero.Has("close"))return 7;
        if(hero.Id==Haze&&!other.Has("rush"))return 6;
        if(hero.Has("lock"))return 5;
        if(hero.Has("slow"))return 4;
        if(hero.Has("range"))return 3;
        if(hero.Has("rush"))return 2;
        return 1;
    }

    static string Engage(Pair us,Pair enemies) {
        if(!enemies.Full)return "병사 막타를 챙기고 둘 다 보일 때만 앞으로 나가요";
        if(!us.Full)return "혼자 따라가지 말고 아군과 같은 적을 쏴요";
        LaneProfile first=us.Pick(h=>Opener(h,h==us.A?us.B:us.A,enemies));
        LaneProfile next=first==us.A?us.B:us.A;
        string open=first.Open;
        if(first.Id==Paige&&next.Has("gun"))open="2번 방벽을 주면";
        string follow=next.Id==Bebop?"3번으로 당겨요":next.Follow;
        return first.Subject(true)+" "+open+" "+next.Subject(false)+" "+follow;
    }

    static string Style(Pair pair) {
        if(pair.Both("range"))return "먼 거리 견제";
        if(pair.Both("rush"))return "동시 돌진";
        if(pair.Combo("lock","gun"))return "발을 묶고 집중 사격";
        if(pair.Combo("save","rush"))return "보호받으며 돌진";
        if(pair.Combo("heal","gun"))return "회복하며 연속 사격";
        if(pair.Combo("lock","zone"))return "발을 묶고 범위 공격";
        if(pair.Combo("lock","rush"))return "발을 묶고 접근";
        if(pair.Both("zone"))return "좁은 길 장악";
        if(pair.Has("heal"))return "치료하며 버티기";
        if(pair.Has("range"))return "원거리 견제";
        if(pair.Has("rush"))return "기습 돌진";
        if(pair.Has("gun"))return "연속 사격";
        if(pair.Has("save"))return "서로 보호";
        if(pair.Has("lock"))return "한 명 붙잡기";
        return "길목 압박";
    }

    static string Comparison(Pair us,Pair enemies) {
        if(!enemies.Full)return "상대 두 명을 확인하기 전에는 우리 가디언 쪽에서 싸워요";
        if(!us.Full)return "상대 강점은 "+Style(enemies)+". 우리 둘을 고르면 연계도 보여요";
        if(enemies.Has(Venator)&&us.Has("heal"))
            return "베네터의 유탄은 우리 회복을 줄여요. 화상이 끝난 뒤 치료해요";
        if(us.Has(Venator)&&enemies.Has("heal"))
            return "적이 치료하기 전에 베네터의 1번으로 회복량을 줄여요";
        if(enemies.Has(Viscous)&&us.Has(Bebop))
            return "적 큐브가 폭탄을 막아요. 큐브가 빠진 뒤 갈고리로 당겨요";
        if(us.Has(Viscous)&&enemies.Has(Bebop))
            return "비밥의 폭탄이 터지기 직전에 비스쿠스의 2번으로 막아요";
        if(us.Has(Bebop)&&enemies.Combo("rush","heal"))
            return "앞에서 달려드는 적은 피하고 뒤에서 치료하는 적을 당겨요";
        if(enemies.Has(Mo)&&us.Has("gun"))
            return "모와 크릴의 3번이 우리 사격을 막아요. 모래가 빠진 뒤 연사해요";
        if(enemies.Has(Kelvin)&&us.Has("gun"))
            return "켈빈의 3번은 우리 연사를 늦춰요. 광선을 피한 뒤 함께 쏴요";
        if(us.Has(Mo)&&enemies.Has("gun"))
            return "적이 연사하기 시작할 때 모와 크릴의 3번으로 사격을 막아요";
        if(us.Has(Kelvin)&&enemies.Has("gun"))
            return "적이 연사하면 켈빈의 3번 광선으로 사격 속도를 늦춰요";
        if(enemies.Has("rush")&&us.Has("lock")&&(us.Has("range")||us.Has("gun")))
            return "적이 뛰어들면 묶고 같이 쏴요. 우리 가디언 앞에서 기다려요";
        if(enemies.Has("range")&&us.Has("rush"))
            return "먼 거리에서는 적이 유리해요. 벽 뒤로 돌아 함께 붙어요";
        if(us.Has("range")&&enemies.Has("rush"))
            return "우린 멀리서 견제해요. 적이 붙을 때 쓸 대시를 남겨 둬요";
        if(enemies.Has("heal")&&!us.Has("heal"))
            return "적은 잃은 체력을 채워요. 둘이 같은 적을 노리고 치료하면 빠져요";
        if(us.Has("heal")&&!enemies.Has("heal"))
            return "우린 함께 회복할 수 있어요. 짧게 쏘고 치료한 뒤 다시 나와요";
        string ours=Style(us),theirs=Style(enemies);
        if(ours==theirs)return "양쪽 모두 "+ours+"에 강해요. 먼저 피하고 둘이 반격해요";
        return "우리 · "+ours+"     상대 · "+theirs;
    }

    internal LanePlan Compare(int self,int ally,int enemyA,int enemyB) {
        var us=new Pair(Get(self),ally==self?null:Get(ally));
        var enemies=new Pair(us.Has(enemyA)?null:Get(enemyA),
                             enemyB==enemyA||us.Has(enemyB)?null:Get(enemyB));
        var target=enemies.Pick(e=>Priority(e,us));
        var threat=enemies.Pick(e=>Danger(e,us));
        return new LanePlan {
            Target=target==null?0:target.Id,
            Comparison=Comparison(us,enemies),
            Engage=Engage(us,enemies),
            Caution=threat==null?"적이 안 보이면 아군 쪽으로 물러나요":threat.Name+" · "+threat.Danger
        };
    }
 }
}
