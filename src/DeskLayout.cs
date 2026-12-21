using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

// A space holds opaque fingerprints, never a command, address or executable supplied by the panel.
public sealed class DeskLayout {
    internal static readonly string[] Order={"clock","device","limits","tasks","apps"};
    internal static readonly string[] Kinds={"clock","device","limits","tasks","apps","focus","context","timer","mic","player","inbox","shots"};
    internal static readonly string[] Names={"Часы","Устройство","Лимиты","Задачи","Приложения","Фокус","Контекст","Таймер","Микрофон","Плеер","Ждут меня","Снимки"};
    public string[] Blocks {get;set;}
    public bool Reverse {get;set;}
    public bool Silence {get;set;}
    public int Minutes {get;set;}
    public Dictionary<string,string[]> Spaces {get;set;}
    public DeskLayout(){
        Blocks=Order.ToArray();Minutes=25;Silence=true;
        Spaces=new Dictionary<string,string[]>();
    }
    internal void Validate(){
        if(Blocks==null||Blocks.Length!=5||Blocks.Any(x=>!Kinds.Contains(x))||!new[]{15,25,50}.Contains(Minutes))
            throw new FormatException("Проверьте секции и длительность фокуса.");
        if(Spaces==null||Spaces.Count>512||Spaces.Any(x=>!Regex.IsMatch(x.Key,@"\A[a-f0-9]{64}\z")||x.Value==null||x.Value.Length>5||
            x.Value.Distinct().Count()!=x.Value.Length||x.Value.Any(v=>v==null||!Regex.IsMatch(v,@"\A[a-f0-9]{64}\z"))))
            throw new FormatException("Проверьте наборы приложений Codex.");
    }
    static string Tag(string s){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-","").ToLowerInvariant();
    }
    internal static bool Allowed(Tile t){
        return t!=null&&t.Kind!="codex"&&(WorkSet.Allowed(t.Kind)||t.Kind=="url")&&DeckConfig.Problem(t,false)==null;
    }
    static string Fingerprint(Tile t){return Tag(t.Kind+"\n"+(t.Target??""));}
    internal static int[] Available(Tile[] tiles){
        return Enumerable.Range(0,tiles.Length).Where(i=>Allowed(tiles[i])).GroupBy(i=>Fingerprint(tiles[i])).Select(g=>g.First()).ToArray();
    }
    internal bool HasSpace(string thread){
        return Spaces.Count>0&&!String.IsNullOrEmpty(thread)&&Spaces.ContainsKey(Tag(thread));
    }
    internal int[] Links(string thread,Tile[] tiles){
        if(Spaces.Count==0||String.IsNullOrEmpty(thread))return new int[0];
        string[] links;
        if(!Spaces.TryGetValue(Tag(thread),out links))return new int[0];
        return links.Select(tag=>Array.FindIndex(tiles,t=>Allowed(t)&&Fingerprint(t)==tag)).Where(i=>i>=0).ToArray();
    }
    internal bool Assign(string thread,Tile[] tiles,int[] slots){
        if(String.IsNullOrEmpty(thread)||slots==null||slots.Length>5||slots.Distinct().Count()!=slots.Length||slots.Except(Available(tiles)).Any())return false;
        string key=Tag(thread);
        if(slots.Length==0){Spaces.Remove(key);return true;}
        if(!Spaces.ContainsKey(key)&&Spaces.Count>=512)return false;
        Spaces[key]=slots.Select(i=>Fingerprint(tiles[i])).ToArray();return true;
    }
    internal object Public(Tile[] tiles){
        return new{blocks=Blocks,reverse=Reverse,silent=Silence,minutes=Minutes,allowed=Available(tiles)};
    }
}

// One monotonic timer per host. Reconnecting a phone must not start another work interval.
internal static class FocusSession {
    static readonly object gate=new object();
    static long until;
    static int held;
    static string mode="idle";
    static bool silent;
    static int Remaining(){
        if(mode!="run")return held;
        int n=(int)Math.Ceiling((until-Stopwatch.GetTimestamp())/(double)Stopwatch.Frequency);
        if(n<=0){held=0;mode="done";return 0;}
        return n;
    }
    internal static bool Quiet {get{lock(gate)return Remaining()>0&&silent&&mode=="run";}}
    internal static void Configure(DeskLayout layout,bool reset){
        lock(gate){silent=layout.Silence;if(reset){held=0;mode="idle";}}
    }
    internal static string Do(string op,DeskLayout layout){
        lock(gate){
            int left=Remaining();
            if(op=="start"){
                if(mode=="run")return "busy";
                silent=layout.Silence;
                until=Stopwatch.GetTimestamp()+Stopwatch.Frequency*(mode=="pause"?left:60*layout.Minutes);
                mode="run";
            }else if(op=="pause"&&mode=="run"){held=left;mode="pause";}
            else if(op=="reset"){mode="idle";held=0;}
            else return "missing";
            return "ok";
        }
    }
    internal static string State(){
        lock(gate){
            int remaining=Remaining();
            return "{\"mode\":\""+mode+"\",\"left\":"+remaining+",\"quiet\":"+(silent&&mode=="run"?"true":"false")+"}";
        }
    }
}

partial class DeckHost {
    internal static void ShowDesk(string name){if(name=="focus"||name=="panel"||name=="health"||name=="spaces")Page(name);}
    static readonly object gaugeGate=new object();
    static long previousTotal,previousIdle,previousTick,measurementTick,previousRequest;
    static string meterSerial="";
    static int readingCpu,measured=-1;
    internal static bool CpuCounters(string raw,out long total,out long idle){
        total=idle=0;
        var a=(raw??"").Trim().Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
        if(a.Length<6||a[0]!="cpu")return false;
        for(int i=1;i<=8&&i<a.Length;i++){
            long n;if(!Int64.TryParse(a[i],out n)||n<0||n>Int64.MaxValue/10)return false;
            total+=n;if(i==4||i==5)idle+=n;
        }
        return total>0;
    }
    // The total load is sampled only while the widget or diagnostics are visible.
    static string PhoneCpu(){
        lock(gaugeGate){
            long now=Stopwatch.GetTimestamp();
            string device=serial;
            if(device!=meterSerial){meterSerial=device;measured=-1;previousTick=previousRequest=0;}
            if(device!=""&&now-previousRequest>Stopwatch.Frequency*2&&Interlocked.CompareExchange(ref readingCpu,1,0)==0){
                previousRequest=now;
                ThreadPool.QueueUserWorkItem(_=>{
                    try{
                        long total,idle;
                        if(!CpuCounters(Shell("head -n 1 /proc/stat"),out total,out idle))return;
                        lock(gaugeGate){
                            if(device!=serial||device!=meterSerial)return;
                            long time=Stopwatch.GetTimestamp();
                            long dt=total-previousTotal,rest=idle-previousIdle;
                            if(previousTick>0&&time-previousTick<15*Stopwatch.Frequency&&dt>0&&rest>=0&&rest<=dt){
                                measured=(int)Math.Round(100.0*(dt-rest)/dt);measurementTick=time;
                            }else measured=-1;
                            previousTick=time;previousTotal=total;previousIdle=idle;
                        }
                    }catch{}finally{Interlocked.Exchange(ref readingCpu,0);}
                });
            }
            return measured>=0&&now-measurementTick<9*Stopwatch.Frequency?measured.ToString():"null";
        }
    }
    static long openedSpace;
    static string Workspace(string rev,string[] fields){
        if(fields.Length!=3||Workday.Silent)return "stale";
        string answer="missing";
        settingsContext.Send(_=>{
            try{
                if(done||paused||rev!=revision||Workday.Silent||Transfers.Locked||DateTime.UtcNow.Ticks-Interlocked.Read(ref last)>=50000000)return;
                CheckConfig();
                if(revision!=rev)return;
                var cfg=current;
                var id=CodexStats.LocalThread(fields[1],cfg);
                if(String.IsNullOrEmpty(id))return;
                var tiles=cfg.Profiles[cfg.Active];string operation=fields[2];
                if(Regex.IsMatch(operation,@"\Abind[0-8]{0,5}\z")){
                    if(editor!=null&&!editor.IsDisposed){answer="editor";return;}
                    var updated=DeckConfig.Read(cfg.Json());
                    if(!updated.Desk.Assign(id,tiles,operation.Substring(4).Select(c=>c-'0').ToArray()))return;
                    updated.Save();Publish(updated);answer="ok";return;
                }
                if(operation!="open")return;
                long stamp=Stopwatch.GetTimestamp();
                if(openedSpace!=0&&stamp-openedSpace<Stopwatch.Frequency*2){answer="busy";return;}
                var slots=cfg.Desk.Links(id,tiles);
                if(slots.Length==0){answer="empty";return;}
                if(!CodexProtocol()){answer="unsupported";return;}
                int count=CodexWindows();
                if(count!=1){answer=count==0?"closed":"multiple";return;}
                var set=slots.Select(i=>tiles[i]).ToArray();
                if(set.Any(t=>!DeskLayout.Allowed(t)||DeckConfig.Problem(t,true)!=null)){answer="invalid";return;}
                if(set.Any(ExistingWindow.IsDatabaseStep)&&ExistingWindow.Databases().Length>1){answer="database";return;}
                openedSpace=stamp;
                bool ok=true;
                foreach(var tile in set){
                    if(rev!=revision||paused||Workday.Silent){answer="stale";return;}
                    try{ok=Launch.Run(tile)&&ok;}catch{ok=false;}
                }
                string result=OpenThread(rev,fields[1]);
                answer=result=="requested"?(ok?"ok":"partial"):result;
            }catch{answer="error";}
        },null);
        return answer;
    }
}
