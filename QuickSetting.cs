using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LaneCoach {
 // The saved normal-game default is not the live queue or proof of a purchase.
 static class QuickSetting {
    const string Steam=@"HKEY_CURRENT_USER\Software\Valve\Steam";
    static readonly Regex Entry=new Regex(
        @"^\s*("")?citadel_quickbuy_auto_buy_default(?(1)"")(?=\s|=|:|$)\s*(?:[=:]\s*)?("")?(true|false|1|0)(?(2)"")\s*[,;]?\s*(?://.*)?$",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    public static bool? Parse(string text){
        if(String.IsNullOrEmpty(text))return null;
        bool? result=null;
        using(var lines=new StringReader(text.TrimStart('\uFEFF'))){
            string line;
            while((line=lines.ReadLine())!=null){
                var m=Entry.Match(line);
                if(!m.Success)continue;
                string value=m.Groups[3].Value;
                bool on=value=="1"||value.Equals("true",StringComparison.OrdinalIgnoreCase);
                if(result.HasValue&&result.Value!=on)return null;
                result=on;
            }
        }
        return result;
    }

    public static bool? Read(){
        try{
            string root=Registry.GetValue(Steam,"SteamPath",null) as string;
            object id=Registry.GetValue(Steam+@"\ActiveProcess","ActiveUser",null);
            if(!(id is int)||(int)id==0||root==null||!Regex.IsMatch(root,@"^[A-Za-z]:[\\/]"))return null;
            string account=unchecked((uint)(int)id).ToString(CultureInfo.InvariantCulture);
            string folder=Path.Combine(root,"userdata",account,"1422450");
            bool? result=null;
            foreach(string sub in new[]{@"local\cfg",@"remote\cfg"})
            foreach(string file in new[]{"user_convars_0_slot0.vcfg","machine_convars.vcfg"}){
                string path=Path.Combine(folder,sub,file);
                if(!File.Exists(path))continue;
                using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    if(fs.Length>1024*1024)return null;
                    bool? value;
                    using(var reader=new StreamReader(fs))value=Parse(reader.ReadToEnd());
                    if(!value.HasValue)continue;
                    if(result.HasValue&&result!=value)return null;
                    result=value;
                }
            }
            return result;
        }catch(Exception){return null;}
    }
 }
}
