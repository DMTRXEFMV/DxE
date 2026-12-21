using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

// Local totals only. No chat identifiers, window titles, URLs or content go to disk.
public sealed class DailyTotals {
    public string date;
    public int[] modes=new int[10],tiles=new int[18],hands=new int[4],latency=new int[4],reasons=new int[9],hours=new int[24],buttons=new int[10];
    public int limited,charge=-1,starts,done,errors,parallel,seconds,timed,connected,camera,video,loss,boot,bootSamples,peak,wrong,shots,windows,active,returns;
    public double? spent;
    public long reset,measured;
    public bool Valid(){
        DateTime ignored;
        // 2.14 and older stored the first six tabs. Keep their accumulated time.
        if(modes!=null&&modes.Length==6)Array.Resize(ref modes,10);
        return DateTime.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out ignored)&&
            modes!=null&&modes.Length==10&&tiles!=null&&tiles.Length==18&&hands!=null&&hands.Length==4&&
            latency!=null&&latency.Length==4&&reasons!=null&&reasons.Length==9&&hours!=null&&hours.Length==24&&buttons!=null&&buttons.Length==10;
    }
    static void Add(int[] to,int[] values){for(int i=0;i<to.Length;i++)to[i]+=values[i];}
    public void Include(DailyTotals x){
        Add(modes,x.modes);Add(tiles,x.tiles);Add(hands,x.hands);Add(latency,x.latency);Add(reasons,x.reasons);Add(hours,x.hours);Add(buttons,x.buttons);
        limited+=x.limited;if(x.charge>=0)charge=x.charge;starts+=x.starts;done+=x.done;errors+=x.errors;parallel=Math.Max(parallel,x.parallel);
        seconds+=x.seconds;timed+=x.timed;connected+=x.connected;camera+=x.camera;video+=x.video;loss+=x.loss;
        boot+=x.boot;bootSamples+=x.bootSamples;peak=Math.Max(peak,x.peak);wrong+=x.wrong;shots+=x.shots;
        windows+=x.windows;active+=x.active;returns+=x.returns;
    }
}
internal static class DailyStats {
    static readonly object gate=new object();
    static string path;
    static bool enabled,dirty;
    static DateTime next;
    static readonly List<DailyTotals> days=new List<DailyTotals>();
    internal static string DateKey(DateTime at){return at.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
    internal static void Init(string file,bool collect){
        lock(gate){
            path=file;days.Clear();dirty=false;next=DateTime.MinValue;
            try{
                if(File.Exists(path)&&new FileInfo(path).Length<512000){
                    var data=new JavaScriptSerializer().Deserialize<DailyTotals[]>(File.ReadAllText(file));
                    days.AddRange(data.Where(x=>x!=null&&x.Valid()).GroupBy(x=>x.date).Select(g=>g.Last()));
                }
            }catch{}
            enabled=collect;Trim(DateTime.Today);
        }
    }
    static void Trim(DateTime today){
        var min=DateKey(today.AddDays(-29));var max=DateKey(today);
        if(days.RemoveAll(x=>String.CompareOrdinal(x.date,min)<0||String.CompareOrdinal(x.date,max)>0)>0)dirty=true;
    }
    internal static void Enable(bool value){lock(gate){enabled=value;}}
    // Follow a moved shortcut without persisting an application name or a path.
    internal static void Layout(DeckConfig prior,DeckConfig current){
        if(prior==null||current==null)return;
        var js=new JavaScriptSerializer();
        Func<Tile,string> key=t=>js.Serialize(new{t.Kind,t.Target,t.Steps,t.Tab});
        var old=prior.Profiles.SelectMany(p=>p.Select(key)).ToArray();
        var next=current.Profiles.SelectMany(p=>p.Select(key)).ToArray();
        if(old.SequenceEqual(next))return;
        var order=Enumerable.Repeat(-1,18).ToArray();
        for(int i=0;i<18;i++)if(old[i]==next[i])order[i]=i;
        for(int i=0;i<18;i++){
            if(order[i]!=-1)continue;
            int start=i/9*9;
            for(int j=start;j<start+9;j++)if(old[j]==next[i]&&!order.Contains(j)){order[i]=j;break;}
        }
        lock(gate){
            foreach(var day in days)day.tiles=order.Select(n=>n<0?0:day.tiles[n]).ToArray();
            if(days.Count>0)dirty=true;
        }
    }
    internal static void Clear(){
        lock(gate){
            if(path!=null){File.Delete(path);File.Delete(path+".tmp");}
            days.Clear();dirty=false;
        }
    }
    internal static void Flush(bool force){
        lock(gate){
            if(!dirty||path==null||!force&&DateTime.UtcNow<next)return;
            next=DateTime.UtcNow.AddSeconds(35);
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path+".tmp",new JavaScriptSerializer().Serialize(days));
                if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
                dirty=false;
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    internal static void Count(Action<DailyTotals> add){
        lock(gate){
            if(!enabled)return;
            var date=DateKey(DateTime.Today);
            var d=days.FirstOrDefault(x=>x.date==date);
            if(d==null){Trim(DateTime.Today);days.Add(d=new DailyTotals{date=date});}
            add(d);dirty=true;
        }
    }
    internal static void Gesture(int index,int ms,string result){
        if(index<0||index>=4)return;
        int reason=Array.IndexOf(new[]{"wrong","zone","distance","two","moved","weak","other","none","blocked"},result);
        if(reason<0&&new[]{"stale","busy","off","failed","changed","absent"}.Contains(result))reason=8;
        Count(d=>{
            if(reason>=0)d.reasons[reason]++;
            else{d.hands[index]++;d.latency[index]+=Math.Max(0,Math.Min(9999,ms));}
        });
    }
    internal static string Report(int period){
        lock(gate){
            Trim(DateTime.Today);
            string start=DateKey(DateTime.Today.AddDays(1-period));
            var selected=days.Where(d=>enabled&&String.CompareOrdinal(d.date,start)>=0).OrderBy(d=>d.date).ToArray();
            var totals=new DailyTotals();
            foreach(var day in selected)totals.Include(day);
            var history=selected.Select(d=>new{date=d.date,spent=d.spent,done=d.done,active=d.active,peak=d.peak,loss=d.loss,charge=d.charge}).ToArray();
            return new JavaScriptSerializer().Serialize(new{enabled=enabled,period=period,totals=totals,history=history});
        }
    }
    // A comparable sample must belong to this quota period. Never infer account usage from local token totals.
    internal static object Forecast(WorkSchedule schedule,long now,long measured,long end,double used,WorkSchedule.Day pace){
        lock(gate){
            if(!enabled||pace==null||end<=now||!pace.measuredToday||!pace.spent.HasValue||!schedule.Enabled)return null;
            var date=DateTimeOffset.FromUnixTimeSeconds(now).LocalDateTime.Date;
            var finish=DateTimeOffset.FromUnixTimeSeconds(end).LocalDateTime;
            var start=DateTimeOffset.FromUnixTimeSeconds(end-604800).LocalDateTime;
            if(date==DateTime.Today)Count(t=>{if(measured>=t.measured){t.measured=measured;t.reset=end;t.spent=pace.spent;}});
            Func<DateTime,bool> work=t=>(schedule.Days&(1<<(((int)t.DayOfWeek+6)%7)))!=0;
            var list=new List<object>();var costs=new List<double>();
            for(var day=start.Date;day<=finish.Date;day=day.AddDays(1)){
                if(day==finish.Date&&finish.TimeOfDay==TimeSpan.Zero)break;
                var row=days.FirstOrDefault(d=>d.date==DateKey(day)&&d.reset==end);
                double? amount=day==date?pace.spent:row==null?null:row.spent;
                bool partial=day==start.Date&&start.TimeOfDay.TotalMinutes>schedule.Start;
                if(day<date&&work(day)&&amount.HasValue&&!partial)costs.Add(amount.Value);
                list.Add(new{date=DateKey(day),spent=amount,work=work(day)});
            }
            double? avg=costs.Count>=2?costs.Average():(double?)null;
            double? balance=null;
            if(avg.HasValue&&now-measured<=600&&measured<=now+60){
                double forecast=0;
                for(DateTime day=date;day<=finish.Date;day=day.AddDays(1)){
                    if(!work(day))continue;
                    double part=day==finish.Date?Math.Min(1,Math.Max(0,(finish.TimeOfDay.TotalMinutes-schedule.Start)/(schedule.End-schedule.Start))):1;
                    forecast+=Math.Max(0,part*avg.Value-(day==date?pace.spent.Value:0));
                }
                balance=100-used-forecast;
            }
            return new{days=list,average=avg,balance=balance,samples=costs.Count};
        }
    }
}
