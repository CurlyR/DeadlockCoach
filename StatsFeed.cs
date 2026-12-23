using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;

namespace LaneCoach {
    internal static partial class StatsFeed {
        const string Api="https://api.deadlock-api.com/v1/analytics/";
        const long BrokerStart=1797976474L, BrokerEnd=1798272000L;
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;

        public static string Fetch(DateTime utc,long previousEnd=0,string previousItems=null,bool ranked=false) {
            ServicePointManager.SecurityProtocol|=(SecurityProtocolType)3072; // TLS 1.2
            return Collect(utc,Download,previousEnd,previousItems,ranked);
        }

        static Stream Download(string url,int limit) {
            var request=(HttpWebRequest)WebRequest.Create(url);
            request.Method="GET";
            request.Accept="application/json";
            request.UserAgent="DeadlockCoach/"+typeof(StatsFeed).Assembly.GetName().Version;
            request.AllowAutoRedirect=false;
            request.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
            request.Timeout=20000;
            request.ReadWriteTimeout=10000;
            var timer=Stopwatch.StartNew();
            using(var response=(HttpWebResponse)request.GetResponse()) {
                if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>limit)
                    throw new InvalidDataException();
                using(var input=response.GetResponseStream()) {
                    var data=new MemoryStream();
                    var bytes=new byte[32768];
                    int n;
                    while((n=input.Read(bytes,0,bytes.Length))>0) {
                        if(timer.ElapsedMilliseconds>45000) throw new TimeoutException();
                        // Content-Length can be absent, or describe compressed bytes.
                        if(data.Length+n>limit) throw new InvalidDataException();
                        data.Write(bytes,0,n);
                    }
                    data.Position=0;
                    return data;
                }
            }
        }

        [DataContract]
        sealed class Game {
            [DataMember(IsRequired=true)] public int total_matches { get; set; }
        }
        [DataContract]
        sealed class Row {
            [DataMember(IsRequired=true)] public int matches { get; set; }
            [DataMember(IsRequired=true)] public int wins { get; set; }
            [DataMember(IsRequired=true)] public int losses { get; set; }
            [DataMember(IsRequired=true)] public int bucket { get; set; }
            [DataMember] public int hero_id { get; set; }
            [DataMember] public int hero_build_id { get; set; }
            [DataMember] public uint item_id { get; set; }
            public int BuildTotal;
        }

        // The Framework JSON reader can stop at the first closing bracket and
        // silently accept another response after it. These endpoints return
        // flat arrays of records with numeric fields.
        static void CheckEnvelope(Stream input) {
            byte[] block=new byte[16384];
            int n;
            bool closed=false;
            while((n=input.Read(block,0,block.Length))>0) {
                int start=0;
                if(!closed) {
                    start=Array.IndexOf(block,(byte)']',0,n)+1;
                    if(start==0) continue;
                    closed=true;
                }
                for(int j=start;j<n;j++)
                    if(block[j]!=' ' && block[j]!='\t' && block[j]!='\r' && block[j]!='\n')
                        throw new InvalidDataException();
            }
            if(!closed) throw new InvalidDataException();
            input.Position=0;
        }

        // Read one object at a time. A week of build data contains over 100,000 rows.
        static IEnumerable<T> Rows<T>(Stream input,int maximum) where T:class {
            var parser=new DataContractJsonSerializer(typeof(T));
            var quotas=new XmlDictionaryReaderQuotas { MaxDepth=12, MaxStringContentLength=4096 };
            using(input) {
                CheckEnvelope(input);
                using(var reader=JsonReaderWriterFactory.CreateJsonReader(input,quotas)) {
                    if(!reader.IsStartElement("root") || reader.GetAttribute("type")!="array")
                        throw new InvalidDataException();
                    reader.ReadStartElement();
                    int count=0;
                    while(reader.IsStartElement("item")) {
                        if(++count>maximum || reader.GetAttribute("type")!="object") throw new InvalidDataException();
                        T row=(T)parser.ReadObject(reader,false);
                        if(row==null) throw new InvalidDataException();
                        yield return row;
                    }
                    reader.ReadEndElement();
                    if(count==0 || reader.MoveToContent()!=XmlNodeType.None) throw new InvalidDataException();
                }
            }
        }

        static IEnumerable<string[]> Catalog(string name) {
            using(var reader=new StreamReader(typeof(StatsFeed).Assembly.GetManifestResourceStream(name))) {
                string line;
                while((line=reader.ReadLine())!=null)
                    if(line.Length>0 && line[0]!='#') yield return line.Split('\t');
            }
        }

        static long Key(int hero,uint id) { return ((long)hero<<32)|id; }
        static string Query(long start,long end,bool ranked) {
            return String.Format(Inv,"?game_mode=normal&match_mode={0}&min_unix_timestamp={1}&max_unix_timestamp={2}",
                ranked?"ranked":"unranked",start,end);
        }
        static void Validate(Row row) {
            if(row.matches<0 || row.wins<0 || row.wins>row.matches || row.losses!=row.matches-row.wins)
                throw new InvalidDataException();
        }

        // Caller owns scheduling and persistence. Return only complete, validated snapshots.
        internal static string Collect(DateTime utc,Func<string,int,Stream> download,long previousEnd=0,string previousItems=null,bool ranked=false) {
            if(utc.Kind==DateTimeKind.Local) utc=utc.ToUniversalTime();
            long end=(utc.Ticks-new DateTime(1970,1,1).Ticks)/TimeSpan.TicksPerHour*3600L;
            long brokerEnd=Math.Min(end,BrokerEnd);
            if(brokerEnd<=BrokerStart) throw new InvalidDataException();
            string week=Query(end-7*86400L,end,ranked);
            string sales=Query(BrokerStart,brokerEnd,ranked)+"&bucket=hero&min_matches=1&corrupted_items=include";

            var recommended=new HashSet<long>();
            var roster=new HashSet<int>();
            foreach(string[] fields in Catalog("builds.tsv")) {
                int hero=Int32.Parse(fields[0],Inv);
                roster.Add(hero);
                for(int j=4;j<fields.Length;j++)
                    recommended.Add(Key(hero,UInt32.Parse(fields[j].Split('|')[0],Inv)));
            }
            var broker=new HashSet<uint>();
            foreach(string[] fields in Catalog("broker.tsv")) broker.Add(UInt32.Parse(fields[9],Inv));

            int games=0;
            foreach(var summary in Rows<Game>(download(Api+"game-stats"+week,65536),1))
                games=summary.total_matches;
            if(games<1) throw new InvalidDataException();

            var heroes=new SortedDictionary<int,Row>();
            foreach(var row in Rows<Row>(download(Api+"hero-stats"+week,1024*1024),1024)) {
                Validate(row);
                if(row.bucket!=0 || row.hero_id<=0 || row.matches>games || heroes.ContainsKey(row.hero_id))
                    throw new InvalidDataException();
                heroes.Add(row.hero_id,row);
            }

            if(!roster.IsSubsetOf(heroes.Keys)) throw new InvalidDataException();
            var details=new StringBuilder();
            var keys=new HashSet<long>();
            foreach(var row in Rows<Row>(download(Api+"hero-build-stats"+week+"&min_matches=1",32*1024*1024),400000)) {
                Validate(row);
                Row hero;
                long key=Key(row.hero_id,(uint)row.hero_build_id);
                if(row.bucket!=0 || row.hero_build_id<=0 || !heroes.TryGetValue(row.hero_id,out hero) || !keys.Add(key))
                    throw new InvalidDataException();
                // All builds contribute to the denominator, including builds outside our shortlist.
                hero.BuildTotal=checked(hero.BuildTotal+row.matches);
                if(row.matches>0 && recommended.Contains(key))
                    details.AppendFormat(Inv,"B\t{0}\t{1}\t{2}\t{3}\n",row.hero_id,row.hero_build_id,row.matches,row.wins);
            }
            int buildLength=details.Length;
            if(buildLength==0) throw new InvalidDataException();

            // Event availability must not gate weekly hero/build updates.
            // Carry forward the last validated item rows with their original end time.
            bool reuse=previousEnd==BrokerEnd && !String.IsNullOrEmpty(previousItems);
            if(!reuse) {
                try {
                    keys.Clear();
                    foreach(var row in Rows<Row>(download(Api+"item-stats"+sales,12*1024*1024),100000)) {
                        Validate(row);
                        // With bucket=hero the hero ID is in bucket, not hero_id.
                        if(row.bucket<=0 || row.item_id==0 || !keys.Add(Key(row.bucket,row.item_id)))
                            throw new InvalidDataException();
                        if(row.matches>0 && roster.Contains(row.bucket) && broker.Contains(row.item_id))
                            details.AppendFormat(Inv,"I\t{0}\t{1}\t{2}\t{3}\n",row.bucket,row.item_id,row.matches,row.wins);
                    }
                    if(details.Length==buildLength) throw new InvalidDataException();
                } catch(Exception) {
                    if(previousEnd<=BrokerStart||previousEnd>brokerEnd||String.IsNullOrEmpty(previousItems))throw;
                    details.Length=buildLength;
                    brokerEnd=previousEnd;
                    reuse=true;
                }
            }
            if(reuse) details.Append(previousItems);

            var result=new StringBuilder();
            result.AppendFormat(Inv,"{0}\t{1}\t{2}\t{3}\n",ranked?"R1":"V1",end,games,brokerEnd);
            foreach(var entry in heroes) {
                Row hero=entry.Value;
                if(hero.matches>0 && roster.Contains(entry.Key))
                    result.AppendFormat(Inv,"H\t{0}\t{1}\t{2}\t{3}\n",entry.Key,hero.matches,hero.wins,hero.BuildTotal);
            }
            return result.Append(details.ToString()).ToString();
        }
    }
}
