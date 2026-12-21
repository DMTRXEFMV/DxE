using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

public sealed class DayRules {
    public static readonly string[] Names={"Запуск панели","Нужен ответ","Всё завершено","Игра в фокусе","Началась музыка","Я вернулся","Остаток недели"};
    public static readonly string[] Actions={"off","tracker","ai","deck","game","art","analytics","inbox","note","sound","player","summary"};
    public static readonly int[] Wait={0,3,10,30,60};
    public string[] Do {get;set;}
    public int[] Delay {get;set;}
    public int[] If {get;set;}
    public int Low {get;set;}
    public int Night {get;set;}
    public DayRules():this(false){}
    public DayRules(bool home){
        Do=new[]{home?"deck":"tracker","note","off","off","off","summary","note"};
        Delay=new[]{0,0,3,3,3,0,0};
        If=new[]{0,0,1,0,1,1,0};
        Low=10;Night=22;
    }
    public void Validate(){
        if(Do==null||Delay==null||If==null||Do.Length!=Names.Length||Delay.Length!=Do.Length||If.Length!=Do.Length||
            Low<1||Low>99||Night<18||Night>23||Delay.Any(n=>!Wait.Contains(n))||If.Any(n=>n<0||n>2))
            throw new FormatException("Проверьте условия и задержки сценариев.");
        for(int i=0;i<Do.Length;i++)
            if(!Actions.Contains(Do[i])||Do[i]=="summary"&&i!=5||Do[i]=="player"&&i!=4)
                throw new FormatException("Выберите действие для каждого сценария.");
    }
}

// One live Windows session. Chat aliases and titles are looked up at render time and never persisted here.
internal static class Workday {
    internal class Row {
        public string key,phase,name;
        public long at,reminder,watch;
        public int signal;
        public bool unread,muted;
    }
    sealed class Item {
        public string key,phase;
        public long at,id;
        public int signal;
    }
    static readonly object gate=new object();
    static Dictionary<string,Row> last=new Dictionary<string,Row>();
    static Dictionary<string,Row> before;
    static readonly HashSet<string> changedKeys=new HashSet<string>();
    internal static bool Watching(string key,long watch){
        long previous;
        lock(gate)return watch>0&&(!notified.TryGetValue("w"+key,out previous)||previous!=watch);
    }
    internal static HashSet<string> HistoryKeys(){
        lock(gate)return new HashSet<string>(changedKeys.Concat(events.Select(e=>e.key)));
    }
    static readonly List<Item> events=new List<Item>();
    static readonly Dictionary<string,long> notified=new Dictionary<string,long>();
    static readonly Dictionary<string,long> starts=new Dictionary<string,long>();
    static readonly string session=Guid.NewGuid().ToString("N").Substring(0,12);
    static long serial,left,checkedAt,limitTime,limitEnd,priorTime,priorEnd,backAt,lastBeat;
    static double used,priorUsed;
    static int profile=-1;
    static bool locked,away,returning,ready;
    static int previousMode;
    static bool previousCamera,previousVideo;
    static object summary;
    internal static void Reset(){
        lock(gate){
            events.Clear();changedKeys.Clear();notified.Clear();starts.Clear();last.Clear();before=null;summary=null;ready=false;
            checkedAt=backAt=left=lastBeat=0;limitTime=limitEnd=0;returning=away=locked=false;profile=-1;
        }
    }
    static void Push(Row t,string phase,long at,int signal){
        events.Insert(0,new Item{key=t.key,phase=phase,at=at,signal=signal,id=++serial});
        if(events.Count>80)events.RemoveRange(80,events.Count-80);
    }
    internal static bool Silent {get{lock(gate)return locked||away||returning;}}
    static bool Terminal(string phase){return phase=="done"||phase=="err"||phase=="stop";}
    internal static void Observe(IEnumerable<Row> items,long now,long measured,long end,double spent,int selected){
        lock(gate){
            if(profile>=0&&profile!=selected)Reset();
            profile=selected;
            var rows=items.ToDictionary(r=>r.key);
            int running=0;
            foreach(var r in rows.Values){
                if(r.phase=="run")running++;
                Row old;bool known=last.TryGetValue(r.key,out old);
                bool changed=ready&&r.at>0&&r.phase!="none"&&(known?
                    r.at>old.at||r.phase!=old.phase&&old.phase!="none"&&r.at==old.at:r.at>=checkedAt);
                bool done=Terminal(r.phase);
                bool finish=done&&r.at>=r.watch&&Watching(r.key,r.watch);
                if(finish)notified["w"+r.key]=r.watch;
                if(changed){
                    int alert=done&&(!r.muted||r.signal!=1)?r.signal:0;
                    if(finish&&alert==0)alert=3;
                    if(Silent)alert=0;
                    Push(r,r.phase,r.at,alert);
                    if(r.phase=="run"&&(!known||old.phase!="ask")){
                        starts[r.key]=r.at;
                        DailyStats.Count(d=>{d.starts++;d.hours[DateTimeOffset.FromUnixTimeSeconds(r.at).LocalDateTime.Hour]++;});
                    }
                    if(done){
                        long start;
                        if(!starts.TryGetValue(r.key,out start)&&known&&old.phase=="run")start=old.at;
                        starts.Remove(r.key);
                        DailyStats.Count(d=>{
                            if(r.phase=="done"){
                                d.done++;
                                if(start>0&&r.at>start&&r.at-start<86400){d.seconds+=(int)(r.at-start);d.timed++;}
                            }else if(r.phase=="err")d.errors++;
                        });
                    }
                }
                long value;
                if(r.reminder>0&&now>=r.reminder&&(now-r.reminder<=60||known&&checkedAt<r.reminder&&now-r.reminder<=86400)&&
                    (!notified.TryGetValue(r.key,out value)||r.reminder!=value)){
                    notified[r.key]=r.reminder;
                    int alert=r.signal==0?1:r.signal;
                    Push(r,"remind",now,Silent?0:r.muted&&alert==1?3:alert);
                }
            }
            DailyStats.Count(d=>d.parallel=Math.Max(d.parallel,running));
            last=rows;checkedAt=now;limitTime=measured;limitEnd=end;used=spent;ready=true;
            if(returning&&!locked&&!away&&now>=backAt)Finish(now);
        }
    }
    internal static void Presence(bool isLock,bool absent,long now){
        lock(gate){
            if(isLock)locked=absent;else away=absent;
            if(absent){
                returning=false;
                if(before!=null||!ready)return;
                left=now;before=new Dictionary<string,Row>(last);summary=null;changedKeys.Clear();
                priorTime=limitTime;priorEnd=limitEnd;priorUsed=used;
            }else if(before!=null&&!locked&&!away){backAt=now;returning=true;}
        }
    }
    static void Finish(long now){
        var changes=last.Values.Where(x=>{
            Row row;
            if(!before.TryGetValue(x.key,out row))return x.at>=left;
            return x.at>row.at||x.phase!=row.phase&&x.phase!="none"||x.unread&&!row.unread;
        }).Where(x=>x.phase!="none").OrderByDescending(x=>x.at).ToArray();
        double? delta=priorEnd==limitEnd&&limitEnd>now&&priorTime<=left&&left-priorTime<=600&&
            limitTime>=left&&limitTime>priorTime&&now-limitTime<=600&&used>=priorUsed?(double?)(used-priorUsed):null;
        if(changes.Length>0||delta>0){
            foreach(var row in changes)changedKeys.Add(row.key);
            summary=new{id=++serial,at=now,duration=Math.Max(0,backAt-left),spent=delta,
                done=changes.Count(x=>x.phase=="done"),ask=changes.Count(x=>x.phase=="ask"),errors=changes.Count(x=>x.phase=="err"),
                unread=changes.Count(x=>x.unread),keys=changes.Select(x=>x.key).ToArray()};
        }
        DailyStats.Count(d=>d.returns++);
        before=null;returning=false;
    }
    internal static void Beat(int mode,bool cam,bool movie,int heat,int charge,bool limited,long now){
        lock(gate){
            long duration=lastBeat==0?0:now-lastBeat;
            if(duration>0&&duration<=12)DailyStats.Count(t=>{
                int n=(int)duration;
                t.connected+=n;t.modes[previousMode]+=n;
                if(previousCamera)t.camera+=n;
                if(previousVideo)t.video+=n;
                if(limited&&previousVideo)t.limited+=n;
                if(charge>=0&&charge<=100)t.charge=charge;
                if(heat>0&&heat<1000)t.peak=Math.Max(t.peak,heat);
            });
            previousCamera=cam;previousVideo=movie;previousMode=mode;lastBeat=now;
        }
    }
    internal static void Disconnect(bool expected){
        lock(gate){
            if(lastBeat>0&&!expected)DailyStats.Count(t=>t.loss++);
            lastBeat=0;
            if(away){away=false;if(!locked){before=null;returning=false;}}
        }
    }
    internal static string Feed(long now){
        lock(gate){
            if(summary!=null&&now-backAt>1800){summary=null;changedKeys.Clear();}
            var recent=events.Where(e=>last.ContainsKey(e.key)).Take(50).Select(e=>new{id=e.id,key=e.key,name=last[e.key].name,phase=e.phase,at=e.at,signal=e.signal}).ToArray();
            return new JavaScriptSerializer().Serialize(new{session=session,at=checkedAt,serial=serial,events=recent,summary=summary,
                names=last.Values.Where(t=>changedKeys.Contains(t.key)).Select(t=>new{key=t.key,name=t.name,phase=t.phase,unread=t.unread,at=t.at}).ToArray(),
                fresh=last.Values.Count(r=>r.unread),running=last.Values.Count(r=>r.phase=="run"),asking=last.Values.Count(r=>r.phase=="ask"),
                remaining=limitEnd>now&&now-limitTime<=600?(double?)(100-used):null,reset=limitEnd});
        }
    }
}
