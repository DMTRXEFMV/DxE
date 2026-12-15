using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// A delta of consecutive total_token_usage readings, never a sum of context sizes.
// The background index holds counters only. A partial final line is read again on the next pass.
internal static class WeekIndex {
    internal class Source { public string File,Name,Key; public bool? Busy; }
    class Record {public string timestamp; public Payload payload;}
    class Payload {public UsageInfo info;}
    class UsageInfo {public Totals total_token_usage;}
    class Totals {public long? total_tokens;}
    class Counter {
        internal long Offset,Last,Written;
        internal readonly Dictionary<long,long> Hours=new Dictionary<long,long>();
        internal void Add(long time,long total,long cutoff){
            if(total<0)return;
            long delta=total>=Last?total-Last:0;
            Last=total;
            if(time<cutoff||delta<1)return;
            long hour=time/3600;
            long v;Hours.TryGetValue(hour,out v);Hours[hour]=v+delta;
        }
    }
    static readonly object gate=new object();
    static readonly Dictionary<string,Counter> counters=new Dictionary<string,Counter>(StringComparer.OrdinalIgnoreCase);
    static Dictionary<string,long> counts=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
    static long checkedAt,attempt;
    static bool working;
    static int errors;
    static void Parse(Counter c,byte[] line,int len,long cutoff,JavaScriptSerializer js){
        if(len<80||line[0]!=123)return;
        var prefix=Encoding.UTF8.GetString(line,0,Math.Min(256,len));
        if(!prefix.Contains(@"""type"":""event_msg"",""payload"":{""type"":""token_count"""))return;
        try{
            var json=Encoding.UTF8.GetString(line,0,len);
            var rec=js.Deserialize<Record>(json);
            if(rec==null||rec.payload==null||rec.payload.info==null)return;
            var t=rec.payload.info.total_token_usage;
            if(t==null||!t.total_tokens.HasValue)return;
            DateTimeOffset at;
            if(DateTimeOffset.TryParse(rec.timestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out at))
                c.Add(at.ToUnixTimeSeconds(),t.total_tokens.Value,cutoff);
        }catch(ArgumentException){}catch(FormatException){}catch(InvalidOperationException){}
    }
    static long Count(string file,long cutoff,byte[] buf,byte[] line,JavaScriptSerializer js){
        Counter c;
        using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan)){
            var stamp=File.GetLastWriteTimeUtc(file).Ticks;
            if(!counters.TryGetValue(file,out c)||c.Offset>f.Length||(c.Offset==f.Length&&c.Written!=stamp))
                counters[file]=c=new Counter();
            foreach(long h in c.Hours.Keys.Where(h=>h<cutoff/3600).ToArray())c.Hours.Remove(h);
            long length=f.Length;
            f.Position=c.Offset;int size=0;
            while(f.Position<length){
                int n=f.Read(buf,0,(int)Math.Min(buf.Length,length-f.Position));
                if(n<=0)break;
                int start=0;
                while(start<n){
                    int end=Array.IndexOf(buf,(byte)10,start,n-start);
                    int take=(end<0?n:end)-start;
                    if(size>=0&&size+take<=line.Length){Buffer.BlockCopy(buf,start,line,size,take);size+=take;}else size=-1;
                    if(end<0)break;
                    if(size>0)Parse(c,line,size,cutoff,js);
                    c.Offset=f.Position-n+end+1;
                    size=0;start=end+1;
                }
            }
            c.Written=stamp;return c.Hours.Values.Sum();
        }
    }
    internal static Dictionary<string,long> Compute(string[] paths,long now,out int failures){
        var result=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        var js=new JavaScriptSerializer();
        byte[] buf=new byte[256*1024],line=new byte[16384];
        failures=0;
        long cutoff=(now/3600-167)*3600;
        foreach(var file in paths)try{
            if(!File.Exists(file))continue;
            var value=Count(file,cutoff,buf,line,js);
            if(value>0)result[file]=value;
        }catch(IOException){failures++;}catch(UnauthorizedAccessException){failures++;}
        foreach(var k in counters.Keys.Except(paths,StringComparer.OrdinalIgnoreCase).ToArray())counters.Remove(k);
        return result;
    }
    internal static string Read(Source[] sources){
        lock(gate){
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(!working&&(now-attempt>=30||now<attempt)){
                working=true;attempt=now;string[] paths=sources.Select(x=>x.File).ToArray();
                ThreadPool.QueueUserWorkItem(_=>{
                    try{
                        int failed;
                        var next=Compute(paths,now,out failed);
                        lock(gate){counts=next;errors=failed;checkedAt=DateTimeOffset.UtcNow.ToUnixTimeSeconds();}
                    }catch{lock(gate){errors=1;}}
                    finally{lock(gate){working=false;}}
                });
            }
            var rows=sources.Where(x=>counts.ContainsKey(x.File)).Select(x=>new{key=x.Key,name=x.Name,busy=x.Busy,tokens=counts[x.File]}).OrderByDescending(x=>x.tokens).ToArray();
            return new JavaScriptSerializer().Serialize(new{rows=rows.Take(100).ToArray(),total=rows.Sum(x=>x.tokens),count=rows.Length,
                at=checkedAt,loading=working,errors=errors,from=(now/3600-167)*3600});
        }
    }
}
