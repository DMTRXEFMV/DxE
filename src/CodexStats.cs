using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Globalization;

// The device gets only numeric readings, ephemeral keys and explicitly chosen labels.
static class CodexStats {
    const int TailSize=512*1024;
    const int RecentMinutes=60;
    static readonly object gate=new object();
    static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
    static readonly Dictionary<string,Sample> samples=new Dictionary<string,Sample>(Paths);
    static DateTime next=DateTime.MinValue;
    static string cache="null";
    static DeckConfig selected;
    static string[] previous=new string[0];

    class Envelope { public string timestamp; public string type; public Event payload; }
    class Event { public string type; public Info info; public Limits rate_limits; }
    class Info { public Usage last_token_usage; public long? model_context_window; }
    class Usage { public long? total_tokens; }
    class Limits {public string limit_id; public Window primary; public Window secondary;}
    class Window {public double? used_percent;public int? window_minutes;public long? resets_at;}
    class Sample {
        public string Key=Guid.NewGuid().ToString("N").Substring(0,12);
        public string Path;
        public long Length, Modified, ContextMs, LimitMs;
        public bool Worker;
        public long? Used, Capacity;
        public object First, Second;
    }
    static object SafeWindow(Window w) {
        if(w==null||w.used_percent==null||w.window_minutes==null||w.window_minutes<=0)return null;
        return new{used=Math.Min(100,Math.Max(0,w.used_percent.Value)),minutes=w.window_minutes,reset=w.resets_at};
    }
    static string SessionDirectory(){
        string home=Environment.GetEnvironmentVariable("CODEX_HOME");
        return Path.GetFullPath(Path.Combine(String.IsNullOrEmpty(home)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex"):home,"sessions"));
    }
    static readonly Regex LocalLog=new Regex(@"^\d{4}\\\d{2}\\\d{2}\\rollout-[\w.-]+\.jsonl$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool Allowed(string path){
        if(String.IsNullOrWhiteSpace(path))return false;
        try{
            string root=SessionDirectory()+Path.DirectorySeparatorChar;
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase)||!LocalLog.IsMatch(path.Substring(root.Length))||
               !Paths.Equals(Path.GetFullPath(path),path))return false;
            for(string p=path;p.Length>=root.Length;p=Path.GetDirectoryName(p))
                if((File.Exists(p)||Directory.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false;
            return true;
        }catch{return false;}
    }
    static IEnumerable<DirectoryInfo> Dates(DirectoryInfo dir,int digits){
        return dir.EnumerateDirectories().Where(x=>x.Name.Length==digits&&x.Name.All(Char.IsDigit)&&(x.Attributes&FileAttributes.ReparsePoint)==0);
    }
    static IEnumerable<FileInfo> Discover(){
        var root=new DirectoryInfo(SessionDirectory());
        if(!root.Exists)yield break;
        // A task can resume in a directory created several months ago.
        foreach(var year in Dates(root,4))
        foreach(var month in Dates(year,2))
        foreach(var day in Dates(month,2))
        foreach(var f in day.EnumerateFiles("rollout-*.jsonl"))
            if((f.Attributes&FileAttributes.ReparsePoint)==0)yield return f;
    }
    static readonly Regex Token=new Regex(@"^\{.{0,180}""type"":""event_msg"",""payload"":\{""type"":""token_count""",RegexOptions.CultureInvariant);
    static readonly Regex WorkerSource=new Regex(@"""source""\s*:\s*\{\s*""subagent""\s*:",RegexOptions.CultureInvariant);
    static Sample Scan(string path,JavaScriptSerializer js,Sample old){
        var m=new Sample{Path=path};
        if(old!=null)m.Key=old.Key;
        try{
            var file=new FileInfo(path);
            if(!file.Exists)return m;
            m.Modified=file.LastWriteTimeUtc.Ticks;
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                m.Length=f.Length;
                if(old!=null&&m.Modified==old.Modified&&m.Length==old.Length)return old;
                byte[] header=new byte[4096];
                int head=f.Read(header,0,header.Length);
                int newline=Array.IndexOf(header,(byte)10,0,head);
                string meta=Encoding.UTF8.GetString(header,0,newline<0?head:newline);
                if(meta.Contains(@"""type"":""session_meta""")&&WorkerSource.IsMatch(meta)){
                    m.Worker=true;return m;
                }
                f.Position=Math.Max(0,m.Length-TailSize);
                byte[] buf=new byte[(int)(m.Length-f.Position)];
                int n=0,chunk;while(n<buf.Length&&(chunk=f.Read(buf,n,buf.Length-n))>0)n+=chunk;int end=n;
                for(int i=n-1;i>=-1;i--){
                    if(i>=0&&buf[i]!=10)continue;
                    int len=end-i-1;end=i;
                    if(len<70||len>16384||buf[i+1]!=123)continue;
                    if(!Token.IsMatch(Encoding.UTF8.GetString(buf,i+1,Math.Min(256,len))))continue;
                    Envelope rec;
                    try{rec=js.Deserialize<Envelope>(Encoding.UTF8.GetString(buf,i+1,len));}catch{continue;}
                    DateTimeOffset when;
                    if(rec==null||rec.payload==null||rec.type!="event_msg"||rec.payload.type!="token_count"||
                        !DateTimeOffset.TryParse(rec.timestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out when))continue;
                    long ts=when.ToUnixTimeMilliseconds();
                    var x=rec.payload.info;var r=rec.payload.rate_limits;
                    if(r!=null&&(r.limit_id=="codex"||String.IsNullOrEmpty(r.limit_id))&&ts>m.LimitMs){
                        object a=SafeWindow(r.primary),b=SafeWindow(r.secondary);
                        if(a!=null||b!=null){m.First=a;m.Second=b;m.LimitMs=ts;}
                    }
                    if(ts>m.ContextMs&&x!=null&&x.last_token_usage!=null&&x.last_token_usage.total_tokens>=0&&x.model_context_window>0){
                        m.Used=x.last_token_usage.total_tokens;m.Capacity=x.model_context_window;m.ContextMs=ts;
                    }
                    if(m.ContextMs>0&&m.LimitMs>0)break;
                }
                // A large tool response or an incomplete write can push a reading outside the tail.
                if(old!=null&&m.Length>old.Length&&m.Length>TailSize){
                    if(m.ContextMs==0){m.ContextMs=old.ContextMs;m.Used=old.Used;m.Capacity=old.Capacity;}
                    if(m.LimitMs==0){m.LimitMs=old.LimitMs;m.First=old.First;m.Second=old.Second;}
                }
            }
        }catch(IOException){m.Modified=-1;}catch(UnauthorizedAccessException){m.Modified=-1;}
        return m;
    }
    static string Started(string path){
        string name=Path.GetFileNameWithoutExtension(path);
        DateTime dt;
        return name.Length>=27&&DateTime.TryParseExact(name.Substring(8,19),"yyyy-MM-dd'T'HH-mm-ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out dt)
            ?dt.ToString("dd.MM · HH:mm"): "Сессия";
    }
    static object Card(Sample m,CodexPin pin){
        return new{key=m.Key,pinned=pin!=null,name=pin!=null&&!String.IsNullOrWhiteSpace(pin.Label)?pin.Label:Started(m.Path),
            time=m.ContextMs/1000,used=m.Used,capacity=m.Capacity};
    }
    static string Compose(IEnumerable<Sample> readings,DeckConfig config,long now,ref string[] order){
        var all=readings.Where(m=>!m.Worker).OrderByDescending(m=>m.ContextMs).ThenBy(m=>m.Path,Paths).ToList();
        var limits=all.Where(m=>m.LimitMs>0).OrderByDescending(m=>m.LimitMs).FirstOrDefault();
        var cards=new List<object>();
        var pinned=new HashSet<string>(Paths);
        foreach(var pin in config.Pins.Where(p=>p!=null)){
            if(!pinned.Add(pin.File))continue;
            var m=all.FirstOrDefault(x=>Paths.Equals(x.Path,pin.File))??new Sample{Path=pin.File};
            cards.Add(Card(m,pin));
        }
        var active=all.Where(m=>m.ContextMs>0&&!pinned.Contains(m.Path)).ToList();
        var recent=active.Where(m=>m.ContextMs/1000>=now-RecentMinutes*60).Take(config.FillRecent?4-cards.Count:0).ToList();
        if(config.FillRecent&&recent.Count==0&&cards.Count==0&&active.Count>0)recent.Add(active[0]);
        // Keep auto cards stable while their timestamps change. Expanded views follow a key, never a row number.
        var prior=order;
        recent=recent.OrderBy(m=>{int i=Array.IndexOf(prior,m.Key);return i<0?4:i;}).ToList();
        order=recent.Select(m=>m.Key).ToArray();
        cards.AddRange(recent.Select(m=>Card(m,null)));
        return new JavaScriptSerializer().Serialize(new{tasks=cards,auto=config.FillRecent,limitsAt=limits==null?0:limits.LimitMs/1000,
            first=limits==null?null:limits.First,second=limits==null?null:limits.Second});
    }
    static void Update(DeckConfig cfg){
        var js=new JavaScriptSerializer();
        var files=Discover().OrderByDescending(f=>f.LastWriteTimeUtc).ToArray();
        var paths=files.Take(24).Concat(files.OrderByDescending(f=>f.Name).Take(6)).Select(f=>f.FullName)
            .Concat(cfg.Pins.Where(p=>p!=null&&Allowed(p.File)).Select(p=>p.File)).Distinct(Paths).ToArray();
        foreach(string path in samples.Keys.Except(paths,Paths).ToArray())samples.Remove(path);
        foreach(string path in paths){
            Sample old;samples.TryGetValue(path,out old);
            samples[path]=Scan(path,js,old);
        }
        cache=Compose(samples.Values,cfg,DateTimeOffset.UtcNow.ToUnixTimeSeconds(),ref previous);
        selected=cfg;next=DateTime.UtcNow.AddSeconds(5);
    }
    public static string Read(DeckConfig cfg){
        lock(gate){
            try{
                if(cfg!=selected||DateTime.UtcNow>=next)Update(cfg);
                return cache;
            }catch{return "null";}
        }
    }
    // Local picker only. Never copy titles from the index into the profile or the device response.
    class IndexRow {public string id;public string thread_name;}
    static Dictionary<string,string> Titles(){
        var titles=new Dictionary<string,string>(Paths);
        try{
            var file=Path.Combine(Path.GetDirectoryName(SessionDirectory()),"session_index.jsonl");
            var js=new JavaScriptSerializer();
            using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                f.Position=Math.Max(0,f.Length-TailSize);
                using(var reader=new StreamReader(f)){
                    string line;
                    while((line=reader.ReadLine())!=null)try{
                        if(line.Length>4096)continue;
                        var row=js.Deserialize<IndexRow>(line);
                        if(row!=null&&row.id!=null&&!String.IsNullOrWhiteSpace(row.thread_name))
                            titles[row.id]=String.Concat(row.thread_name.Where(c=>!Char.IsControl(c)).Take(70));
                    }catch(ArgumentException){}catch(InvalidOperationException){}
                }
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return titles;
    }
    public static KeyValuePair<string,string>[] Sessions(DeckConfig cfg){
        lock(gate){
            try{
                Update(cfg);
                var titles=Titles();
                return samples.Values.Where(m=>!m.Worker&&m.Modified>0).OrderByDescending(m=>m.ContextMs).Select(m=>{
                    string name=Path.GetFileNameWithoutExtension(m.Path),title;
                    string id=name.Substring(Math.Max(0,name.Length-36));
                    string changed=m.ContextMs==0?"—":DateTimeOffset.FromUnixTimeMilliseconds(m.ContextMs).LocalDateTime.ToString("HH:mm:ss");
                    if(!titles.TryGetValue(id,out title))title=name.Substring(Math.Max(0,name.Length-6));
                    return new KeyValuePair<string,string>(m.Path,changed+"   /   "+Started(m.Path)+"   "+title);
                }).ToArray();
            }catch{return new KeyValuePair<string,string>[0];}
        }
    }
}
