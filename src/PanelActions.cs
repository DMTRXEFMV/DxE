using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using Microsoft.Win32;

public sealed class GestureLayer {
    public string[] Hand {get;set;}
    public string[] OnlyIn {get;set;}
    public GestureLayer(){Hand=new[]{"","","",""};OnlyIn=new[]{"","","",""};}
}
public sealed class PanelBindings {
    public int MappingVersion {get;set;}
    public GestureLayer[] Layers {get;set;}
    internal static readonly string[] ContextNames={"Windows","Codex","YouTube","Игры"};
    internal static readonly string[] VideoKeys={"ytplay","ytnext","ytfull"};
    internal static readonly string[] GameKeys={"slot1","slot2","slot3","slot4","slot5","slot6"};
    internal string Action(int layer,int i){
        return layer==0||Layers[layer-1].Hand[i]==""?Hand[i]:Layers[layer-1].Hand[i];
    }
    internal string Filter(int layer,int i){
        return layer==0||Layers[layer-1].Hand[i]==""?OnlyIn[i]:Layers[layer-1].OnlyIn[i];
    }
    public string[] Quick {get;set;}
    public string[] Hand {get;set;}
    public string[] OnlyIn {get;set;}
    public string Favorite {get;set;}
    public bool InGames {get;set;}
    public bool RequirePalm {get;set;}
    public PanelBindings(){
        Layers=new[]{new GestureLayer(),new GestureLayer(),new GestureLayer()};
        Quick=new[]{"capture","players"};Hand=new[]{"waiting","mute","capture","recent"};
        OnlyIn=new[]{"","","",""};
    }
    internal static readonly string[] Ids={"off","capture","delay","players","play","mute","waiting","recent","favorite","deck","ai","tracker","calc","downloads","calendar","mic","ribbon","templates","queue","previous","shots"};
    internal static readonly string[] Titles={"Отключено","Скрин","Скрин · 3 с","Плеер","Пуск / пауза","Звук","Ждут меня","Окна","Мой чат","Пульт","Codex","Задачи","Калькулятор","Загрузки","Календарь","Микрофон","Шторка","Шаблоны","Следующая","Назад в чат","Снимки"};
    internal static bool ValidId(string id){return Ids.Contains(id)||Regex.IsMatch(id??"",@"\Atile[0-8]\z");}
    internal static string Title(string id,Tile[] tiles){
        if(id=="")return "Как в Windows";
        if(id=="ytplay")return "YouTube · Пауза";
        if(id=="ytnext")return "Следующее видео";
        if(id=="ytfull")return "На весь экран";
        if(GameKeys.Contains(id))return "Кнопка игры "+id[4];
        int i=Array.IndexOf(Ids,id);
        return i>=0?Titles[i]:tiles[id[4]-'0'].Name;
    }
    internal void Validate(){
        if(Quick==null||Quick.Length!=2||Hand==null||Hand.Length!=4||OnlyIn==null||OnlyIn.Length!=4||
           Quick.Concat(Hand).Any(a=>!ValidId(a))||OnlyIn.Any(x=>x==null||x.Length>100||x.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0))
            throw new FormatException("Проверьте кнопки, жесты и имена процессов без путей.");
        if(MappingVersion==0){
            if(Hand[0]=="capture"&&Hand[2]=="waiting"){
                Hand[0]="waiting";Hand[2]="capture";
                var tmp=OnlyIn[0];OnlyIn[0]=OnlyIn[2];OnlyIn[2]=tmp;
            }
            MappingVersion=1;
        }
        if(Layers==null||Layers.Length!=3)throw new FormatException("Проверьте наборы жестов.");
        for(int i=0;i<3;i++){
            var layer=Layers[i];
            if(layer==null||layer.Hand==null||layer.Hand.Length!=4||layer.OnlyIn==null||layer.OnlyIn.Length!=4||
                layer.Hand.Any(a=>a!=""&&!ValidId(a)&&!(i==1&&VideoKeys.Contains(a))&&!(i==2&&GameKeys.Contains(a)))||
                layer.OnlyIn.Any(x=>x==null||x.Length>100||x.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0))
                throw new FormatException("Проверьте жесты и фильтры для "+ContextNames[i+1]+".");
        }
    }
    internal object Public(Tile[] tiles){
        return new{quick=Quick,hand=Hand,labels=Quick.Concat(Hand).Select(k=>Title(k,tiles)).ToArray(),games=InGames,direct=!RequirePalm};
    }
}
internal static class PanelActions {
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr handle,out uint id);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]static extern void keybd_event(byte key,byte scan,uint flag,UIntPtr info);
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder name,int len);
    [StructLayout(LayoutKind.Sequential)]struct Rect {internal int x,y,r,b;}
    static readonly object gate=new object();
    static long lastShot,lastHand;
    internal static volatile int openedMs;
    static IntPtr shot,scopeWindow;
    static uint scopePid;
    static int scopeLayer;
    static string scope="";
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder name,int len);
    internal static int Classify(string app,string caption,bool game){
        if(game)return 3;
        var name=Games.Normal(app??"").ToLowerInvariant();
        if(name=="codex")return 1;
        if(new[]{"chrome","msedge","firefox","opera","browser","brave","vivaldi"}.Contains(name)&&
            Regex.IsMatch(caption??"",@"(?:^| - | · |\) )YouTube(?: Music)?(?:$| - | — | – | · )",RegexOptions.IgnoreCase))return 2;
        return 0;
    }
    static int Layer(IntPtr h,string app){
        var caption=new StringBuilder(1024);
        GetWindowText(h,caption,caption.Capacity);
        return Classify(app,caption.ToString(),Games.IsGame(app));
    }
    static readonly Queue<string[]> history=new Queue<string[]>();
    internal static string[][] History(){lock(gate)return history.Reverse().ToArray();}
    internal static void Record(int i,string action,int ms,string result){
        if(i<0||i>3)return;
        DailyStats.Gesture(i,ms,result);
        lock(gate){
            string state;
            switch(result){
                case "busy":state="Занято";break;
                case "stale":state="Окно или пауза";break;
                case "off":state="Отключено";break;
                case "blocked":state="Запрещено";break;
                case "absent":case "changed":case "failed":state="Сбой";break;
                case "wrong":state="Другая рука";break;
                case "zone":state="Вне рамки";break;
                case "distance":state="Расстояние";break;
                case "two":state="Две руки";break;
                case "moved":state="Смещение";break;
                case "weak":state="Неуверенно";break;
                case "other":case "none":state="Отмена";break;
                case "ok":state="Выполнено";break;
                case "shot":state="Вызвано";break;
                default:state="Передано";break;
            }
            history.Enqueue(new[]{DateTime.Now.ToString("HH:mm:ss"),new[]{"V","Кулак","Указат.","Большой"}[i],
                action,ms+" мс",state});
            while(history.Count>30)history.Dequeue();
        }
    }

    internal static int Hotkey(){
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\SkillBrains\Lightshot")){
                if(key==null||(int)key.GetValue("Hotkey_main_enabled",0)!=1)return 0;
                int vk=(int)key.GetValue("Hotkey_main_vk",0),mod=(int)key.GetValue("Hotkey_main_mod",0);
                if(mod<0||mod>7||!(vk>=112&&vk<=123||vk==44||mod!=0&&vk>=65&&vk<=90))return 0;
                return vk+(mod<<8);
            }
        }catch{return 0;}
    }
    internal static string KeyName(int key){
        return key==0?"Не настроено":((key&512)!=0?"Ctrl+":"")+((key&256)!=0?"Alt+":"")+((key&1024)!=0?"Shift+":"")+
            ((key&255)==44?"PrtSc":((System.Windows.Forms.Keys)(key&255)).ToString());
    }
    static bool Running(){
        var procs=Process.GetProcessesByName("Lightshot");bool active=false;
        foreach(var p in procs)using(p)try{if(!p.HasExited)active=true;}catch{}
        return active;
    }
    internal static string Status(int expected){
        int now=Hotkey();
        return !Running()?"Запустите Lightshot":now==0?"Проверьте клавишу области в Lightshot":expected!=0&&expected!=now?"Изменено на "+KeyName(now)+" · подтвердите в TaktDex":"Lightshot · "+KeyName(now);
    }
    static string App(IntPtr h){
        try{uint id;GetWindowThreadProcessId(h,out id);using(var p=Process.GetProcessById((int)id))return p.ProcessName;}catch{return "";}
    }
    static bool ShotWindow(IntPtr h){
        Rect r;var cls=new StringBuilder(128);GetClassName(h,cls,128);
        // Lightshot 5.5 uses a fullscreen dialog. A save/settings dialog must never match.
        if(cls.ToString()!="#32770"||!GetWindowRect(h,out r)||!"Lightshot".Equals(App(h),StringComparison.OrdinalIgnoreCase))return false;
        var screen=System.Windows.Forms.Screen.FromHandle(h).Bounds;
        return r.x<=screen.Left+2&&r.y<=screen.Top+2&&r.r>=screen.Right-2&&r.b>=screen.Bottom-2;
    }
    internal static bool SelectingLightshot(){
        return ShotWindow(GetForegroundWindow());
    }
    static bool Overlay(){
        var h=GetForegroundWindow();
        if(!ShotWindow(h)){shot=IntPtr.Zero;return false;}
        if(shot==IntPtr.Zero&&lastShot!=0&&Now-lastShot<4000)shot=h;
        return shot==h;
    }
    static long Now {get{return Stopwatch.GetTimestamp()*1000L/Stopwatch.Frequency;}}
    internal static bool Paste(){return Keys(512+86);}
    static bool Keys(int key){
        if(new[]{16,17,18,91,92,key&255}.Any(k=>(GetAsyncKeyState(k)&0x8000)!=0))return false;
        var seq=new List<byte>();
        if((key&512)!=0)seq.Add(17);
        if((key&256)!=0)seq.Add(18);
        if((key&1024)!=0)seq.Add(16);
        seq.Add((byte)(key&255));
        foreach(byte k in seq)keybd_event(k,0,0,UIntPtr.Zero);
        seq.Reverse();foreach(byte k in seq)keybd_event(k,0,2,UIntPtr.Zero);
        return true;
    }
    internal static string Capture(int expected){
        lock(gate){
            int hot=Hotkey();
            if(hot==0||!Running())return "absent";
            if(hot!=expected)return "changed";
            if(Now-lastShot<1600||ShotWindow(GetForegroundWindow())||!Keys(hot))return "busy";
            lastShot=Now;openedMs=0;shot=IntPtr.Zero;Transfers.Arm();
            long start=lastShot;
            System.Threading.ThreadPool.QueueUserWorkItem(_=>{
                for(int i=0;i<80;i++){
                    System.Threading.Thread.Sleep(25);
                    lock(gate){
                        if(lastShot!=start)return;
                        if(Overlay()){openedMs=(int)(Now-start);return;}
                    }
                }
            });
            return "shot";
        }
    }
    // Opaque, short-lived tickets. Consume before dispatch and never replay on reconnect.
    sealed class Ticket {internal long At;internal IntPtr Window;internal string Rev;internal uint Pid;internal int Layer;}
    static readonly Dictionary<string,Ticket> tickets=new Dictionary<string,Ticket>();
    internal static void Clear(){lock(gate){tickets.Clear();}}
    // The phone chooses an index, never an arbitrary key sequence.
    internal static string Program(string process,int layer){
        string app=Games.Normal(process??"").ToLowerInvariant();
        if(layer==2)return "youtube";
        if(app.StartsWith("1cv8",StringComparison.Ordinal))return "1c";
        if(new[]{"chrome","msedge","firefox","brave","browser","opera","vivaldi"}.Contains(app))return "chrome";
        return new[]{"codex","code","excel","explorer","telegram"}.Contains(app)?app:"";
    }
    static readonly Dictionary<string,int[]> Commands=new Dictionary<string,int[]>{
        {"codex",new[]{0,0,0,0,0,512+78,0,0}},
        {"chrome",new[]{256+37,512+84,116,256+39,512+70,512+87,1536+84,512+76}},
        {"code",new[]{1536+80,512+192,116,1280+70,512+70,512+79,512+83,1536+69}},
        {"1c",new[]{512+70,116,512+80,45,0,113,512+83,27}},
        {"excel",new[]{256+187,1536+76,512+70,512+256+86,512+49,512+83,512+78,113}},
        {"explorer",new[]{256+37,1536+78,1536+67,113,512+70,256+38,256+39,512+78}},
        {"telegram",new[]{512+70,512+34,512+79,512+33,0,0,0,27}},
        {"youtube",new[]{75,74,76,67,38,40,70,77}}
    };
    internal static string ProgramAction(string rev,string key,string program,int n){
        lock(gate){
            Ticket t;uint pid;IntPtr h=GetForegroundWindow();GetWindowThreadProcessId(h,out pid);
            if(!tickets.TryGetValue(key,out t)||t.Rev!=rev||Now-t.At>4000||h==IntPtr.Zero||h!=t.Window||pid!=t.Pid||
                    n<0||n>7||!Commands.ContainsKey(program))return "stale";
            tickets.Remove(key);
            var app=App(h);
            if(Program(app,Layer(h,app))!=program||GetForegroundWindow()!=h||Overlay()||Transfers.Locked)return "focus";
            if(program=="1c"&&n==4)return Launch.Run(DeckConfig.Builtin("calc"))?"ok":"failed";
            int hotkey=Commands[program][n];
            return hotkey!=0&&Keys(hotkey)?"ok":"busy";
        }
    }
    internal static object State(DeckConfig cfg,string revision){
        lock(gate){
            long now=Now;var h=GetForegroundWindow();uint pid;GetWindowThreadProcessId(h,out pid);
            var app=App(h);int layer=Layer(h,app);
            if(scope==""||h!=scopeWindow||pid!=scopePid||scopeLayer!=layer){
                scope=Guid.NewGuid().ToString("N");scopeWindow=h;scopePid=pid;scopeLayer=layer;tickets.Clear();
            }
            var map=cfg.Bindings[cfg.Active];
            var labels=Enumerable.Range(0,4).Select(n=>PanelBindings.Title(map.Action(layer,n),cfg.Profiles[cfg.Active])).ToArray();
            foreach(string k in tickets.Where(t=>now-t.Value.At>4900||t.Value.Window!=h||t.Value.Pid!=pid||t.Value.Rev!=revision).Select(t=>t.Key).ToArray())tickets.Remove(k);
            if(tickets.Count>=24)tickets.Clear();
            string nonce=Guid.NewGuid().ToString("N");tickets.Add(nonce,new Ticket{At=now,Window=h,Pid=pid,Rev=revision,Layer=layer});
            int hot=Hotkey();bool changed=hot!=cfg.ShotKey;
            return new{nonce=nonce,scope=scope,program=Program(app,layer),layer=layer,labels=labels,capture=Overlay(),changed=changed,openedMs=openedMs,ready=hot!=0&&!changed&&Running(),playing=Players.Playing};
        }
    }
    internal static string EventTitle(DeckConfig cfg,string key,int i){
        lock(gate){
            Ticket t;
            if(!tickets.TryGetValue(key,out t))return "—";
            string id=cfg.Bindings[cfg.Active].Action(t.Layer,i);
            return id.StartsWith("tile")?"Кнопка "+(id[4]-'0'+1):PanelBindings.Title(id,cfg.Profiles[cfg.Active]);
        }
    }
    internal static string Resolve(DeckConfig cfg,string rev,string nonce,string command,int repeat=1500){
        lock(gate){
            Ticket ticket;
            if(!tickets.TryGetValue(nonce,out ticket))return "stale";
            tickets.Remove(nonce);long now=Now;
            if(now-ticket.At>4900||ticket.Rev!=rev)return "stale";
            if(command=="copy"||command=="save"||command=="cancel"){
                if(!Overlay()||shot!=ticket.Window||GetForegroundWindow()!=shot)return "stale";
                if(!Keys(command=="cancel"?27:512+(command=="copy"?67:83)))return "busy";
                if(command!="copy")Transfers.Disarm();
                shot=IntPtr.Zero;lastShot=0;return "ok";
            }
            if(Overlay())return "busy";
            var map=cfg.Bindings[cfg.Active];string id;
            if(command=="timer"){

                id="capture";
            }else if(command.StartsWith("hand",StringComparison.Ordinal)){
                int i=command[4]-'0';uint pid;
                var h=GetForegroundWindow();GetWindowThreadProcessId(h,out pid);
                if(ticket.Window!=h||ticket.Pid!=pid||h==IntPtr.Zero||now-lastHand<Math.Max(500,Math.Min(3000,repeat)))return "stale";
                string app=App(h);
                int layer=Layer(h,app);
                if(layer!=ticket.Layer||GetForegroundWindow()!=h)return "stale";
                if(app==""||(!map.InGames&&layer==3)||!Matches(map.Filter(layer,i),app))return "blocked";
                lastHand=now;id=map.Action(layer,i);
                if(PanelBindings.GameKeys.Contains(id))return layer==3&&Games.GestureSlot(id[4]-'1')?"ok":"blocked";
                if(PanelBindings.VideoKeys.Contains(id)){
                    if(layer!=2||GetForegroundWindow()!=h||Layer(h,app)!=2)return "blocked";
                    return Keys(id=="ytplay"?75:id=="ytfull"?70:1024+78)?"ok":"busy";
                }
            }else id=map.Quick[command[5]-'0'];
            if(id=="capture")return Capture(cfg.ShotKey);
            return id;
        }
    }
    internal static bool Matches(string filter,string app){
        return String.IsNullOrWhiteSpace(filter)||String.Equals(Games.Normal(filter.Trim()),Games.Normal(app),StringComparison.OrdinalIgnoreCase);
    }
}
