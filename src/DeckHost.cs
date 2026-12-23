using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Security.Cryptography;
using System.Globalization;
using System.Text.RegularExpressions;

partial class DeckHost {
    const string pkg="app.tactdeck.panel", endpoint="tcp:39165";
    static string folder=AppDomain.CurrentDomain.BaseDirectory;
    static string adb=Path.Combine(folder,"adb.exe");
    static bool github;
    static string cache;
    static int version;
    static NotifyIcon tray;
    static ToolStripMenuItem awayPause;
    static TcpListener srv;
    static volatile string serial="",token="",state="";
    static volatile string page="";
    static void Page(string mode){
        page=mode+"-"+Guid.NewGuid().ToString("N");
        if(paused&&!power.Locked&&!power.Suspended)WakePanel(false);
    }
    static void Signal(string what){
        try{using(var h=EventWaitHandle.OpenExisting(@"Local\DXE."+what+".v2"))h.Set();}catch{}
    }
    static string UpdateStatus(){
        try{return File.ReadAllText(Path.Combine(Release.Root,"update.txt"));}catch{return "Проверка обновлений";}
    }
    static int port,busy=0,mode=0;
    static volatile string html="",build="",revision="",layoutJson="";
    static volatile DeckConfig current;
    static volatile bool done=false;
    static readonly object gate=new object();
    static StudioWindow editor;
    static volatile string icons="[]",videoTicket="";
    static string sourceHtml;
    static DateTime fileStamp;
    static DateTime lastWrite;
    static void CheckConfig(){
        if(editor!=null&&!editor.IsDisposed)return;
        try{
            var at=File.GetLastWriteTimeUtc(DeckConfig.Config);
            if(at!=lastWrite){var data=DeckConfig.Read(File.ReadAllText(DeckConfig.Config));Publish(data);}
        }catch{}
    }
    static void Publish(DeckConfig data){
        lock(gate){
            string rev=Guid.NewGuid().ToString("N");
            Games.ShowFps=data.Fps;
            var before=current;
            Transfers.Configure(data);
            FocusSession.Configure(data.Desk,before==null||before.Active!=data.Active);
            if(before==null||before.Active!=data.Active)AwayDesktop.Reset();
            else AwayDesktop.Reconfigure(data);
            current=data;layoutJson=data.PublicState(rev);revision=rev;icons=Looks.Icons(data);
            lastWrite=File.GetLastWriteTimeUtc(DeckConfig.Config);
            DailyStats.Enable(data.Collect);
            DailyStats.Layout(before,data);
            OnSettings(before,data);
        }
    }
    static void RefreshHtml(){
        try{
            var file=Path.Combine(folder,"panel.html");
            DateTime stamp=File.GetLastWriteTimeUtc(file);
            if(stamp==fileStamp)return;
            var next=File.ReadAllText(file);fileStamp=stamp;
            if(next==sourceHtml||!next.Contains("</html>"))return;
            sourceHtml=next;
            next=next.Replace("/*FONTS*/",Looks.Style()).Replace("{/*SCENE_KEYS*/}",Scenes.Catalogue());
            using(var sha=SHA256.Create()){
                var v=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(next))).Replace("-","").Substring(0,16);
                html=next;build=v;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    internal static void SaveAppearance(DeckConfig d){
        DeckConfig live=DeckConfig.Read(current.Json());
        live.Face=d.Face;live.Clock=d.Clock;live.Accent=d.Accent;live.Light=d.Light;
        live.Save();Publish(live);
    }
    internal static string LiveStatus(){return Status();}
    internal static string Version(){return version==0?"2.17.1":GitHubUpdates.Version(version);}
    internal static void CheckUpdate(){if(github)GitHubUpdates.Check(cache,version,true);else Signal("Check");}
    internal static void CheckPhone(){AndroidUpdate.Requested=true;ThreadPool.QueueUserWorkItem(x=>Connect());}
    static void ShowEditor(int section=-1){
        if(editor==null||editor.IsDisposed)editor=new StudioWindow(DeckConfig.Read(current.Json()),Games.Copy(),(d,g)=>{
            d.Validate();g.Validate();Games.Set(g,true);d.Save();Publish(d);Sample();
        });
        if(section>=0)editor.Navigate(section);else if(!editor.Visible)editor.Navigate(16);
        if(!editor.Visible)editor.Show();editor.WindowState=FormWindowState.Normal;editor.Activate();
    }
    static volatile bool activate=true;
    static long last;
    static string host=Regex.Replace(Environment.MachineName,@"[^\p{L}\d._-]","_");
    [StructLayout(LayoutKind.Sequential)]struct Memory {
        public uint Size,Load;
        public ulong Total,Free,Page,FreePage,Virtual,FreeVirtual,Ext;
    }
    [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref Memory m);
    [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);

    static ulong oldIdle,oldTotal;
    static volatile string master="null",microphone="null";
    static readonly System.Collections.Generic.Dictionary<string,string> panelInputs=new System.Collections.Generic.Dictionary<string,string>();
    static long inputsExpiry;
    static string ChooseInput(string rev,string id){
        string answer="stale";
        settingsContext.Send(_=>{
            if(rev!=revision||paused||Transfers.Locked||Workday.Silent)return;
            var inputs=SessionMixer.Inputs();
            var cfg=current;
            if(id==null){
                panelInputs.Clear();inputsExpiry=DateTime.UtcNow.AddSeconds(40).Ticks;
                var list=inputs.Select(p=>{
                    string token=Guid.NewGuid().ToString("N");panelInputs[token]=p.Key;
                    return new{key=token,name=p.Value,active=cfg.Tools[cfg.Active].Input==p.Key};
                }).ToArray();
                answer=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(list);return;
            }
            if(editor!=null&&!editor.IsDisposed&&editor.Visible){answer="editor";return;}
            string device;
            if(!panelInputs.TryGetValue(id,out device)||DateTime.UtcNow.Ticks>inputsExpiry||!inputs.ContainsKey(device))return;
            var copy=DeckConfig.Read(cfg.Json());
            copy.Tools[copy.Active].Input=device;copy.Save();panelInputs.Clear();Publish(copy);Adjust(true,"");answer="ok";
        },null);
        return answer;
    }
    static string Adjust(bool input,string action){
        var config=current;
        var value=SessionMixer.Endpoint(input,input?config.Tools[config.Active].Input:"",action);
        var data=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(value);
        if(input)microphone=data;else master=data;
        return value==null?"missing":data;
    }
    internal static string SharingPanel {
        get{return mode==1&&!paused&&!Transfers.Locked&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000?ToolOptions.PanelTag(serial):"";}
    }
    static volatile string synced217="";
    internal static string SyncInfo217(string id){return id==synced217?"Параметры получены телефоном · запуск камеры вручную":"Ожидание подтверждения от телефона";}
    static string SaveAway(string rev,string[] fields){
        string answer="stale";
        settingsContext.Send(_=>{
            var original=current;
            if(rev!=revision||paused||Transfers.Locked||mode!=1||!original.Instruments.Sync)return;
            var open=editor!=null&&!editor.IsDisposed?editor:null;
            if(open!=null&&!open.CanMergeAway(original)){answer="editor";return;}
            var next=DeckConfig.Read(original.Json());
            if(!next.AcceptAway(fields,Games.Copy())){answer="invalid";return;}
            if(next.AwayKey()!=original.AwayKey()){
                if(next.PhoneKey()!=original.PhoneKey()||String.IsNullOrEmpty(next.Instruments.Stamp))
                    next.Instruments.Stamp=Guid.NewGuid().ToString("N");
                next.Save();Publish(next);
                if(open!=null)open.MergeAway(next);
            }
            answer="ok";
        },null);
        return answer;
    }
    static string Tool(string rev,string op){
        if(op=="received217"&&rev==revision&&!paused&&current.Instruments.Sync){
            synced217=current.Instruments.Stamp;return "ok";
        }
        if(op.StartsWith("presence/",StringComparison.Ordinal)&&rev==revision&&!paused){
            string[] p=op.Split('/');long serialNo;int condition,seconds,scene=0;
            if((p.Length!=4&&p.Length!=5)||(p.Length==5&&(!int.TryParse(p[4],out scene)||scene<1||scene>6))||!long.TryParse(p[1],out serialNo)||serialNo<1||!int.TryParse(p[2],out condition)||condition<0||condition>2||
                !int.TryParse(p[3],out seconds)||seconds<0||seconds>86400)return "invalid";
            AwayDesktop.Receive(current,serialNo,condition,seconds,scene);
            return AwayDesktop.Paused?"Пауза на ПК":AwayDesktop.Status;
        }
        if(rev!=revision||paused||Transfers.Locked)return "stale";
        string[] fields=op.Split('/');
        if(fields[0]=="away")return SaveAway(rev,fields);
        if(fields[0]=="draft")return Draft(rev,fields);
        if(fields.Contains("draft"))return "invalid";
        if(op=="display/pause"||op=="display/resume"){
            string answerPause="stale";
            settingsContext.Send(_=>{
                if(rev!=revision||paused||Transfers.Locked||awayPause==null||awayPause.IsDisposed)return;
                awayPause.Checked=op=="display/pause";answerPause="ok";
            },null);
            return answerPause;
        }
        if(op=="diagnosis")return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(
            new{version=Version(),native=mode==1,channel=UsbSummary(),away=AwayDesktop.Summary,paused=AwayDesktop.Paused,
                shots=current.Tools[current.Active].Shots,history=current.Tools[current.Active].History,connected=mode==1&&!paused});
        if(!Workday.Silent){
            if(op=="inputs")return ChooseInput(rev,null);
            if(fields.Length==2&&fields[0]=="input"&&fields[1].Length==32)return ChooseInput(rev,fields[1]);
            if(op=="outputs")return SessionMixer.Outputs(op);
            if(fields.Length==2&&fields[0]=="output"&&fields[1].Length==32)return SessionMixer.Outputs(fields[1]);
            if(fields.Length==4&&fields[0]=="program"&&Regex.IsMatch(fields[3],@"\A[0-7]\z"))
                return PanelActions.ProgramAction(rev,fields[1],fields[2],fields[3][0]-'0');
            if(op=="reconnect"){Reconnect();return "ok";}
        }
        if(fields.Length==2&&fields[0]=="focus")return FocusSession.Do(fields[1],current.Desk);
        if(fields[0]=="space")return Workspace(rev,fields);
        if(fields.Length==2&&(fields[0]=="mic"||fields[0]=="sound")&&Regex.IsMatch(fields[1],@"\A(mute|unmute|100|[0-9]{1,2})\z"))
            return Adjust(fields[0]=="mic",fields[1]);
        if(op=="lock/confirm"&&current.Tools[current.Active].Ribbon.Contains("lock"))return Transfers.LockWorkStation()?"ok":"failed";
        string answer="stale";
        settingsContext.Send(_=>{
            try{
                if(!paused&&rev==revision&&!Workday.Silent)answer=Transfers.Run(op,current.Tools[current.Active]);
            }catch{answer="busy";}
        },null);
        return answer;
    }
    static void Sample(){
        ulong idle,k,u;
        if(!GetSystemTimes(out idle,out k,out u))return;
        ulong total=k+u;
        int cpu=(int)Math.Round(100.0*(1.0-(double)(idle-oldIdle)/Math.Max(1UL,total-oldTotal)));
        oldIdle=idle;oldTotal=total;
        Games.Sample();
        if(!paused){
            ExistingWindow.SampleRecent();Players.CheckPlayback();
            Adjust(false,"");Adjust(true,"");
        }else PanelActions.Clear();
        Memory m=new Memory();m.Size=(uint)Marshal.SizeOf(m);GlobalMemoryStatusEx(ref m);
        state=String.Format(CultureInfo.InvariantCulture,"{{\"cpu\":{0},\"ram\":{1},\"time\":\"{2:HH:mm}\",\"host\":\"{3}\"}}",Math.Max(0,Math.Min(100,cpu)),m.Load,DateTime.Now,host);
    }
    static string Adb(string args,int ms){
        using(Process p=new Process()){
            p.StartInfo=new ProcessStartInfo(adb,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            p.Start();
            var output=p.StandardOutput.ReadToEndAsync();
            p.BeginErrorReadLine();
            if(!p.WaitForExit(ms)){try{p.Kill();}catch{}return null;}
            return p.ExitCode==0&&output.Wait(1500)?output.Result.Trim():null;
        }
    }
    static string Device(string args){return Adb("-s "+serial+" "+args,6000)??"";}
    static string InstallCommand(string args,int timeout){
        using(var p=new Process()){
            p.StartInfo=new ProcessStartInfo(adb,"-s "+serial+" "+args){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            p.Start();
            var output=p.StandardOutput.ReadToEndAsync();
            var error=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(timeout)){try{p.Kill();}catch{}return null;}
            if(p.ExitCode!=0&&args.StartsWith("push "))return null;
            if(p.ExitCode!=0&&args.StartsWith("shell "))return null;
            return output.Result+"\n"+error.Result;
        }
    }
    static string Secret(){
        byte[] v=new byte[24];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(v);
        return BitConverter.ToString(v).Replace("-","").ToLowerInvariant();
    }
    static void Connect(){
        if(done||Interlocked.Exchange(ref busy,1)!=0)return;
        try{
            // Cold USB enumeration after hibernation can outlast a normal device query.
            if(!adbReady){
                Usb("Запуск ADB");
                if(Adb("start-server",25000)==null){mode=0;activate=true;Usb("ADB не запустился · повтор");return;}
                adbReady=true;
            }
            var devices=Adb("devices",12000);
            if(devices==null){adbReady=false;mode=0;activate=true;Usb("ADB не ответил · повтор");return;}
            var match=Regex.Matches(devices,@"(?m)^([a-zA-Z0-9_-]+)\s+device\s*$");
            if(match.Count!=1||(serial!=""&&match[0].Groups[1].Value!=serial)){
                Workday.Disconnect(paused);
                mode=match.Count>1?4:0;activate=true;applied=false;handshake.Reset();
                Usb(mode==4?"Несколько устройств":devices.Contains("unauthorized")?"Ожидание разрешения USB":
                    devices.Contains("offline")?"Устройство не готово":match.Count==1?"Другое устройство":"Ожидание USB");
                return;
            }
            if(serial=="")serial=match[0].Groups[1].Value;
            string line=Device("reverse --list");
            string pair=endpoint+" tcp:"+port;
            if(!MatchesBinding(line,pair)){
                if(line.Contains(endpoint+" ")&&!ReclaimBinding(line)){mode=3;Usb("Порт занят");return;}
                activate=true;
                Device("reverse --no-rebind "+pair);
                if(!MatchesBinding(Device("reverse --list"),pair)){mode=3;Usb("Не удалось открыть туннель USB");return;}
                try{File.WriteAllText(BindingRecord(),port.ToString(CultureInfo.InvariantCulture));}catch{}
                handshake.Reset();Usb("Туннель USB готов");
            }
            long beat=Interlocked.Read(ref last);
            if(handshake.Retry(DateTime.UtcNow.Ticks,beat>0,!activate&&!paused&&MonitorOn&&Options.Wake&&mode==1)){
                activate=true;Usb("Нет ответа панели · повтор запуска");
            }
            if(!paused&&MonitorOn&&Options.Wake&&!activate&&mode==1&&Interlocked.Read(ref last)>0&&
               DateTime.UtcNow.Ticks-Interlocked.Read(ref last)>(Options.Disconnect+5)*TimeSpan.TicksPerSecond){
                string activities=Shell("dumpsys activity activities");
                if(Regex.IsMatch(activities,@"(?m)(?:mResumedActivity:|topResumedActivity=).*app\.tactdeck\.panel/\.Panel\b"))activate=true;
            }
            if((activate||configPending||AndroidUpdate.Requested)&&!done){
                activate=false;
                bool installed=Device("shell pm path "+pkg).Contains("package:");
                if(github){
                    bool manual=AndroidUpdate.Requested;AndroidUpdate.Requested=false;
                    installed=AndroidUpdate.Ensure(folder,serial,installed,manual,Release.Root,InstallCommand);
                }
                if(!installed){mode=2;configPending=false;canManage=false;activate=true;Usb("Ожидание доступности APK");return;}
                int code=AndroidUpdate.InstalledCode(InstallCommand("shell dumpsys package "+pkg,6500));
                canManage=code>=6;canReport=code>=7;
                if(configPending||!applied&&Options.Enabled)ConfigureMonitor();
                mode=1;ReadBattery();
                if(paused||power.Paused){paused=true;Usb("Ожидание пробуждения");return;}
                bool wake=MonitorOn&&(Options.Wake||forceWake);forceWake=false;
                if(wake)PulseWake();
                if(paused||done)return;
                PanelActions.Clear();PurgeTransfers();token=Secret();videoTicket=Secret();
                long previousBeat=Interlocked.Exchange(ref last,0);
                if(previousBeat>0)Interlocked.Exchange(ref lastResponse,previousBeat);
                lock(logGate)launchTime.Sent(Stopwatch.GetTimestamp());
                Usb("Запуск панели");
                string r=Device("shell am start -n "+pkg+"/.Panel --es session "+token+(wake?" --ez monitor_wake true":""));
                mode=r.Contains("Starting:")?1:2;
                if(mode==2){activate=true;Usb("Не удалось запустить панель");}
                else handshake.Sent(DateTime.UtcNow.Ticks);
                if(mode==1&&canReport)RefreshEnergy(3500);
            }
        }catch{mode=0;adbReady=false;activate=true;Usb("Ошибка связи · повтор");}finally{Interlocked.Exchange(ref busy,0);}
    }
    internal static Tile Resolve(string id){
        var parts=id.Split('/');
        lock(gate){
            if(parts.Length!=2||parts[0]!=revision||parts[1].Length!=1||parts[1][0]<'0'||parts[1][0]>'8')return null;
            return current.Profiles[current.Active][parts[1][0]-'0'];
        }
    }
    [DllImport("shlwapi.dll",EntryPoint="AssocQueryStringW",CharSet=CharSet.Unicode)]
    static extern int QueryProtocol(uint flags,uint type,string scheme,string verb,StringBuilder result,ref uint length);
    static bool CodexProtocol(){
        var app=new StringBuilder(512);uint n=(uint)app.Capacity;
        // ASSOCF_IS_PROTOCOL, ASSOCSTR_APPID. Never pass a chat link to another URL handler.
        return QueryProtocol(0x1000,21,"codex",null,app,ref n)==0&&app.ToString()==ExistingWindow.Codex;
    }
    static int CodexWindows(){
        int count=0;
        ExistingWindow.FindFirst(w=>{
            if(w.ProcessId==ExistingWindow.Codex&&w.Class=="Chrome_WidgetWin_1")count++;
            return count>1;
        });
        return count;
    }
    internal static string NavigateThread(string id,Func<bool> protocol,Func<int> windows,Action<string> open){
        Guid thread;
        if(!Guid.TryParseExact(id,"D",out thread)||thread==Guid.Empty)return "missing";
        if(!protocol())return "unsupported";
        int count=windows();
        if(count!=1)return count==0?"closed":"multiple";
        open("codex://threads/"+thread.ToString("D"));
        return "requested";
    }
    static readonly object navGate=new object();
    static long navigationTime;
    static string OpenThread(string rev,string key){
        lock(navGate){
            if(rev!=revision||paused||done)return "missing";
            long tick=Stopwatch.GetTimestamp();
            if(navigationTime!=0&&tick-navigationTime<Stopwatch.Frequency)return "busy";
            navigationTime=tick;
            try{
                var id=CodexStats.LocalThread(key,current);
                if(rev!=revision||paused||done)return "missing";
                return NavigateThread(id,CodexProtocol,CodexWindows,url=>{
                    var prior=ExistingWindow.SampleRecent();
                    using(var launch=Process.Start(new ProcessStartInfo(url){UseShellExecute=true})){}
                    ExistingWindow.Remember(prior);
                });
            }catch{return "unsupported";}
        }
    }
    static SynchronizationContext settingsContext;
    static string EditTask(string[] parts){
        string answer="missing";
        settingsContext.Send(_=>{
            try{
                if(done||paused||revision!=parts[2]||DateTime.UtcNow.Ticks-Interlocked.Read(ref last)>=50000000)return;
                if(editor!=null&&!editor.IsDisposed){answer="editor";return;}
                CheckConfig();
                if(revision!=parts[2])return;
                DeckConfig updated;
                answer=CodexStats.Edit(current,parts[3],parts[4],out updated);
                if(answer=="ok"){updated.Save();Publish(updated);}
            }catch{answer="error";}
        },null);
        return answer;
    }
    static long qualityTime,readyTime,lastTone,limitedAt;
    static volatile string stockStatus="";
    static volatile string quality="";
    internal static string VideoStatus(){
        var now=DateTime.UtcNow.Ticks;
        var report=paused||now-Interlocked.Read(ref qualityTime)>16*TimeSpan.TicksPerSecond?
            "Для замера откройте «Фон» на панели. Свои файлы остаются на ПК.":quality;
        return paused||now-Interlocked.Read(ref readyTime)>20*TimeSpan.TicksPerSecond?report:stockStatus+"\n"+report;
    }
    internal static string Playback(string code,int frames,int drops){
        if(frames<0||drops<0||drops>frames)return "Нет данных";
        switch(code){
            case "still":return "Неподвижный кадр · воспроизведение остановлено";
            case "eco":return "Экономичный режим · видео на паузе";
            case "hot":return "Пауза из-за нагрева";
            case "wait":return "Ожидание воспроизведения";
            case "play":return frames==0?"Видео · счётчики кадров недоступны":
                "Видео · кадров "+frames+" · пропущено "+drops+" ("+(100.0*drops/frames).ToString("0.#")+" %)";
            default:return "Нет данных";
        }
    }
    static void Serve(TcpClient c){
        using(c)try{
            c.ReceiveTimeout=1700;c.SendTimeout=1700;
            var stream=c.GetStream();
            var reader=new StreamReader(stream,Encoding.ASCII,false,1024,true);
            string request=reader.ReadLine(),auth="",range="";
            if(request==null||request.Length>720||request.Length>160&&!request.StartsWith("POST /tool/",StringComparison.Ordinal))return;
            for(int j=0;j<40;j++){
                string l=reader.ReadLine(); if(String.IsNullOrEmpty(l))break;
                if(l.StartsWith("Range:",StringComparison.OrdinalIgnoreCase))range=l.Substring(6).Trim();
                if(l.StartsWith("X-Panel:",StringComparison.OrdinalIgnoreCase))auth=l.Substring(8).Trim();
            }
            string body="denied";int status=403;
            bool home=request.StartsWith("GET / HTTP/")||Regex.IsMatch(request,@"^GET /\?launch=[0-9]+ HTTP/");
            if(home){body=html.Replace("__VERSION__",build);status=200;}
            else if(!done&&videoTicket.Length==48&&request.StartsWith("GET /media/"+videoTicket+"/",StringComparison.Ordinal)){
                var match=Regex.Match(request,@"^GET /media/[0-9a-f]{48}/([0-9a-f]{32}) HTTP/");
                // WebView can pause reading for many seconds when its video buffer fills.
                c.SendTimeout=60000;
                if(match.Success&&Looks.StreamVideo(Games.Video(match.Groups[1].Value)??Scenes.Video(match.Groups[1].Value),range,stream))return;
            }
            else if(!done&&auth.Length==48&&auth==token){
                var path=request.Split(' ');
                if(path.Length==3&&path[0]=="GET"&&path[1]=="/state"){
                    body=state.TrimEnd('}')+",\"sound\":"+(paused?"null":master)+",\"mic\":"+(paused?"null":microphone)+",\"shots\":"+(paused?0:Transfers.Count)+",\"clips\":"+(paused?0:Transfers.VisibleTexts)+",\"changes\":"+Transfers.Changes+",\"privateLocked\":"+((Transfers.Locked||Workday.Silent)?"true":"false")+",\"actions\":"+(paused?"null":new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(PanelActions.State(current,revision)))+",\"back\":"+(paused?"null":new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(ExistingWindow.ReturnButton()))+",\"focus\":"+FocusSession.State()+",\"power\":"+PowerJson()+",\"build\":\""+build+"\",\"deck\":"+layoutJson+",\"game\":"+Games.Snapshot+",\"page\":\""+page+"\"}";status=200;if(Interlocked.Exchange(ref last,DateTime.UtcNow.Ticks)==0)PanelReady();
                }else if(paused){status=403;
                }else if(path.Length==3&&path[0]=="GET"&&path[1]=="/instruments"){
                    body=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(Games.ReadFlight());status=200;
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                      Regex.IsMatch(path[1],@"\A/tool/[a-f0-9]{32}/[a-z0-9./]{1,620}\z")){
                    body=Tool(path[1].Substring(6,32),path[1].Substring(39));status=200;
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                      Regex.IsMatch(path[1],@"\A/reject/[a-f0-9]{32}/[0-3]/(two|weak|wrong|moved|zone|distance|blocked|none|other)/[0-9]{1,4}\z")){
                    var parts=path[1].Split('/');
                    if(parts[2]==revision){
                        PanelActions.Record(parts[3][0]-'0',"—",Int32.Parse(parts[5]),parts[4]);body="ok";status=200;
                    }
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                      Regex.IsMatch(path[1],@"\A/action/[a-f0-9]{32}/[a-f0-9]{32}/(quick[01]|hand[0-3](/[0-9]{1,4}/[0-9]{3,4})?|timer|copy|save|cancel)\z")){
                    var parts=path[1].Split('/');
                    var config=current;
                    if(parts[2]==revision){
                        int gesture=parts[4].StartsWith("hand")?parts[4][4]-'0':-1;
                        string title=gesture<0?"":PanelActions.EventTitle(config,parts[3],gesture);
                        body=PanelActions.Resolve(config,parts[2],parts[3],parts[4],parts.Length==7?Int32.Parse(parts[6]):1500);status=200;
                        if(body=="mic"){
                            body=Adjust(true,"toggle")=="missing"?"failed":"ok";
                        }else if(body=="mute"){
                            try{body=Launch.Run(DeckConfig.Builtin("mute"))?"ok":"failed";}catch{body="failed";}
                        }else if(body=="favorite"){
                            var k=CodexStats.FavoriteKey(config);
                            body=k!=null&&OpenThread(parts[2],k)=="requested"?"ok":"choose";
                        }
                        if(gesture>=0)PanelActions.Record(gesture,title,parts.Length==7?Int32.Parse(parts[5]):0,body);
                    }
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                      Regex.IsMatch(path[1],@"\A/stock/(usb/)?[0-4]/[0-9]{1,3}\z")){
                    var parts=path[1].Split('/');
                    stockStatus=parts[2]=="usb"?"Мало места или нет доступа к кэшу · передача по USB":
                        "Фоны на устройстве · "+parts[2]+" из 4    /    "+parts[3]+" МБ";
                    Interlocked.Exchange(ref readyTime,DateTime.UtcNow.Ticks);
                    body="ok";status=200;
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                      Regex.IsMatch(path[1],@"\A/playback/(play|still|wait|eco|hot)/[0-9]{1,9}/[0-9]{1,9}(/[0-9]{1,3}/(0|24|30|60)/(normal|heat|protect|lag|eco|manual|still|wait))?\z")){
                    var detailParts=path[1].Split('/');
                    quality=Playback(detailParts[2],Int32.Parse(detailParts[3]),Int32.Parse(detailParts[4]));
                    if(detailParts.Length==8){
                        string factor=detailParts[7];
                        Interlocked.Exchange(ref limitedAt,factor=="heat"||factor=="lag"||factor=="protect"?DateTime.UtcNow.Ticks:0);
                        string reason=factor=="heat"?"Нагрев":factor=="protect"?"Защита":factor=="lag"?"Пропуски":factor=="eco"?"Экономия":factor=="manual"?"Выбрано вручную":factor=="normal"?"Без ограничений":"";
                        quality="Экран "+(detailParts[5]=="0"?"—":detailParts[5]+" Гц")+"   ·   Файл "+(detailParts[6]=="0"?"—":detailParts[6]+" кадр/с")+"   ·   "+quality+(reason==""?"":"   ·   "+reason);
                    }
                    Interlocked.Exchange(ref qualityTime,DateTime.UtcNow.Ticks);
                    body="ok";status=200;
                }else if(path.Length==3&&path[0]=="GET"&&path[1]=="/glance"){
                    body=CodexStats.Glance(current);status=200;
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                      Regex.IsMatch(path[1],@"\A/quick/[0-9a-f]{32}/[0-2]\z")){
                    var parts=path[1].Split('/');
                    try{status=Games.QuickPress(parts[2],parts[3][0]-'0')?200:409;}catch{status=409;}
                    body=status==200?"ok":"failed";
                }else if(path.Length==3&&path[0]=="GET"&&path[1]=="/device-cpu"){
                    body=PhoneCpu();status=200;
                }else if(path.Length==3&&path[0]=="GET"&&path[1]=="/quiet"){
                    body=CodexStats.QuietSignal(current);status=200;
                }else if(path.Length==3&&path[0]=="GET"&&path[1]=="/recent"){
                    body=ExistingWindow.Recent(current.WindowTitles);status=200;
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                      Regex.IsMatch(path[1],@"\A/window/[a-f0-9]{32}\z")){
                    body=ExistingWindow.Return(path[1].Substring(8));status=200;
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                      Regex.IsMatch(path[1],@"\A/set/[a-f0-9]{32}/[a-f0-9]{32}\z")){
                    var parts=path[1].Split('/');
                    body=WorkSet.Select(parts[2],parts[3],t=>current.Profiles[current.Active].Contains(t),Page);status=200;
                }else if(path.Length==3&&path[0]=="GET"&&path[1]=="/players"){
                    body=Players.Read(current.Tools[current.Active].Covers);status=200;
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                      Regex.IsMatch(path[1],@"\A/player/[0-9a-f]{32}/(next|prev|play|pause|seek[0-9]{1,3})\z")){
                    var parts=path[1].Split('/');
                    body=Players.Send(parts[2],parts[3]);status=200;
                }else if(path.Length==3&&path[0]=="GET"&&path[1]=="/mixer"){
                    body=SessionMixer.Read();status=200;
                }else if(path.Length==3&&path[0]=="GET"&&current.Gpu&&Regex.IsMatch(path[1],@"\A/gpu/[0-9a-f]{32}\z")){
                    string gameKey=path[1].Substring(5);
                    body=Games.LiveGame(gameKey)?GpuMeter.Poll(gameKey):"null";status=200;
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                      Regex.IsMatch(path[1],@"\A/mix/[0-9a-f]{32}/(pin|mute|unmute|100|[0-9]{1,2})\z")){
                    var args=path[1].Split('/');
                    body=SessionMixer.Apply(args[2],args[3]);status=200;
                }else if(path.Length==3&&path[0]=="GET"&&Regex.IsMatch(path[1],@"\A/days/(1|7|30)\z")){
                    body=DailyStats.Report(Int32.Parse(path[1].Substring(6)));status=200;
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                    Regex.IsMatch(path[1],@"\A/day/[a-f0-9]{32}/(away|back|wrong|tone|[0-9][01][01])\z")){
                    var parts=path[1].Split('/');
                    var cfg=current;
                    if(parts[2]==revision){
                        string cmd=parts[3];
                        long at=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                        if(cmd=="wrong"){DailyStats.Count(t=>t.wrong++);body="ok";}
                        else if(cmd=="tone"){
                            if(!Workday.Silent&&!FocusSession.Quiet&&at>Interlocked.Exchange(ref lastTone,at))try{System.Media.SystemSounds.Asterisk.Play();}catch{}
                            body="ok";
                        }else if(cmd=="away"||cmd=="back"){
                            Workday.Presence(false,cmd=="away",at);body="ok";
                        }else{
                            Workday.Beat(cmd[0]-'0',cmd[1]=='1',cmd[2]=='1',Volatile.Read(ref batteryTenths),Volatile.Read(ref batteryPercent),DateTime.UtcNow.Ticks-Interlocked.Read(ref limitedAt)<160000000,at);
                            body=CodexStats.Read(cfg)=="null"||cfg!=current?"null":Workday.Feed(at);
                        }
                        status=200;
                    }
                }else if(path.Length==3&&path[0]=="GET"&&path[1]=="/analytics"){
                    body=CodexStats.Analytics(current);status=200;
                }else if(path.Length==3&&path[0]=="GET"&&path[1]=="/codex"){
                    body=CodexStats.Poll(current);status=200;
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                      Regex.IsMatch(path[1],@"\A/thread/[a-f0-9]{32}/[a-f0-9]{12}\z")){
                    var parts=path[1].Split('/');
                    body=OpenThread(parts[2],parts[3]);status=200;
                }else if(path.Length==3&&path[0]=="POST"&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&
                      Regex.IsMatch(path[1],@"\A/tracker/[a-f0-9]{32}/[a-f0-9]{12}/(mark[0-4]|favorite|pin|unpin|replace[0-5]|place[0-3]|alarm(0|5|15|60)|watch|signal[0-3]|hide|restore|mute|label-[a-zA-Z0-9_-]{0,88})\z")){
                    body=EditTask(path[1].Split('/'));status=200;
                }else if(path.Length==3&&path[0]=="GET"&&path[1]=="/icons/"+revision){
                    body=icons;status=200;
                }else if(path.Length==3&&path[0]=="GET"&&path[1]=="/movie"){
                    body=videoTicket;status=200;
                }else if(path.Length==3&&path[0]=="POST"&&path[1].StartsWith("/aux/"+revision+"/",StringComparison.Ordinal)&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000){
                    var action=path[1].Substring(38);
                    if(Array.IndexOf(new[]{"down","mute","up","calc","calendar","downloads","files","tasks","prev","play","next"},action)>=0){
                        try{status=Launch.Run(DeckConfig.Builtin(action))?200:409;}catch{status=409;}
                        body=status==200?"ok":"failed";
                    }
                }else if(path.Length==3&&path[0]=="GET"&&Regex.IsMatch(path[1],@"\A/picture/[a-f0-9]{32}\z")){
                    body=Games.Picture(path[1].Substring(9));status=200;
                }else if(path.Length==3&&path[0]=="GET"&&Regex.IsMatch(path[1],@"\A/poster/[1245]\z")){
                    body=Scenes.Poster(path[1][8]-'0');status=200;
                }else if(path.Length==3&&path[0]=="GET"&&Regex.IsMatch(path[1],@"\A/ambient/[1245]/(wide|pad|mini)(24|60)?\z")){
                    body=Scenes.Request(path[1][9]-'0',path[1].Substring(11));status=200;
                }else if(path.Length==3&&path[0]=="POST"&&path[1].StartsWith("/game/")&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000){
                    try{status=Games.Press(path[1].Substring(6))?200:409;}catch{status=409;}
                    body=status==200?"ok":"failed";
                }else if(path.Length==3&&path[0]=="POST"&&path[1].StartsWith("/key/")&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000){
                    Tile tile=Resolve(path[1].Substring(5));
                    if(tile!=null&&tile.Kind=="workflow"){
                        body=WorkSet.Start(tile,current.WindowTitles,Page);status=200;
                    }else if(tile!=null){
                        try{status=Launch.Run(tile)?200:409;}catch{status=409;}
                        body=status==200?"ok":"failed";
                    }
                }
            }
            if(status==200&&request.StartsWith("POST /",StringComparison.Ordinal)){
                string[] route=request.Split(' ')[1].Split('/');
                string op=route[1];
                DailyStats.Count(t=>{
                    if(op=="key"&&route.Length==4&&route[3].Length==1&&(body=="ok"||body=="started")){
                        int slot=route[3][0]-'0';if(slot>=0&&slot<9)t.tiles[9*current.Active+slot]++;
                    }
                    if(op=="action"&&body=="shot")t.shots++;
                    if((op=="window"||op=="thread"||op=="set")&&(body=="ok"||body=="requested"))t.windows++;
                    int index=Array.IndexOf(new[]{"key","aux","quick","action","thread","game","mix","player","tracker","window"},op);
                    if(index>=0&&!new[]{"stale","blocked","busy","missing","failed","changed","absent","off","error"}.Contains(body)){
                        t.buttons[index]++;t.active++;t.hours[DateTime.Now.Hour]++;
                    }
                });
            }
            byte[] data=Encoding.UTF8.GetBytes(body);
            byte[] header=Encoding.ASCII.GetBytes("HTTP/1.1 "+(status==200?"200 OK":status==409?"409 Conflict":"403 Forbidden")+"\r\nConnection: close\r\nContent-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; font-src data:; media-src 'self' blob:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\nContent-Type: "+(home?"text/html":"text/plain")+"; charset=utf-8\r\nCache-Control: no-store\r\nContent-Length: "+data.Length+"\r\n\r\n");
            stream.Write(header,0,header.Length);stream.Write(data,0,data.Length);
        }catch{}
    }
    static void Listen(){
        while(!done)try{var c=srv.AcceptTcpClient();ThreadPool.QueueUserWorkItem(x=>Serve(c));}catch{if(!done)Thread.Sleep(100);}
    }
    static void Exit(){
        DailyStats.Flush(true);UnbindMonitor();done=true;tray.Visible=false;token="";srv.Stop();
        try{if(serial!=""&&MatchesBinding(Device("reverse --list"),endpoint+" tcp:"+port))Device("reverse --remove "+endpoint);}catch{}
        tray.Dispose();
    }
    static string Status(){
        if(paused&&mode==1)return "Сон панели";
        if(mode==2)return "Установите DxE.apk";
        if(mode==3)return "USB-порт занят";
        if(mode==4)return "Оставьте один телефон";
        if(mode==0)return "Ожидание USB и отладки";
        return DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000?"Панель подключена":"Ожидание панели";
    }
    [STAThread]static void Main(string[] args){
        bool verify=args.Length==1&&args[0]=="--startup-check";
        string ns=verify?@"Local\DXE.Probe."+Guid.NewGuid().ToString("N")+".":@"Local\DXE.";
        StudioWindow.EnableDpi();
        Application.EnableVisualStyles();
        github=args.Length>=2&&args[0]=="--github"&&int.TryParse(args[1],out version)&&version>0;
        if(verify)github=true;
        if(github){
            string root=Directory.GetParent(folder.TrimEnd('\\')).FullName;
            adb=Path.Combine(root,"platform-tools","adb.exe");
            cache=Path.Combine(root,"packages");
        }
        RefreshHtml();
        if(verify&&html==""){Environment.ExitCode=10;return;}
        if(html==""){MessageBox.Show("Рядом с DeckApp.exe нужен файл panel.html.");return;}
        bool first;
        using(var sleepSignal=new EventWaitHandle(false,EventResetMode.AutoReset,ns+"Screen.Sleep"))
        using(var wakeSignal=new EventWaitHandle(false,EventResetMode.AutoReset,ns+"Screen.Wake"))
        using(var edit=new EventWaitHandle(false,EventResetMode.AutoReset,ns+"Edit.v2"))
        using(Mutex mutex=new Mutex(true,ns+"Window.v2",out first)){
            if(!first){edit.Set();return;}
            if(verify){
                Publish(DeckConfig.Initial(0));
                Games.Set(new GameData(),false);
            }else{
            if(!File.Exists(adb)){MessageBox.Show("Оставьте adb.exe и обе DLL рядом с DeckApp.exe.");return;}
            try{Publish(DeckConfig.Load(Array.IndexOf(args,"--work")>=0?0:1));}
            catch(Exception e){MessageBox.Show("Ошибка чтения профилей. "+e.Message);return;}
            DailyStats.Init(Path.Combine(Release.Root,"day-stats.json"),current.Collect);
            Games.Load();
            }
            bool managed=args.Length>=2&&args[0]=="--managed";
            var update=new EventWaitHandle(false,EventResetMode.AutoReset,ns+"Upgrade.v2");
            var tabs=new[]{
                new{Id="deck",Label="Пульт"},new{Id="ai",Label="Codex"},new{Id="game",Label="Game"},
                new{Id="art",Label="Заставка"},new{Id="analytics",Label="Аналитика"},new{Id="tracker",Label="Задачи"},
                new{Id="focus",Label="Фокус"},new{Id="panel",Label="Моя панель"},new{Id="health",Label="Сводка телефона"},new{Id="spaces",Label="Пространства Codex"}
            };
            var modes=new System.Collections.Generic.List<string>();
            foreach(var tab in tabs)modes.Add(tab.Id);
            foreach(int i in new[]{1,2,3,4,5,6})modes.Add("scene"+i);
            var switches=Array.ConvertAll(modes.ToArray(),n=>new EventWaitHandle(false,EventResetMode.AutoReset,ns+"Page."+n));
            settingsContext=new WindowsFormsSynchronizationContext();
            srv=new TcpListener(IPAddress.Loopback,0);srv.Start();
            port=((IPEndPoint)srv.LocalEndpoint).Port;
            Sample();new Thread(Listen){IsBackground=true}.Start();
            tray=new NotifyIcon{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),Text="TaktDex · USB",Visible=!verify};
            var menu=new ContextMenuStrip();
            var status=menu.Items.Add("TaktDex");status.Enabled=false;menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Настройки TaktDex…",null,(s,e)=>ShowEditor());
            menu.Items.Add("Конструктор…",null,(s,e)=>ShowEditor(12));
            menu.Items.Add("Пространства Codex…",null,(s,e)=>ShowEditor(13));
            menu.Items.Add("Игры…",null,(s,e)=>ShowEditor(1));
            menu.Items.Add("Смена режимов…",null,(s,e)=>ShowEditor(8));
            menu.Items.Add("Оформление…",null,(s,e)=>ShowEditor(5));
            var pages=new ToolStripMenuItem("Режим на телефоне");
            foreach(var tab in tabs){
                string id=tab.Id;
                pages.DropDownItems.Add(tab.Label,null,(s,e)=>Page(id));
            }
            menu.Items.Add(pages);
            var backgrounds=new ToolStripMenuItem("Быстрый выбор фона");
            Action fillScenes=()=>{
                while(backgrounds.DropDownItems.Count>0)backgrounds.DropDownItems[0].Dispose();
                for(int i=0;i<Scenes.Ids.Length;i++){
                    int id=Scenes.Ids[i];
                    backgrounds.DropDownItems.Add(Scenes.Names[i],null,(o,a)=>Page("scene"+id));
                }
                var cfg=Games.Copy();
                foreach(int n in new[]{3,6})if(!String.IsNullOrEmpty(cfg.FileFor(n))){
                    int id=n;
                    backgrounds.DropDownItems.Add(cfg.Label(id).Replace("&","&&"),null,(o,a)=>Page("scene"+id));
                }
            };
            backgrounds.DropDownOpening+=(s,e)=>fillScenes();
            backgrounds.DropDownItems.Add("…");
            menu.Items.Add(backgrounds);
            if(github){
                var releases=new ToolStripMenuItem("GitHub · TaktDex "+GitHubUpdates.Version(version));
                var stateInfo=releases.DropDownItems.Add("");stateInfo.Enabled=false;
                releases.DropDownOpening+=(s,e)=>stateInfo.Text=GitHubUpdates.Status;
                releases.DropDownItems.Add("Проверить сейчас",null,(s,e)=>GitHubUpdates.Check(cache,version,true));
                var later=new ToolStripMenuItem("Отложить до следующего запуска"){CheckOnClick=true};
                later.CheckedChanged+=(s,e)=>GitHubUpdates.Deferred=later.Checked;
                releases.DropDownItems.Add(later);
                menu.Items.Add(releases);
                var phone=new ToolStripMenuItem("Android · APK");
                var phoneInfo=phone.DropDownItems.Add("");phoneInfo.Enabled=false;
                phone.DropDownOpening+=(s,e)=>phoneInfo.Text=AndroidUpdate.Status;
                phone.DropDownItems.Add("Установить или обновить по USB",null,(s,e)=>{
                    if(mode==0||mode==4||String.IsNullOrEmpty(serial)){
                        tray.ShowBalloonTip(5000,"TaktDex","Подключите один телефон и разрешите отладку по USB.",ToolTipIcon.Info);
                        return;
                    }
                    AndroidUpdate.Requested=true;ThreadPool.QueueUserWorkItem(x=>Connect());
                });
                menu.Items.Add(phone);
            }
            if(managed){
                var updates=new ToolStripMenuItem("Обновления · сборка "+args[1]);
                var info=updates.DropDownItems.Add(UpdateStatus());info.Enabled=false;
                updates.DropDownOpening+=(s,e)=>info.Text=UpdateStatus();
                updates.DropDownItems.Add("Проверить сейчас",null,(s,e)=>Signal("Check"));
                menu.Items.Add(updates);
            }
            menu.Items.Add("Устройство…",null,(s,e)=>ShowEditor(6));
            menu.Items.Add("Восстановить связь",null,(s,e)=>Reconnect());
            menu.Items.Add("Журнал USB…",null,(s,e)=>{
                try{Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+UsbLog+"\""){UseShellExecute=false});}catch{}
            });
            menu.Items.Add("Разбудить панель",null,(s,e)=>WakePanel());
            menu.Items.Add("Погасить экран",null,(s,e)=>SleepPanel());
            awayPause=new ToolStripMenuItem("Пауза заставки на ПК"){CheckOnClick=true};
            awayPause.CheckedChanged+=(s,e)=>{AwayDesktop.Paused=awayPause.Checked;AwayDesktop.Reconfigure(current);};
            menu.Items.Add(awayPause);
            menu.Items.Add("Выход",null,(s,e)=>Application.Exit());
            tray.ContextMenuStrip=menu;
            tray.DoubleClick+=(s,e)=>ShowEditor();
            int tick=0;bool pending=false;
            DateTime restartAfter=DateTime.MinValue;
            var clipboardTimer=new System.Windows.Forms.Timer{Interval=320};
            clipboardTimer.Tick+=(s,e)=>{
                if(!paused&&!Workday.Silent&&!Transfers.Locked&&mode==1&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000)Transfers.Observe();
                else Transfers.Skip();
            };
            if(!verify)clipboardTimer.Start();
            var timer=new System.Windows.Forms.Timer{Interval=1000};
            timer.Tick+=(s,e)=>{
                if(verify){
                    timer.Stop();fillScenes();fillScenes();
                    Environment.ExitCode=pages.DropDownItems.Count==10&&backgrounds.DropDownItems.Count==4&&switches.Length==16?0:11;
                    Application.Exit();return;
                }
                if(edit.WaitOne(0))ShowEditor();
                if(sleepSignal.WaitOne(0))SleepPanel();
                if(wakeSignal.WaitOne(0))WakePanel();
                for(int i=0;i<switches.Length;i++)if(switches[i].WaitOne(0))Page(modes[i]);
                if(power.Tick(DateTime.UtcNow))SyncPower();
                if(tick%30==0&&!paused)ReadBattery();
                if(tick%300==10&&!paused)RefreshEnergy(0);
                if((managed||github)&&tick==0)Signal("Ready");
                if(github){
                    GitHubUpdates.Check(cache,version,false);
                    if(AndroidUpdate.Notify){
                        AndroidUpdate.Notify=false;
                        tray.ShowBalloonTip(8000,"TaktDex · Android",AndroidUpdate.Status,ToolTipIcon.Info);
                    }
                    if(GitHubUpdates.Restart&&!pending){
                        pending=true;
                        tray.ShowBalloonTip(8000,"TaktDex · Обновление","Обновление готово. Перезапуск через минуту, если настройки закрыты и игра не запущена.",ToolTipIcon.Info);
                        restartAfter=DateTime.UtcNow.AddMinutes(1);
                    }
                }
                if(managed&&update.WaitOne(0))pending=true;
                if(pending){
                    string block=GitHubUpdates.Block(github&&GitHubUpdates.Deferred,paused,
                        github&&current.WaitGame&&Games.InFocus,Application.OpenForms.Count!=0,
                        Interlocked.CompareExchange(ref busy,0,0)!=0,DateTime.UtcNow,restartAfter);
                    if(github)GitHubUpdates.Pending(block);
                    if(block.Length==0){
                        if(github)GitHubUpdates.Record("Restarting through installed launcher");
                        Environment.ExitCode=42;timer.Stop();Application.Exit();return;
                    }
                }
                if(tick%10==0)ThreadPool.QueueUserWorkItem(x=>DailyStats.Flush(false));
                GpuMeter.Retire();Sample();if(++tick%2==0){RefreshHtml();CheckConfig();}if(tick%4==0&&(activate||configPending||DateTime.UtcNow.Ticks-Interlocked.Read(ref last)>40000000))ThreadPool.QueueUserWorkItem(x=>Connect());
                status.Text=tray.Text="TaktDex · "+Status();
            };
            if(verify){Environment.ExitCode=12;timer.Interval=50;}
            else{AwayDesktop.Start();BindMonitor();Usb("Запуск TaktDex "+Version());QueueConnect();}
            timer.Start();
            if(Array.IndexOf(args,"--settings")>=0)ShowEditor();
            try{Application.Run();}finally{
                clipboardTimer.Dispose();Transfers.Clear();AwayDesktop.Stop();
                if(verify){done=true;srv.Stop();tray.Dispose();menu.Dispose();}else Exit();
                update.Dispose();foreach(var sw in switches)sw.Dispose();}
        }
    }
}
