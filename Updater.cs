using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace LaneCoach {
    // The release source is fixed to this GitHub repository's numeric identity.
    // Only check at launch. No background service, account token or game data.
    internal static class Updater {
        const string Endpoint="https://api.github.com/repositories/1505237455/releases/latest";
        const string DownloadRoot="https://github.com/CurlyR/DeadlockCoach/releases/download/";
        const int MaxSize=16*1024*1024;
        [DataContract] internal sealed class Release {
            [DataMember(IsRequired=true)] public string tag_name { get; set; }
            [DataMember(IsRequired=true)] public bool prerelease { get; set; }
            [DataMember(IsRequired=true)] public bool draft { get; set; }
            [DataMember(IsRequired=true)] public Asset[] assets { get; set; }
        }
        [DataContract] internal sealed class Asset {
            [DataMember] public string name { get; set; }
            [DataMember] public string browser_download_url { get; set; }
            [DataMember] public string digest { get; set; }
            [DataMember] public string state { get; set; }
            [DataMember] public long size { get; set; }
        }
        internal static readonly Version Current=Assembly.GetExecutingAssembly().GetName().Version;
        internal static string Status="업데이트 확인 전";
        internal static string Label { get {return "v"+Current.ToString(3)+"  ·  "+Status;} }
        static readonly string[] AssetHosts={"release-assets.githubusercontent.com","objects.githubusercontent.com","github-releases.githubusercontent.com"};
        static byte[] Fetch(string address,int maximum,bool asset){
            var uri=new Uri(address);
            for(int hop=0;hop<4;hop++){
                if(uri.Scheme!="https" || !uri.IsDefaultPort || uri.UserInfo.Length>0 ||
                  (hop>0 && (!asset || !AssetHosts.Contains(uri.Host))))throw new InvalidDataException();
                var req=(HttpWebRequest)WebRequest.Create(uri);
                req.UserAgent="DeadlockCoach/"+Current.ToString(3);
                req.Accept=asset?"application/octet-stream":"application/vnd.github+json";
                req.AllowAutoRedirect=false;
                req.Timeout=asset?6000:3000;
                req.ReadWriteTimeout=req.Timeout;
                using(var response=(HttpWebResponse)req.GetResponse()){
                    int code=(int)response.StatusCode;
                    if(code>=300 && code<400){
                        uri=new Uri(uri,response.Headers["Location"]);continue;
                    }
                    if(code!=200 || response.ContentLength>maximum)throw new InvalidDataException();
                    using(Stream src=response.GetResponseStream())
                    using(var sink=new MemoryStream()){
                        var buf=new byte[16384];
                        int count;
                        while((count=src.Read(buf,0,buf.Length))>0){
                            if(sink.Length+count>maximum)throw new InvalidDataException();
                            sink.Write(buf,0,count);
                        }
                        return sink.ToArray();
                    }
                }
            }
            throw new InvalidDataException();
        }
        static Release Latest(){
            var data=Fetch(Endpoint,512*1024,false);
            using(var stream=new MemoryStream(data))return (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(stream);
        }
        internal static Asset Select(Release release,Version local,out Version next){
            next=null;
            if(release==null||release.draft||release.prerelease||release.assets==null||
               !Regex.IsMatch(release.tag_name??"", @"\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z"))return null;
            if(!Version.TryParse(release.tag_name.Substring(1)+".0",out next)||next<=local)return null;
            var matches=release.assets.Where(a=>a!=null&&a.name=="DeadlockCoach.exe").ToArray();
            if(matches.Length!=1)return null;
            Asset asset=matches[0];
            if(asset.state!="uploaded"||asset.size<=0||asset.size>MaxSize||
                asset.browser_download_url!=DownloadRoot+release.tag_name+"/DeadlockCoach.exe"||
                !Regex.IsMatch(asset.digest??"", @"\Asha256:[a-fA-F0-9]{64}\z"))return null;
            return asset;
        }
        internal static bool Valid(byte[] bytes,Asset asset){
            if(bytes==null||bytes.Length!=asset.size)return false;
            using(var sha=SHA256.Create()){
                string digest="sha256:"+BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
                return String.Equals(digest,asset.digest,StringComparison.OrdinalIgnoreCase);
            }
        }
        static bool Started(string id){
            Guid token;
            if(!Guid.TryParseExact(id,"N",out token))return false;
            try{using(var ready=EventWaitHandle.OpenExisting(@"Local\DeadlockCoachReady_"+id))return true;}
            catch{return false;}
        }
        internal static string Incoming(string[] args){
            if(args.Length==2 && args[0]=="--updated" && Started(args[1]))return args[1];
            return null;
        }
        internal static void Ready(string id){
            if(id==null)return;
            try{using(var ready=EventWaitHandle.OpenExisting(@"Local\DeadlockCoachReady_"+id))ready.Set();}
            catch{return;}
            // Delete only our own randomly named previous executable once the old process exits.
            string old=Assembly.GetExecutingAssembly().Location+".previous-"+id;
            ThreadPool.QueueUserWorkItem(delegate{
                for(int i=0;i<30;i++){
                    Thread.Sleep(400);
                    try{
                        if(!File.Exists(old))break;
                        var info=AssemblyName.GetAssemblyName(old);
                        if(info.Name!="DeadlockCoach"||info.Version>=Current)break;
                        File.Delete(old);break;
                    }catch(Exception){}
                }
            });
        }
        internal static bool Own(Mutex one){
            try{return one.WaitOne(0);}catch(AbandonedMutexException){return true;}
        }
        // Only the calling thread can replace the running file. A timed-out network
        // task may finish later, but cannot touch local files or trigger a restart.
        internal static bool TryUpgrade(Mutex one){
            try{
                ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
                var lookup=Task.Run(()=>Latest());
                if(!lookup.Wait(3700)){Status="업데이트 확인 시간 초과";return false;}
                var release=lookup.Result;
                Version next;Asset asset=Select(release,Current,out next);
                if(asset==null){
                    Status=next!=null && next<=Current?"최신 버전":"정식 릴리스 확인 불가";
                    return false;
                }
                var download=Task.Run(()=>Fetch(asset.browser_download_url,(int)asset.size,true));
                if(!download.Wait(11000)||!Valid(download.Result,asset)){
                    Status="새 버전 확인 실패 · 현재 버전 유지";return false;
                }
                return Install(one,download.Result,next,asset);
            }catch(Exception){Status="업데이트 확인 실패 · 현재 버전 유지";return false;}
        }
        static bool Install(Mutex one,byte[] payload,Version version,Asset asset){
            string file=Assembly.GetExecutingAssembly().Location;
            string id=Guid.NewGuid().ToString("N");
            string temp=file+".incoming-"+id, old=file+".previous-"+id;
            bool moved=false,installed=false,unlocked=false,created=false;
            Status="업데이트 적용 실패 · 현재 버전 유지";
            try{
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    created=true;output.Write(payload,0,payload.Length);output.Flush(true);
                }
                if(!Valid(File.ReadAllBytes(temp),asset))return false;
                var name=AssemblyName.GetAssemblyName(temp);
                if(name.Name!="DeadlockCoach"||name.Version!=version)return false;
                using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\DeadlockCoachReady_"+id)){
                    File.Move(file,old);moved=true;
                    File.Move(temp,file);installed=true;
                    one.ReleaseMutex();unlocked=true;
                    using(var child=Process.Start(new ProcessStartInfo(file,"--updated "+id){
                        WorkingDirectory=Path.GetDirectoryName(file),UseShellExecute=false
                    })){
                        if(child==null)throw new IOException();
                        for(int i=0;i<100;i++){
                            if(ready.WaitOne(120))return true;
                            if(child.HasExited)throw new IOException();
                        }
                        // Never swap an executable underneath a still-running child.
                        if(!child.HasExited)return true;
                        throw new IOException();
                    }
                }
            }catch(Exception){
                if(unlocked && !Own(one))return true;
                if(installed&&File.Exists(file))File.Move(file,temp);
                if(moved && !File.Exists(file))File.Move(old,file);
                return false;
            }finally{
                if(created)try{File.Delete(temp);}catch(Exception){}
            }
        }
    }
}

