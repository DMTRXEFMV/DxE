using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Globalization;

// No credentials, account IDs, paths, prompts or raw log entries leave this class.
static class CodexStats {
    const int TailSize=512*1024;
    static readonly object gate=new object();
    static DateTime next=DateTime.MinValue;
    static string cache="null";
    static string[] files=new string[0];
    static DateTime discovery=DateTime.MinValue;
    class Envelope { public string timestamp; public string type; public Event payload; }
    class Event { public string type; public Info info; public Limits rate_limits; }
    class Info { public Usage last_token_usage; public long? model_context_window; }
    class Usage { public long? total_tokens; }
    class Limits {public string limit_id; public Window primary; public Window secondary;}
    class Window {public double? used_percent;public int? window_minutes;public long? resets_at;}
    static object SafeWindow(Window w) {
        if(w==null||w.used_percent==null||w.window_minutes==null||w.window_minutes<=0)return null;
        return new{used=Math.Min(100,Math.Max(0,w.used_percent.Value)),minutes=w.window_minutes,reset=w.resets_at};
    }
    static string[] FindFiles(string folder){
        if(!Directory.Exists(folder))return new string[0];
        // LastWriteTime may lag while Codex keeps the file open. Consider both date and write time.
        var list=new List<FileInfo>();
        foreach(var year in Directory.GetDirectories(folder).OrderByDescending(x=>x).Take(2)){
            foreach(var month in Directory.GetDirectories(year).OrderByDescending(x=>x)){
                foreach(var day in Directory.GetDirectories(month).OrderByDescending(x=>x)){
                    list.AddRange(new DirectoryInfo(day).GetFiles("rollout-*.jsonl"));
                    if(list.Count>=20)break;
                }
                if(list.Count>=20)break;
            }
            if(list.Count>=20)break;
        }
        return list.OrderByDescending(f=>f.LastWriteTimeUtc).Take(6).Concat(list.OrderByDescending(f=>f.Name).Take(4)).Select(f=>f.FullName).Distinct().ToArray();
    }
    static readonly Regex Token=new Regex(@"^\{.{0,180}""type"":""event_msg"",""payload"":\{""type"":""token_count""",RegexOptions.CultureInvariant);
    internal static string Parse(IEnumerable<string> paths){
        var js=new JavaScriptSerializer();long latest=0,limitTime=0;Info info=null;Limits limits=null;
        foreach(string path in paths)try{
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                f.Position=Math.Max(0,f.Length-TailSize);
                byte[] buf=new byte[(int)Math.Min(TailSize,f.Length-f.Position)];
                int n=0,chunk;while(n<buf.Length&&(chunk=f.Read(buf,n,buf.Length-n))>0)n+=chunk;int end=n;
                for(int i=n-1;i>=-1;i--){
                    if(i>=0&&buf[i]!=10)continue;
                    int len=end-i-1;end=i;
                    if(len<70||len>16384||buf[i+1]!=123)continue;
                    string header=Encoding.UTF8.GetString(buf,i+1,Math.Min(256,len));
                    if(!Token.IsMatch(header))continue;
                    Envelope rec;
                    try{rec=js.Deserialize<Envelope>(Encoding.UTF8.GetString(buf,i+1,len));}catch{continue;}
                    DateTimeOffset when;
                    if(rec==null||rec.payload==null||rec.type!="event_msg"||rec.payload.type!="token_count"||
                        !DateTimeOffset.TryParse(rec.timestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out when))continue;
                    long ts=when.ToUnixTimeSeconds();
                    var x=rec.payload.info;var r=rec.payload.rate_limits;
                    if(r!=null&&(r.limit_id=="codex"||String.IsNullOrEmpty(r.limit_id))&&ts>limitTime&&(r.primary!=null||r.secondary!=null)){
                        limits=r;limitTime=ts;
                    }
                    if(ts>latest&&x!=null&&x.last_token_usage!=null&&x.last_token_usage.total_tokens>=0&&x.model_context_window>0){info=x;latest=ts;}
                    if(ts<=latest&&ts<=limitTime)break;
                }
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        if(info==null&&limits==null)return "null";
        return js.Serialize(new{time=latest,used=info==null?null:info.last_token_usage.total_tokens,capacity=info==null?null:info.model_context_window,
            limitsAt=limitTime,first=limits==null?null:SafeWindow(limits.primary),second=limits==null?null:SafeWindow(limits.secondary)});
    }
    static string SessionDirectory(){
        string home=Environment.GetEnvironmentVariable("CODEX_HOME");
        return Path.Combine(String.IsNullOrEmpty(home)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex"):home,"sessions");
    }
    static string selected;
    public static string Latest(){
        try{return FindFiles(SessionDirectory()).OrderByDescending(p=>File.GetLastWriteTimeUtc(p)).FirstOrDefault();}catch{return null;}
    }
    public static string[] Sessions(){try{return FindFiles(SessionDirectory());}catch{return new string[0];}}
    public static string Read(string pinned=null){
        lock(gate){
            if(selected!=pinned){selected=pinned;next=discovery=DateTime.MinValue;}
            if(DateTime.UtcNow<next)return cache;
            next=DateTime.UtcNow.AddSeconds(5);
            try{
                if(DateTime.UtcNow>=discovery){
                    string dir=SessionDirectory();
                    if(String.IsNullOrEmpty(pinned))files=FindFiles(dir);
                    else if(Path.GetFullPath(pinned).StartsWith(Path.GetFullPath(dir)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)
                         &&Path.GetFileName(pinned).StartsWith("rollout-")&&pinned.EndsWith(".jsonl"))files=new[]{pinned};
                    else files=new string[0];
                    discovery=DateTime.UtcNow.AddSeconds(20);
                }
                cache=Parse(files);
            }catch{cache="null";}
            return cache;
        }
    }
}
