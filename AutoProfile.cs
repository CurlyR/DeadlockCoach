using System;
using System.Globalization;


namespace LaneCoach {
 partial class Coach {
    // Prefer the current layout on ties. A manual change takes precedence
    // for the rest of this match or until the client resolution changes.
    bool profilePinned;
    int profileVotes;
    double nextLayoutCheck;
    Region? otherMap;
    void CacheOtherMap(){
        otherMap=null;profileVotes=0;nextLayoutCheck=0;
        try{
            string[] parts=SavedProfiles()[2-profileIndex].Split(' ');
            if(parts.Length!=21)return;
            double[] coords=new double[4];
            for(int i=0;i<4;i++)
                if(!double.TryParse(parts[i],NumberStyles.Float,CultureInfo.InvariantCulture,out coords[i]))return;
            var alt=new Region(coords[0],coords[1],coords[2],coords[3]);
            if(SafeRegion(alt,.488,.488,.18,.488,1)&&!alt.Equals(map))otherMap=alt;
        }catch(Exception){}
    }
    Region? OtherLayout(double now){
        if(!autoProfile||profilePinned||!otherMap.HasValue||Blocking||mapPaused||expandedMap||!foreground||now<nextLayoutCheck)
            return null;
        nextLayoutCheck=now+1.25;
        return otherMap;
    }
    bool BetterLayout(ViewFrame f){
        if(!f.AlternateChecked)return false;
        if(!autoProfile||profilePinned||Blocking||!foreground||!otherMap.HasValue||
           f.Alignment>0||f.AlternateAlignment!=1||f.Client.Size!=resolution){
            profileVotes=0;return false;
        }
        return ++profileVotes>=3;
    }
    void SelectSavedProfile(int index){
        profilePinned=true;
        if(profileIndex!=index)LoadProfile(index);
        ProfileNotice("직접 선택 · 이번 경기에는 자동으로 바꾸지 않아요.");
    }
 }
}
