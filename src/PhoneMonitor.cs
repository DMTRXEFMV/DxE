using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

public class MonitorOptions {
    public bool Enabled {get;set;}
    public bool Wake {get;set;}
    public bool ExitSleep {get;set;}
    public bool Lock {get;set;}
    public bool Suspend {get;set;}
    public bool ResumePage {get;set;}
    public bool DimIdle {get;set;}
    public int Day {get;set;}
    public int Night {get;set;}
    public int Disconnect {get;set;}
    public int OutsideSeconds {get;set;}
    public static readonly int[] Timeouts={10,30,60,120,300};
    public MonitorOptions(){Wake=ExitSleep=Lock=Suspend=ResumePage=DimIdle=true;Day=80;Night=20;Disconnect=30;OutsideSeconds=10;}
    public void Validate(){
        if(Day<5||Day>100||Night<5||Night>100||!new[]{15,30,60}.Contains(Disconnect)||!Timeouts.Contains(OutsideSeconds))
            throw new FormatException("Проверьте яркость и время ожидания.");
    }
    public int Brightness(int hour,bool warm){
        int value=hour>=22||hour<7?Night:Day;
        return warm?Math.Min(value,15):value;
    }
}
// Keep explicit sleep independent of Windows lock and suspend. Unlock must not override a manual pause.
internal class MonitorState {
    internal bool Manual,Locked,Suspended;
    internal bool Paused {get{return Manual||Locked||Suspended;}}
    internal DateTime LockDue=DateTime.MaxValue;
    internal void OnLock(DateTime now){LockDue=now.AddSeconds(15);}
    internal bool Tick(DateTime now){
        if(now<LockDue)return false;
        LockDue=DateTime.MaxValue;Locked=true;return true;
    }
    internal void Unlock(){LockDue=DateTime.MaxValue;Locked=false;}
}

// Launching the Activity does not prove that the WebView has loaded the panel.
internal sealed class PanelHandshake {
    long due;
    int attempts;
    internal void Reset(){attempts=0;due=0;}
    internal void Sent(long now){due=now+(12+attempts*8)*TimeSpan.TicksPerSecond;}
    internal bool Retry(long now,bool connected,bool mayWake){
        if(connected){Reset();return false;}
        if(!mayWake||due==0||now<due||attempts>=2)return false;
        attempts++;due=0;return true;
    }
}

// Start the timer when Windows actually requests the Android activity. A live
// tunnel can outlast the APK installer, a manual close or an Android restart.
internal sealed class PanelLaunch {
    long started=-1;
    internal int Attempts {get;private set;}
    internal void Reset(){started=-1;Attempts=0;}
    internal void Sent(long now){
        if(started<0){started=now;Attempts=0;}
        Attempts++;
    }
    internal double Ready(long now){
        if(started<0)return -1;
        double elapsed=(now-started)/(double)System.Diagnostics.Stopwatch.Frequency;
        started=-1;
        return elapsed;
    }
}

partial class DeckHost {
    static readonly PanelHandshake handshake=new PanelHandshake();
    static bool adbReady;
    static readonly object logGate=new object();
    static string usbState="";
    static readonly PanelLaunch launchTime=new PanelLaunch();
    static double connectionSeconds=-1;
    static long lastResponse;
    static int batteryTenths=-1000,batteryPercent=-1;
    internal static string AttemptResult(int count){
        return count<2?"Панель ответила":count==2?"Подключено со второй попытки":"Подключено · попыток "+count;
    }
    static void PanelReady(){
        lock(logGate){
            connectionSeconds=launchTime.Ready(System.Diagnostics.Stopwatch.GetTimestamp());
            if(connectionSeconds>0&&connectionSeconds<300)DailyStats.Count(d=>{d.boot+=(int)(connectionSeconds*1000);d.bootSamples++;});
            Usb("Панель ответила");
        }
    }
    internal static string UsbSummary(){
        lock(logGate){
            long when=Interlocked.Read(ref last);
            long previous=Math.Max(when,Interlocked.Read(ref lastResponse));
            string stage=paused?"Сон панели":usbState=="Панель ответила"&&DateTime.UtcNow.Ticks-when>TimeSpan.TicksPerSecond*5?"Нет ответа":usbState;
            if(stage=="Панель ответила")stage=AttemptResult(launchTime.Attempts);
            return (stage==""?"Проверка USB":stage)+(previous>0?"  ·  ответ "+new DateTime(previous,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss"):"")+
                   (connectionSeconds<0?"":"  ·  запуск "+connectionSeconds.ToString("0.#")+" с");
        }
    }
    internal static void Reconnect(){
        if(paused||power.Paused||done)return;
        Usb("Повторное подключение");
        activate=true;QueueConnect();
    }
    internal static readonly string UsbLog=Path.Combine(Release.Root,"usb.log");
    // Record state changes only. Never log command lines, device IDs or session keys.
    static void Usb(string state){
        lock(logGate){
            if(state==usbState)return;
            if(state.StartsWith("Запуск TaktDex")||state=="Повторное подключение"||state=="Пробуждение"||state=="Возобновление Windows"||
                state=="Туннель USB готов"&&(usbState=="Ожидание USB"||usbState=="Другое устройство"||usbState=="Ожидание разрешения USB"))
                {launchTime.Reset();connectionSeconds=-1;}
            usbState=state;
            try{
                Directory.CreateDirectory(Release.Root);
                if(File.Exists(UsbLog)&&new FileInfo(UsbLog).Length>128*1024)File.Copy(UsbLog,UsbLog+".previous",true);
                string msg=DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz")+"  "+state+Environment.NewLine;
                if(File.Exists(UsbLog)&&new FileInfo(UsbLog).Length>128*1024)File.WriteAllText(UsbLog,msg);
                else File.AppendAllText(UsbLog,msg);
            }catch{}
        }
    }
    static string BindingRecord(){
        return Path.Combine(Release.Root,"link-"+Download.Hash(Encoding.UTF8.GetBytes(serial)).Substring(0,24)+".txt");
    }
    internal static bool MatchesBinding(string list,string pair){
        return Regex.IsMatch(list,@"(?m)(?:^|[ \t])"+Regex.Escape(pair)+@"[ \t]*\r?$");
    }
    static bool ReclaimBinding(string list){
        // Reclaim only a tunnel previously created on this PC for this device after an unclean exit.
        try{
            int old;
            if(!Int32.TryParse(File.ReadAllText(BindingRecord()),out old)||old<1024||old>65535||
               !MatchesBinding(list,endpoint+" tcp:"+old))return false;
            if(System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==old))return false;
            if(!MatchesBinding(Device("reverse --list"),endpoint+" tcp:"+old))return false;
            Device("reverse --remove "+endpoint);Usb("Снят старый туннель TaktDex");return true;
        }catch{return false;}
    }
    static readonly MonitorState power=new MonitorState();
    static volatile bool paused,applied,canManage,forceWake,configPending;
    static volatile bool warm,canReport;
    internal static volatile EnergyHistory History;
    static EnergyHistory phoneLog;
    static EnergyHistory.Point liveReading;
    static readonly object meterGate=new object();
    static void UpdateMeter(EnergyHistory log,EnergyHistory.Point sample){
        lock(meterGate){
            if(log!=null)phoneLog=log;
            else liveReading=sample;
            if(phoneLog!=null)History=phoneLog.WithCurrent(liveReading);
        }
    }
    static int readingHistory;
    [StructLayout(LayoutKind.Sequential)]struct InputTime {public uint Size,Time;}
    [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref InputTime time);
    static bool PcIdle(){return PcIdleSeconds()>=300;}
    static uint PcIdleSeconds(){
        var e=new InputTime{Size=8};
        return GetLastInputInfo(ref e)?unchecked((uint)Environment.TickCount-e.Time)/1000U:0U;
    }
    internal static string EnergyStatus {get{
        if(mode!=1)return "Нет связи с телефоном";
        if(!canReport)return "Для журнала установите Android 2.5.0";
        if(paused)return "Сон панели · журнал обновится при пробуждении";
        if(History==null)return "Ожидание журнала Android";
        var rows=History.Samples;
        if(rows.Length==0)return "Нет данных · откройте панель на телефоне";
        return "Замер "+DateTimeOffset.FromUnixTimeSeconds(rows[rows.Length-1].At).LocalDateTime.ToString("dd.MM · HH:mm");
    }}
    internal static void RefreshEnergy(int delay){
        if(!canReport||mode!=1||paused||Interlocked.Exchange(ref readingHistory,1)!=0)return;
        ThreadPool.QueueUserWorkItem(x=>{
            try{
                if(delay>0)Thread.Sleep(delay);
                if(done||paused||mode!=1||!canReport)return;
                string dump=Shell("dumpsys activity "+pkg+"/.Panel dxe-energy");
                var parsed=EnergyHistory.Parse(dump,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                if(parsed.Samples.Length>0||History==null)UpdateMeter(parsed,null);
            }catch{}finally{Interlocked.Exchange(ref readingHistory,0);}
        });
    }
    static volatile string detail="Ожидание устройства",powerMessage="",model="";
    static int pollBusy;
    static MonitorOptions Options { get{return current==null?new MonitorOptions():current.Monitor;} }
    static bool MonitorOn {get{return Options.Enabled&&canManage;}}
    internal static string PhoneInfo {get{return mode!=1?"Ожидание устройства по USB":detail;}}
    static int DailyBrightness(){
        var c=current;int hour=DateTime.Now.Hour;
        int night=c==null?22:c.Days[c.Active].Night;
        return Options.Brightness(hour<7||hour>=night?22:12,warm);
    }
    internal static string MonitorInfo {get{
        if(mode!=1)return "Подключите один телефон по USB";
        if(!canManage)return "Для управления экраном установите TaktDex для Android 2.4.0 или новее";
        if(powerMessage!="")return powerMessage;
        if(!Options.Enabled)return "Режим «Монитор» выключен";
        if(!applied)return "Проверка настроек телефона…";
        return paused?"Сон панели · подсветка гаснет по тайм-ауту Android":
            "Монитор · заданная яркость "+DailyBrightness()+"%"+(warm?" · нагрев, яркость снижена":" · подключён по USB");
    }}
    internal static string DisplayKey(){
        string id=serial;return id.Length==0?"default":Download.Hash(Encoding.UTF8.GetBytes(Environment.MachineName+"|"+id)).Substring(0,24);
    }
    static string PowerJson(){
        var o=Options;
        return new JavaScriptSerializer().Serialize(new{display=PanelDisplay.Current(current,DisplayKey()).Public(),enabled=MonitorOn,asleep=paused,restore=o.ResumePage,
            brightness=DailyBrightness(),loss=o.Disconnect,hot=warm,temp=Volatile.Read(ref batteryTenths),
            idle=o.DimIdle&&MonitorOn&&PcIdle(),idleFor=PcIdleSeconds()});
    }
    static string BackupName(){
        return Path.Combine(Release.Root,"monitor-"+Download.Hash(Encoding.UTF8.GetBytes(serial)).Substring(0,24)+".txt");
    }
    static string Shell(string args){return (InstallCommand("shell "+args,3500)??"").Trim();}
    static bool SetCharging(int value){
        string option=value==0?"false":value==7?"true":value==1?"ac":value==2?"usb":value==4?"wireless":null;
        if(option!=null)Shell("svc power stayon "+option);
        else Shell("settings put global stay_on_while_plugged_in "+value);
        return Shell("settings get global stay_on_while_plugged_in")==value.ToString(CultureInfo.InvariantCulture);
    }
    static void ConfigureMonitor(){
        configPending=false;applied=false;powerMessage="";
        if(!canManage||String.IsNullOrEmpty(serial))return;
        try{
            string backup=BackupName();
            if(!Options.Enabled&&!File.Exists(backup))return;
            int stay,idle;
            if(!Int32.TryParse(Shell("settings get global stay_on_while_plugged_in"),out stay)||stay<0||stay>15||
               !Int32.TryParse(Shell("settings get system screen_off_timeout"),out idle)||idle<=0)
                throw new IOException();
            if(Options.Enabled){
                if(!File.Exists(backup)){
                    Directory.CreateDirectory(Release.Root);
                    File.WriteAllText(backup,stay+" "+idle);
                }
                if(stay!=0&&!SetCharging(0))throw new IOException();
                int target=Options.OutsideSeconds*1000;
                string value=target.ToString(CultureInfo.InvariantCulture);
                if(idle!=target)Shell("settings put system screen_off_timeout "+value);
                if(Shell("settings get system screen_off_timeout")!=value)throw new IOException();
                // Keep the original two-field backup readable by previous releases.
                string appliedFile=backup+".timeout";
                if(!File.Exists(appliedFile)||File.ReadAllText(appliedFile)!=value)File.WriteAllText(appliedFile,value);
                applied=true;
            }else{
                var old=File.ReadAllText(backup).Split(' ');
                int saved,savedTimeout;
                if(old.Length!=2||!int.TryParse(old[0],out saved)||!int.TryParse(old[1],out savedTimeout)||saved<0||saved>15||savedTimeout<=0)
                    throw new IOException();
                int managedTimeout=10000;
                string appliedFile=backup+".timeout";
                if(File.Exists(appliedFile)&&!int.TryParse(File.ReadAllText(appliedFile),out managedTimeout))throw new IOException();
                if(idle==managedTimeout&&savedTimeout!=idle)Shell("settings put system screen_off_timeout "+savedTimeout);
                if(stay==0&&saved!=stay&&!SetCharging(saved))throw new IOException();
                if(idle==managedTimeout&&Shell("settings get system screen_off_timeout")!=old[1])throw new IOException();
                File.Delete(appliedFile);
                File.Delete(backup);powerMessage="Исходные настройки сна восстановлены";
            }
        }catch{powerMessage="Не удалось настроить тайм-аут сна. Проверьте разрешения Android.";}
    }
    static void PulseWake(){
        // MIUI may reject synthetic key events. A brief charging policy change uses the Android power service.
        if(!applied||!MonitorOn||paused)return;
        if(Shell("dumpsys power").Contains("mWakefulness=Awake"))return;
        if(Shell("settings get global stay_on_while_plugged_in")!="0")return;
        try{Shell("svc power stayon usb");}
        finally{if(!SetCharging(0)){applied=false;powerMessage="Проверьте настройку «Не выключать экран при зарядке»";}}
    }
    static int BatteryValue(string text,string field){
        var m=Regex.Match(text,@"(?m)^\s*"+field+@":\s*(-?\d+)\s*$");
        int n;return m.Success&&int.TryParse(m.Groups[1].Value,out n)?n:Int32.MinValue;
    }
    static void ReadBattery(){
        if(mode!=1||String.IsNullOrEmpty(serial)||Interlocked.Exchange(ref pollBusy,1)!=0)return;
        ThreadPool.QueueUserWorkItem(x=>{
            try{
                if(model=="")model=Shell("getprop ro.product.model");
                string dump=Shell("dumpsys battery");
                int level=BatteryValue(dump,"level"),scale=BatteryValue(dump,"scale"),temp=BatteryValue(dump,"temperature"),status=BatteryValue(dump,"status");
                string charge=level>=0&&scale>0?Math.Round(100.0*level/scale)+"%":"—";
                bool temperature=temp>=-500&&temp<=1100;
                Volatile.Write(ref batteryTenths,temperature?temp:-1000);
                Volatile.Write(ref batteryPercent,level>=0&&level<=scale&&scale>0?(int)Math.Round(100.0*level/scale):-1);
                if(canReport&&!paused&&level>=0&&level<=scale&&scale>0&&
                   DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<50000000&&dump.Contains("USB powered: true")){
                    UpdateMeter(null,new EnergyHistory.Point{At=DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                        Level=(int)Math.Round(100.0*level/scale),Temp=temperature?temp:-1000,
                        Plug=2,Screen=1,Link=1,Continuous=true});
                }
                bool hot=temperature&&(temp>=420||warm&&temp>=400);
                if(!warm&&hot&&Options.Enabled&&tray!=null)tray.ShowBalloonTip(6000,"TaktDex · Нагрев батареи","Яркость панели снижена до 15% или ниже.",ToolTipIcon.Warning);
                warm=hot;
                detail=(model=="M2006C3LG"?"Redmi 9A":model)+"     ·     "+charge+"     ·     "+
                    (temperature?(temp/10.0).ToString("0.#")+" °C":"—")+"     ·     "+
                    (status==5?"Заряжен":status==2?"Заряжается":status==3?"От батареи":status==4?"Зарядка приостановлена":"USB");
            }catch{detail="Нет данных батареи";}finally{Interlocked.Exchange(ref pollBusy,0);}
        });
    }
    static void QueueConnect(){ThreadPool.QueueUserWorkItem(x=>Connect());}
    static void Standby(bool sync){
        if(!MonitorOn||mode!=1||String.IsNullOrEmpty(token))return;
        Workday.Disconnect(true);paused=true;PurgeTransfers();page="";
        var id=token;
        Action request=()=>{
            try{
                if(paused&&id==token&&DateTime.UtcNow.Ticks-Interlocked.Read(ref last)<80000000)
                    InstallCommand("shell am start -n "+pkg+"/.Panel --es session "+id+" --ez rest true",1800);
            }catch{}
        };
        if(sync)request();else ThreadPool.QueueUserWorkItem(x=>request());
    }
    static void SyncPower(){
        if(power.Paused){if(!paused)Standby(false);}
        else if(paused)WakePanel();
    }
    internal static void WakePanel(){WakePanel(true);}
    static void WakePanel(bool resetPage){
        power.Manual=false;
        if(power.Locked||power.Suspended)return;
        paused=false;forceWake=true;activate=true;Usb("Пробуждение");if(resetPage)page="";QueueConnect();
    }
    internal static void SleepPanel(){
        if(!MonitorOn||mode!=1){powerMessage="Включите «Монитор» и сохраните настройки";return;}
        power.Manual=true;SyncPower();
    }
    internal static void RebootPhone(){
        if(mode!=1||serial=="")return;
        if(MessageBox.Show("Перезагрузить подключённый телефон? Сохраните изменения в других приложениях.","TaktDex",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        ThreadPool.QueueUserWorkItem(x=>{try{InstallCommand("reboot",4000);}catch{}});
    }
    static void OnSettings(DeckConfig old,DeckConfig data){
        if(old!=null&&old.Monitor.Lock&&!data.Monitor.Lock){power.Unlock();SyncPower();}
        if(old==null||old.Monitor.Enabled!=data.Monitor.Enabled||data.Monitor.Enabled&&(!applied||old.Monitor.OutsideSeconds!=data.Monitor.OutsideSeconds)){
            configPending=true;
            if(old!=null){
                if(!data.Monitor.Enabled){power.Manual=power.Suspended=false;power.Unlock();paused=false;}
                activate=true;forceWake=true;QueueConnect();
            }
        }
    }
    static void PurgeTransfers(){
        if(settingsContext!=null)settingsContext.Post(_=>Transfers.Clear(),null);
    }
    static void LockEvent(object sender,SessionSwitchEventArgs e){
        AwayDesktop.Reset();
        if(e.Reason==SessionSwitchReason.SessionLock){Transfers.Locked=true;PurgeTransfers();}
        if(e.Reason==SessionSwitchReason.SessionUnlock)Transfers.Locked=false;
        if(e.Reason==SessionSwitchReason.SessionLock||e.Reason==SessionSwitchReason.SessionUnlock)
            Workday.Presence(true,e.Reason==SessionSwitchReason.SessionLock,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        if(!Options.Enabled)return;
        if(e.Reason==SessionSwitchReason.SessionLock&&Options.Lock)power.OnLock(DateTime.UtcNow);
        if(e.Reason==SessionSwitchReason.SessionUnlock){power.Unlock();SyncPower();}
    }
    static void PowerEvent(object sender,PowerModeChangedEventArgs e){
        if(e.Mode==PowerModes.StatusChange)return; // Presence continues while AC status settles. Check() enforces AC.
        AwayDesktop.Reset();
        if(!Options.Enabled||!Options.Suspend)return;
        if(e.Mode==PowerModes.Suspend){Usb("Сон Windows");power.Suspended=true;Standby(true);}
        else if(e.Mode==PowerModes.Resume){adbReady=false;Usb("Возобновление Windows");power.Suspended=false;if(!power.Paused)WakePanel();}
    }
    static void Ending(object sender,SessionEndingEventArgs e){
        if(!e.Cancel&&Options.ExitSleep)Standby(true);
    }
    static void BindMonitor(){
        SystemEvents.SessionSwitch+=LockEvent;SystemEvents.PowerModeChanged+=PowerEvent;SystemEvents.SessionEnding+=Ending;
    }
    static void UnbindMonitor(){
        SystemEvents.SessionSwitch-=LockEvent;SystemEvents.PowerModeChanged-=PowerEvent;SystemEvents.SessionEnding-=Ending;
        if(Environment.ExitCode!=42&&Options.ExitSleep&&!paused)Standby(true);
    }
}
