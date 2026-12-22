using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Globalization;

// The device gets only numeric readings, ephemeral keys and labels according to the local privacy setting.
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
    class Reading {public double used;public int minutes;public long? reset;}
    class Sample {
        public string Key=Guid.NewGuid().ToString("N").Substring(0,12);
        public string Path;
        public long Length, Modified, ContextMs, LimitMs;
        public bool Worker,Compressed,Unread,LocalThread;
        public bool? Turn;
        public long TurnAt,Updated,TurnCursor;
        public string Phase;
        public long Activity {get{return Math.Max(Updated,Math.Max(ContextMs,TurnAt*1000));}}
        public string Id,Title,Section;
        public long? Used, Capacity;
        public Reading First, Second;
    }
    static Reading SafeWindow(Window w) {
        if(w==null||w.used_percent==null||w.window_minutes==null||w.window_minutes<=0)return null;
        return new Reading{used=Math.Min(100,Math.Max(0,w.used_percent.Value)),minutes=w.window_minutes.Value,reset=w.resets_at};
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
        foreach(var f in day.EnumerateFiles("rollout-*.jsonl*"))
            if((f.Attributes&FileAttributes.ReparsePoint)==0&&(f.Name.EndsWith(".jsonl")||f.Name.EndsWith(".jsonl.zst")))yield return f;
    }
    static readonly Regex Token=new Regex(@"^\{.{0,180}""type"":""event_msg"",""payload"":\{""type"":""token_count""",RegexOptions.CultureInvariant);
    static readonly Regex WorkerSource=new Regex(@"""source""\s*:\s*\{\s*""subagent""\s*:",RegexOptions.CultureInvariant);
    static readonly Regex MetaId=new Regex(@"""payload""\s*:\s*\{\s*""id""\s*:\s*""([a-f0-9-]{36})""",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    static readonly Regex StateEvent=new Regex(@"^\{""timestamp"":""([^""]+)"",.{0,135}""type"":""event_msg"",""payload"":\{""type"":""(task_started|task_complete|turn_aborted|task_cancelled|task_failed|turn_failed)""",RegexOptions.CultureInvariant);
    // Only explicit request/reply markers count as a question. Silence is never a signal.
    static readonly Regex Question=new Regex(@"^\{""timestamp"":""([^""]+)"",.{0,100}""type"":""response_item"",""payload"":\{""type"":""(?:function_call"",[^{}]{0,160}""name"":""request_user_input_async""|message"",[^{}]{0,120}""role"":""user"",""content"":\[\{""type"":""input_text"",""text"":""<send_user_message_question_reply>)");
    // Only search the appended bytes after the initial pass. Keep the unsearched prefix
    // when a long-running turn starts beyond the recent window, even across a live append.
    const long TurnWindow=32L*1024*1024;
    static void FindTurn(FileStream f,Sample m,Sample old){
        bool append=old!=null&&old.Modified>0&&old.Length<m.Length;
        long from=append?Math.Max(0,old.Length-512):0;
        long stop=Math.Max(from,m.Length-TurnWindow);
        ScanTurn(f,m,m.Length,stop);
        if(append&&stop==from&&m.Turn==null){
            m.Turn=old.Turn;m.TurnAt=old.TurnAt;m.Phase=old.Phase;m.TurnCursor=old.TurnCursor;
        }
    }
    // Bound the extra I/O for all sessions together. A marker is authoritative only
    // after scanning all newer records. A recent token count alone cannot imply "running".
    static void ResumeTurns(){
        long budget=128L*1024*1024;
        foreach(var m in samples.Values.Where(s=>!s.Worker&&s.Turn==null&&s.TurnCursor>0)
                .OrderByDescending(s=>s.Activity).ThenByDescending(s=>s.Modified)){
            if(budget<=0)break;
            try{
                using(var f=new FileStream(m.Path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    if(f.Length<m.Length)continue;
                    long pos=m.TurnCursor,stop=Math.Max(0,pos-budget);
                    budget-=pos-stop;
                    ScanTurn(f,m,pos,stop);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    // Seek backwards to a lifecycle event, including past large tool outputs.
    static void ScanTurn(FileStream f,Sample m,long pos,long stop){
        byte[] block=new byte[(int)Math.Min(131072+512,m.Length)];
        while(pos>stop){
            long start=Math.Max(stop,pos-131072);
            f.Position=start;
            int n=0,chunk,max=(int)Math.Min(m.Length-start,pos-start+512);
            while(n<max&&(chunk=f.Read(block,n,max-n))>0)n+=chunk;
            for(int i=Math.Min(n,(int)(pos-start))-1;i>=0;i--){
                if(block[i]!=123||i>0&&block[i-1]!=10)continue;
                var prefix=Encoding.UTF8.GetString(block,i,Math.Min(480,n-i));
                var hit=StateEvent.Match(prefix);
                if(!hit.Success)hit=Question.Match(prefix);
                if(!hit.Success)continue;
                DateTimeOffset when;
                if(!DateTimeOffset.TryParse(hit.Groups[1].Value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out when))continue;
                string kind=hit.Groups.Count>2?hit.Groups[2].Value:"";
                m.Phase=kind==""?(prefix.Contains("<send_user_message_question_reply>")?"run":"ask"):
                    kind=="task_started"?"run":kind=="task_complete"?"done":kind.EndsWith("failed")?"err":"stop";
                m.Turn=m.Phase=="run"||m.Phase=="ask";m.TurnAt=when.ToUnixTimeSeconds();m.TurnCursor=0;return;
            }
            pos=start;
        }
        m.TurnCursor=stop;
    }
    static bool? Busy(Sample m){
        if(m.Phase=="ask")return false;
        if(m.Turn!=true)return m.Turn;
        long last=Math.Max(m.ContextMs/1000,m.TurnAt);
        return DateTimeOffset.UtcNow.ToUnixTimeSeconds()-last<1800?(bool?)true:null;
    }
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
                var id=MetaId.Match(meta);
                m.Id=id.Success?id.Groups[1].Value:CodexCatalog.FileId(path);
                FindTurn(f,m,old);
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
                        Reading a=SafeWindow(r.primary),b=SafeWindow(r.secondary);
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
    static string Label(Sample m,CodexPin pin,bool names){
        if(pin!=null&&!String.IsNullOrWhiteSpace(pin.Label))return pin.Label;
        return names&&!String.IsNullOrWhiteSpace(m.Title)?m.Title:Started(m.Path);
    }
    // Find the last shared quota reading before local midnight even in a resumed chat.
    // Probe the timestamp prefix of JSONL records, then scan complete token events backwards.
    static readonly Regex Stamp=new Regex(@"^\{""timestamp"":""([^""]+)""",RegexOptions.CultureInvariant);
    static int ReadBlock(FileStream f,long start,byte[] buf,int wanted){
        f.Position=start;int n=0,r;
        while(n<wanted&&(r=f.Read(buf,n,wanted-n))>0)n+=r;
        return n;
    }
    internal static long BeforeDay(string path,long day,long reset,long best,out double used){
        used=0;
        using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            const int chunk=131072,extra=16384;
            byte[] buf=new byte[chunk+extra];
            long low=0,high=f.Length;
            // Keep a conservative upper bound when a tool output spans the entire block.
            while(high-low>chunk*4){
                long mid=low+(high-low)/2;
                int n=ReadBlock(f,mid,buf,chunk);
                int i=Array.IndexOf(buf,(byte)10,0,n)+1;
                if(i==0||n-i<48)break;
                var hit=Stamp.Match(Encoding.UTF8.GetString(buf,i,48));
                DateTimeOffset when;
                if(!hit.Success||!DateTimeOffset.TryParse(hit.Groups[1].Value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out when))break;
                if(when.ToUnixTimeSeconds()>=day)high=mid+i;
                else low=mid+i;
            }
            var js=new JavaScriptSerializer();
            for(long pos=high;pos>0;){
                long start=Math.Max(0,pos-chunk);
                int n=ReadBlock(f,start,buf,(int)Math.Min(buf.Length,f.Length-start));
                for(int i=Math.Min(n,(int)(pos-start))-1;i>=0;i--){
                    if(buf[i]!=123||i>0&&buf[i-1]!=10)continue;
                    int end=Array.IndexOf(buf,(byte)10,i,Math.Min(extra,n-i));
                    if(end<0||end-i<70||!Token.IsMatch(Encoding.UTF8.GetString(buf,i,Math.Min(256,end-i))))continue;
                    Envelope rec;
                    try{rec=js.Deserialize<Envelope>(Encoding.UTF8.GetString(buf,i,end-i));}catch{continue;}
                    var r=rec==null||rec.payload==null?null:rec.payload.rate_limits;
                    DateTimeOffset when;
                    if(r==null||(!String.IsNullOrEmpty(r.limit_id)&&r.limit_id!="codex")||
                       !DateTimeOffset.TryParse(rec.timestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out when))continue;
                    long at=when.ToUnixTimeMilliseconds();
                    if(at>=day*1000)continue;
                    if(at<=best||at<(reset-604800)*1000)return 0;
                    var week=new[]{SafeWindow(r.primary),SafeWindow(r.secondary)}.FirstOrDefault(w=>w!=null&&w.minutes==10080&&w.reset==reset);
                    if(week!=null){used=week.used;return at;}
                }
                pos=start;
            }
        }
        return 0;
    }
    class Opening {
        internal long Day,Reset,At;
        internal string Home;
        internal double? Value;
        internal bool Scanning;
        internal DateTime Retry;
    }
    static Opening opening;
    static double? OpeningValue(List<Sample> all,long day,long reset){
        if(reset-604800>=day)return 0;
        string home=SessionDirectory();
        if(opening==null||opening.Day!=day||opening.Reset!=reset||!Paths.Equals(opening.Home,home))
            opening=new Opening{Day=day,Reset=reset,Home=home};
        var snapshot=opening;
        foreach(var m in all.Where(m=>m.LimitMs>snapshot.At&&m.LimitMs<day*1000)){
            var prior=new[]{m.First,m.Second}.FirstOrDefault(w=>w!=null&&w.minutes==10080&&w.reset==reset);
            if(prior!=null&&m.LimitMs>=(reset-604800)*1000){snapshot.Value=prior.used;snapshot.At=m.LimitMs;}
        }
        if(!snapshot.Scanning&&DateTime.UtcNow>=snapshot.Retry){
            var files=all.Where(m=>!m.Compressed&&m.Modified>=DateTimeOffset.FromUnixTimeSeconds(day).UtcDateTime.Ticks&&
                (m.LimitMs==0||m.LimitMs>=day*1000)).Select(m=>m.Path).ToArray();
            long best=snapshot.At;
            snapshot.Scanning=true;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate{
                double? value=null;bool failed=false;
                foreach(string file in files)try{
                    double used;
                    long at=BeforeDay(file,day,reset,best,out used);
                    if(at>best){best=at;value=used;}
                }catch(Exception){failed=true;}
                lock(gate){
                    if(best>snapshot.At){snapshot.Value=value;snapshot.At=best;}
                    snapshot.Retry=failed?DateTime.UtcNow.AddMinutes(5):DateTime.MaxValue;
                    snapshot.Scanning=false;
                    if(snapshot==opening)next=DateTime.MinValue;
                }
            });
        }
        return snapshot.Scanning?null:snapshot.Value;
    }
    static readonly Dictionary<string,string> visible=new Dictionary<string,string>();
    internal static string FavoriteKey(DeckConfig cfg){
        lock(gate){
            if(Read(cfg)=="null")return null;
            string favorite=cfg.Bindings[cfg.Active].Favorite;
            return String.IsNullOrEmpty(favorite)?null:visible.FirstOrDefault(e=>Paths.Equals(e.Value,favorite)).Key;
        }
    }
    internal static string LocalThread(string key,DeckConfig cfg){
        lock(gate){
            string id;
            if(cfg!=selected||key==null||key.Length!=12||!visible.TryGetValue(key,out id))return null;
            if(Read(cfg)=="null")return null;
            string current;
            return visible.TryGetValue(key,out current)&&current==id?id:null;
        }
    }
    static readonly Dictionary<string,string> editable=new Dictionary<string,string>();
    static object Card(Sample m,CodexPin pin,DeckConfig cfg){
        var opt=cfg.Tracker.FirstOrDefault(x=>Paths.Equals(x.File,m.Path));
        bool? busy=Busy(m);
        string phase=busy==null?"none":m.Phase;
        if(m.LocalThread)editable[m.Key]=m.Path;
        if(m.LocalThread)visible[m.Key]=m.Id;
        return new{key=m.Key,links=m.LocalThread?cfg.Desk.Links(m.Id,cfg.Profiles[cfg.Active]):new int[0],favorite=m.LocalThread&&!String.IsNullOrEmpty(m.Id)&&Paths.Equals(cfg.Bindings[cfg.Active].Favorite,m.Id),pinned=pin!=null,name=Label(m,pin??opt,cfg.ShowTitles),busy=busy,
            phase=phase,since=phase=="run"||phase=="ask"?m.TurnAt:0,at=m.Activity/1000,muted=opt!=null&&opt.Muted,alias=(pin??opt)==null?null:(pin??opt).Label,
            mark=opt==null?0:opt.Mark,position=opt==null?0:opt.Position,alarm=opt==null?0:opt.RemindAt,signal=opt==null?0:opt.Signal,
            watching=opt!=null&&Workday.Watching(m.Key,opt.WatchFrom),
            slot=pin==null?-1:Array.IndexOf(cfg.Pins,pin),compressed=m.Compressed,unread=m.Unread&&m.Turn!=true,canOpen=m.LocalThread,
            time=m.ContextMs/1000,used=m.Used,capacity=m.Capacity};
    }
    static string Compose(IEnumerable<Sample> readings,DeckConfig config,long now,ref string[] order){
        var all=readings.Where(m=>!m.Worker).OrderByDescending(m=>m.ContextMs).ThenBy(m=>m.Path,Paths).ToList();
        var limits=all.Where(m=>m.LimitMs>0).OrderByDescending(m=>m.LimitMs).FirstOrDefault();
        var week=limits==null?null:new[]{limits.First,limits.Second}.FirstOrDefault(w=>w!=null&&w.minutes==10080);
        WorkSchedule.Day pace=null;object forecast=null;
        if(week!=null&&week.reset.HasValue&&config.Schedule.Enabled){
            var zone=TimeZoneInfo.Local;
            long ts=limits.LimitMs/1000,end=week.reset.Value;
            pace=config.Schedule.Measure(now,ts,end,week.used,null,zone);
            if(pace!=null&&pace.measuredToday&&!pace.spent.HasValue){
                var baseline=OpeningValue(all,WorkSchedule.Midnight(now,zone),end);
                pace=config.Schedule.Measure(now,ts,end,week.used,baseline,zone);
            }
            forecast=DailyStats.Forecast(config.Schedule,now,ts,end,week.used,pace);
        }
        visible.Clear();editable.Clear();
        var binding=config.Bindings[config.Active];
        if(!String.IsNullOrEmpty(binding.Favorite)){
            var favorite=all.FirstOrDefault(m=>m.LocalThread&&Paths.Equals(m.Id,binding.Favorite)&&!config.Tracker.Any(o=>o.Hidden&&Paths.Equals(o.File,m.Path)));
            if(favorite!=null)visible[favorite.Key]=favorite.Id;
        }
        var cards=new List<object>();
        var pinned=new HashSet<string>(Paths);
        foreach(var pin in config.Pins.Where(p=>p!=null)){
            if(!pinned.Add(pin.File))continue;
            var m=all.FirstOrDefault(x=>Paths.Equals(x.Path,pin.File))??new Sample{Path=pin.File};
            cards.Add(Card(m,pin,config));
        }
        var active=all.Where(m=>m.ContextMs>0&&!pinned.Contains(m.Path)).ToList();
        var recent=active.Where(m=>m.ContextMs/1000>=now-RecentMinutes*60).Take(config.FillRecent?DeckConfig.Slots-cards.Count:0).ToList();
        if(config.FillRecent&&recent.Count==0&&cards.Count==0&&active.Count>0)recent.Add(active[0]);
        // Keep auto cards stable while their timestamps change. Expanded views follow a key, never a row number.
        var prior=order;
        recent=recent.OrderBy(m=>{int i=Array.IndexOf(prior,m.Key);return i<0?DeckConfig.Slots:i;}).ToList();
        order=recent.Select(m=>m.Key).ToArray();
        cards.AddRange(recent.Select(m=>Card(m,null,config)));
        var hidden=new HashSet<string>(config.Tracker.Where(x=>x.Hidden).Select(x=>x.File),Paths);
        var pool=all.Where(m=>m.LocalThread&&!hidden.Contains(m.Path)).OrderByDescending(m=>m.Activity)
            .GroupBy(m=>m.Id,Paths).Select(g=>g.First()).ToList();
        var keeps=config.Tracker.Where(o=>o.Position>0&&!o.Hidden).OrderBy(o=>o.Position).ToArray();
        var held=new HashSet<string>(keeps.Select(o=>o.File),Paths);
        var observed=pool.Select(m=>{
            var opt=config.Tracker.FirstOrDefault(o=>Paths.Equals(o.File,m.Path));
            var pin=config.Pins.FirstOrDefault(p=>p!=null&&Paths.Equals(p.File,m.Path));
            return new Workday.Row{key=m.Key,name=Label(m,pin??opt,config.ShowTitles),phase=Busy(m)==null?"none":m.Phase,
                at=m.TurnAt,unread=m.Unread&&m.Turn!=true,watch=opt==null?0:opt.WatchFrom,
                reminder=opt==null?0:opt.RemindAt,signal=opt==null?0:opt.Signal,muted=opt!=null&&opt.Muted};
        }).ToArray();
        Workday.Observe(observed,now,week==null?0:limits.LimitMs/1000,week==null?0:week.reset??0,week==null?0:week.used,config.Active);
        var journal=Workday.HistoryKeys();
        foreach(var m in pool)if(journal.Contains(m.Key))visible[m.Key]=m.Id;
        var tracker=pool.Where((m,i)=>i<10||held.Contains(m.Path)||m.Unread&&m.Turn!=true||Busy(m)==true||m.Phase=="ask"||m.Phase=="err")
            .Select(m=>Card(m,config.Pins.FirstOrDefault(p=>p!=null&&Paths.Equals(p.File,m.Path)),config)).ToArray();
        // Keep configured spaces reachable after their chat leaves the recent ten.
        var spaces=pool.Where(m=>config.Desk.HasSpace(m.Id)).Select(m=>Card(m,config.Pins.FirstOrDefault(p=>p!=null&&Paths.Equals(p.File,m.Path)),config)).ToArray();
        return new JavaScriptSerializer().Serialize(new{tasks=cards,tracker=tracker,spaces=spaces,forecast=forecast,hidden=hidden.Count,sound=config.TaskSound,pace=pace,showPace=config.Schedule.Enabled,auto=config.FillRecent,checkedAt=now,limitsAt=limits==null?0:limits.LimitMs/1000,
            first=limits==null?null:limits.First,second=limits==null?null:limits.Second});
    }
    // Do not call Poll here: a background check must never play the chat sound.
    internal static string QuietSignal(DeckConfig cfg){
        if(!cfg.Quiet)return "";
        lock(gate){
            if(Read(cfg)=="null")return "";
            bool unread=false;
            foreach(var m in samples.Values){
                if(!m.LocalThread||m.Worker||cfg.Tracker.Any(o=>Paths.Equals(o.File,m.Path)&&(o.Muted||o.Hidden)))continue;
                if(m.Phase=="ask"&&Busy(m)!=null)return "ask";
                if(m.Unread&&m.Turn!=true)unread=true;
            }
            return unread?"new":"";
        }
    }
    internal static string Glance(DeckConfig cfg){
        if(!cfg.Glance)return "{}";
        lock(gate){
            if(Read(cfg)=="null")return "{}";
            var list=samples.Values.Where(m=>m.LocalThread&&!m.Worker&&!cfg.Tracker.Any(o=>Paths.Equals(o.File,m.Path)&&(o.Muted||o.Hidden)))
                .OrderByDescending(m=>m.Activity).GroupBy(m=>m.Id,Paths).Select(items=>items.First()).ToList();
            return new JavaScriptSerializer().Serialize(new{run=list.Count(m=>Busy(m)==true),ask=list.Count(m=>m.Phase=="ask"&&Busy(m)!=null)});
        }
    }
    static HashSet<string> unreadKeys;
    static DateTime lastPoll;
    internal static string Poll(DeckConfig cfg){
        lock(gate){
            var json=Read(cfg);
            if(json=="null")return json;
            var fresh=new HashSet<string>(samples.Values.Where(m=>m.LocalThread&&!m.Worker&&m.Unread&&m.Turn!=true&&
                !cfg.Tracker.Any(o=>Paths.Equals(o.File,m.Path)&&(o.Muted||o.Hidden||o.Signal!=0))).Select(m=>m.Id),Paths);
            if(cfg.TaskSound&&!FocusSession.Quiet&&!Workday.Silent&&unreadKeys!=null&&DateTime.UtcNow-lastPoll<TimeSpan.FromSeconds(20)&&fresh.Except(unreadKeys).Any())
                try{System.Media.SystemSounds.Asterisk.Play();}catch{}
            unreadKeys=fresh;lastPoll=DateTime.UtcNow;
            return json;
        }
    }
    static void Update(DeckConfig cfg){
        var js=new JavaScriptSerializer();
        var catalog=CodexCatalog.Load(Path.GetDirectoryName(SessionDirectory()));
        var titles=Titles();
        var paths=new HashSet<string>(cfg.Pins.Where(p=>p!=null&&Allowed(p.File)).Select(p=>p.File),Paths);
        foreach(var file in Discover()){
            if(!file.Name.EndsWith(".zst"))paths.Add(file.FullName);
            else{
                string plain=file.FullName.Substring(0,file.FullName.Length-4);
                string id=CodexCatalog.FileId(plain);
                CodexCatalog.Entry archived;
                if(catalog.TryGetValue(id,out archived)&&Paths.Equals(archived.Filename,Path.GetFileName(plain)))paths.Add(plain);
            }
        }
        foreach(string path in samples.Keys.Except(paths,Paths).ToArray())samples.Remove(path);
        foreach(string path in paths){
            Sample old;samples.TryGetValue(path,out old);
            var m=Scan(path,js,old);
            if(m.Id==null)m.Id=CodexCatalog.FileId(path);
            m.Compressed=m.Modified==0&&File.Exists(path+".zst");
            CodexCatalog.Entry entry;
            m.Updated=0;m.LocalThread=m.Unread=false;m.Section=null;
            titles.TryGetValue(m.Id,out m.Title);
            if(catalog.TryGetValue(m.Id,out entry)){
                m.Title=entry.Name??m.Title;m.Section=String.IsNullOrEmpty(entry.Section)?null:entry.Section;
                m.LocalThread=(m.Modified>0||m.Compressed)&&Paths.Equals(entry.Filename,Path.GetFileName(m.Path));
                m.Unread=m.LocalThread&&entry.Unread;
                if(m.LocalThread)m.Updated=entry.Updated;
            }
            samples[path]=m;
        }
        ResumeTurns();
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
    // Keys are scoped to a validated snapshot. Only the host resolves a key to a local journal.
    internal static string Edit(DeckConfig cfg,string key,string action,out DeckConfig result){
        result=null;
        lock(gate){
            if(Read(cfg)=="null")return "missing";
            var copy=DeckConfig.Read(cfg.Json());
            if(action=="restore"){
                foreach(var o in copy.Tracker)o.Hidden=false;
            }else{
                string file;
                if(!editable.TryGetValue(key,out file)||!Allowed(file))return "missing";
                var pin=copy.Pins.FirstOrDefault(p=>p!=null&&Paths.Equals(p.File,file));
                var option=copy.Tracker.FirstOrDefault(o=>Paths.Equals(o.File,file));
                if(option==null){option=new TaskOption{File=file};copy.Tracker.Add(option);}
                if(action=="favorite"){
                    string id;
                    if(!visible.TryGetValue(key,out id)||String.IsNullOrEmpty(id))return "missing";
                    var binding=copy.Bindings[copy.Active];binding.Favorite=id;binding.Hand[0]="favorite";binding.OnlyIn[0]="";
                }else if(action=="hide"){
                    option.Hidden=true;option.Position=0;option.RemindAt=option.WatchFrom=0;
                }else if(Regex.IsMatch(action,"^place[0-3]$")){
                    int place=action[5]-'0';
                    if(place!=0)foreach(var other in copy.Tracker.Where(x=>x.Position==place))other.Position=0;
                    option.Position=place;
                }else if(Regex.IsMatch(action,"^alarm(0|5|15|60)$")){
                    int minutes=int.Parse(action.Substring(5));
                    option.RemindAt=minutes==0?0:DateTimeOffset.UtcNow.ToUnixTimeSeconds()+minutes*60;
                    option.WatchFrom=0;
                }else if(action=="watch"){
                    option.WatchFrom=DateTimeOffset.UtcNow.ToUnixTimeSeconds();option.RemindAt=0;
                }else if(Regex.IsMatch(action,"^signal[0-3]$")){
                    option.Signal=action[6]-'0';if(option.Signal==1)option.Muted=false;
                }
                else if(Regex.IsMatch(action,@"\Amark[0-4]\z"))option.Mark=action[4]-'0';
                else if(action=="mute")option.Muted=!option.Muted;
                else if(action.StartsWith("label-")){
                    string b=action.Substring(6).Replace('-','+').Replace('_','/');
                    try{
                        string label=new UTF8Encoding(false,true).GetString(Convert.FromBase64String(b.PadRight((b.Length+3)/4*4,'='))).Trim();
                        if(label.Length>22||label.Any(Char.IsControl))return "invalid";
                        option.Label=label;if(pin!=null)pin.Label=label;
                    }catch(ArgumentException){return "invalid";}catch(FormatException){return "invalid";}
                }else if(action=="unpin"&&pin!=null){
                    option.Label=pin.Label;copy.Pins[Array.IndexOf(copy.Pins,pin)]=null;
                }else if(pin==null&&(action=="pin"||Regex.IsMatch(action,"^replace[0-5]$"))){
                    int index=Array.IndexOf(copy.Pins,null);
                    if(index<0){
                        if(action=="pin")return "full";
                        index=action[7]-'0';
                    }else if(action!="pin")return "missing";
                    copy.Pins[index]=new CodexPin{File=file,Label=option.Label};
                }else return "missing";
            }
            copy.Tracker.RemoveAll(o=>o.Mark==0&&!o.Muted&&!o.Hidden&&o.Position==0&&o.Signal==0&&o.RemindAt==0&&o.WatchFrom==0&&String.IsNullOrEmpty(o.Label));
            copy.Validate();result=copy;return "ok";
        }
    }
    // Titles never become saved aliases. Output is gated by ShowTitles.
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
                            titles[row.id]=CodexCatalog.Clean(row.thread_name);
                    }catch(ArgumentException){}catch(InvalidOperationException){}
                }
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return titles;
    }
    public class Choice {
        public string File,Title,Section,Start,Measured;
        internal string Thread;
        public bool? Busy;
        public bool Compressed;
        public string Text {get{return (Busy==true?"●  ":"")+Title+"   ·   "+(Compressed?"Сжатый журнал":Measured);}}
    }
    public static Choice[] Choices(DeckConfig cfg){
        lock(gate){
            try{
                Update(cfg);
                return samples.Values.Where(m=>!m.Worker&&(m.Modified>0||m.Compressed)).OrderByDescending(m=>Busy(m)==true).ThenByDescending(m=>m.ContextMs)
                    .ThenByDescending(m=>m.Path).Select(m=>new Choice{
                    Thread=m.LocalThread?m.Id:null,File=m.Path,Title=String.IsNullOrEmpty(m.Title)?Started(m.Path):m.Title,Section=m.Section??"Без раздела",
                    Busy=Busy(m),Start=Started(m.Path),Compressed=m.Compressed,
                    Measured=m.ContextMs==0?"Нет замера":DateTimeOffset.FromUnixTimeMilliseconds(m.ContextMs).LocalDateTime.ToString("dd.MM HH:mm:ss")
                }).ToArray();
            }catch{return new Choice[0];}
        }
    }
    public static KeyValuePair<string,string>[] Sessions(DeckConfig cfg){
        return Choices(cfg).Select(c=>new KeyValuePair<string,string>(c.File,c.Text)).ToArray();
    }
    public static string Analytics(DeckConfig cfg){
        lock(gate){
            if(Read(cfg)=="null")return "null";
            var sources=samples.Values.Where(m=>!m.Worker&&!m.Compressed&&m.Modified>0).Select(m=>
                new WeekIndex.Source{File=m.Path,Name=Label(m,cfg.Pins.FirstOrDefault(p=>p!=null&&Paths.Equals(p.File,m.Path)),cfg.ShowTitles),
                    Key=m.Key,Busy=Busy(m)}).ToArray();
            return WeekIndex.Read(sources);
        }
    }
}
