using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Monotonic state machine. A stale packet must never hide an already restored desktop.
internal sealed class PresenceLease {
    long sequence=-1,beat=-10000;
    bool seen,blocked;
    internal bool Visible {get;private set;}
    internal bool Expired(long time){return time-beat>=6000;}
    internal void Reset(){seen=false;blocked=false;Visible=false;}
    internal void Cancel(){blocked=true;Visible=false;}
    internal void Suspend(){Visible=false;}
    internal bool Armed {get{return seen;}}
    internal bool Dismissed {get{return blocked;}}
    internal bool Step(long serial,int state,int seconds,long now,int delay,long idle,bool eligible){
        if(serial<=sequence&&!Expired(now))return false;
        if(Expired(now))Reset();
        sequence=serial;beat=now;
        if(state==0){Reset();return true;}
        if(state==1){seen=true;blocked=false;Visible=false;return true;}
        if(!eligible){Suspend();return true;}
        if(Visible&&idle<600)Cancel();
        if(seen&&!blocked&&seconds>=delay&&idle>=Math.Max(delay,5)*1000L)Visible=true;
        return true;
    }
}

internal static partial class AwayDesktop {
    // The Windows Photos screen saver stores its folder as a shell item ID list.
    // Read the folder, never launch an executable from a registry value.
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern bool SHGetPathFromIDListW([In] byte[] id,StringBuilder path);
    internal static bool ValidIdList(byte[] raw){
        if(raw==null||raw.Length<4||raw.Length>16384)return false;
        for(int i=0;i<raw.Length-1;){
            int n=BitConverter.ToUInt16(raw,i);
            if(n==0)return i!=0&&i==raw.Length-2;
            if(n<3||i+n>raw.Length-2)return false;
            i+=n;
        }
        return false;
    }
    static string Photos(out bool shuffle,out int duration){
        shuffle=false;duration=10000;
        const string desktop=@"HKEY_CURRENT_USER\Control Panel\Desktop";
        const string prefs=@"HKEY_CURRENT_USER\Software\Microsoft\Windows Photo Viewer\Slideshow\Screensaver";
        var saver=(Registry.GetValue(desktop,"SCRNSAVE.EXE","") as string??"").Trim(' ','"');
        if(!String.Equals(Path.GetFileName(saver),"PhotoScreensaver.scr",StringComparison.OrdinalIgnoreCase))return null;
        string text=Registry.GetValue(prefs,"EncryptedPIDL","") as string;
        if(String.IsNullOrEmpty(text)||text.Length>24000)return null;
        var raw=Convert.FromBase64String(text);
        var name=new StringBuilder(260);
        if(!ValidIdList(raw)||!SHGetPathFromIDListW(raw,name))return null;
        string dir=name.ToString();
        if(dir.Length<3||dir[1]!=':'||dir[2]!='\\'||new DriveInfo(dir.Substring(0,3)).DriveType!=DriveType.Fixed)return null;
        if(!Directory.Exists(dir)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return null;
        shuffle=Convert.ToInt32(Registry.GetValue(prefs,"Shuffle",0))!=0;
        int speed=Convert.ToInt32(Registry.GetValue(prefs,"Speed",0));
        duration=speed==1?7000:speed==2?3000:10000;
        return dir;
    }
    [StructLayout(LayoutKind.Sequential)]struct Input {internal uint size,tick;}
    [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref Input input);
    [DllImport("kernel32.dll")]static extern uint SetThreadExecutionState(uint flags);
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    static readonly PresenceLease lease=new PresenceLease();
    static long Now {get{return Stopwatch.GetTimestamp()*1000/Stopwatch.Frequency;}}
    static readonly List<HwndSource> surfaces=new List<HwndSource>();
    static Dispatcher dispatcher;
    static bool power,preview;
    static long deadline;
    static uint baseline;
    static string topology;
    internal static volatile bool Paused;
    internal static volatile string Status="Ожидание камеры";
    static volatile DeckConfig settings;
    internal static bool NeedsProgram {get{var cfg=settings;return cfg!=null&&cfg.PcAway&&!String.IsNullOrWhiteSpace(cfg.PcAwaySkip);}}
    static int signals,departures,shows,restores;
    static bool lastAway;
    // Optional on-device diagnostics for a test session. Overwrite counts only.
    static void Snapshot(){
        try{
            if(Environment.GetEnvironmentVariable("TAKTDEX_MONITOR_TEST")!="1")return;
            File.WriteAllText(Path.Combine(Path.GetTempPath(),"TaktDex-displays-"+Process.GetCurrentProcess().Id+".txt"),
                "packets="+signals+" away="+departures+" shown="+shows+" closed="+restores+" windows="+windowCount+" "+Status);
        }catch{}
    }
    static bool InputTime(out uint tick){
        Input input=new Input{size=8};bool ok=GetLastInputInfo(ref input);tick=input.tick;return ok;
    }
    internal static bool Excluded(string names,string active){
        if(String.IsNullOrWhiteSpace(names))return false;
        if(String.IsNullOrWhiteSpace(active))return true;
        return names.Split(',', ';').Any(s=>String.Equals(Games.Normal(s.Trim()),Games.Normal(active),StringComparison.OrdinalIgnoreCase));
    }
    static string Veto(DeckConfig cfg){
        if(cfg==null||!cfg.PcAway)return "Мониторы выключены";
        if(Paused)return "Пауза на ПК";
        if(Transfers.Locked)return "Windows заблокирована";
        if(cfg.Instruments.Pause&&Games.InFocus)return "Пауза в игре";
        if(Excluded(cfg.PcAwaySkip,Games.LastProgram))return "Программа в исключениях";
        if(SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Offline)return "ПК работает от батареи";
        return null;
    }
    static readonly Queue<string> events=new Queue<string>();
    internal static volatile string Recent="Уходов пока нет";
    static long opened;
    static string previousReason="";
    static int retry;
    static void Note(string reason){
        if(previousReason==reason)return;
        previousReason=reason;
        string line=DateTime.Now.ToString("HH:mm:ss")+"  "+reason;
        events.Enqueue(line);
        while(events.Count>16)events.Dequeue();
        Recent=String.Join("  ·  ",events.Reverse().Take(2).Reverse());
        // Local bounded history. Never include a path, window title, image or device ID.
        try{
            var folder=Path.GetDirectoryName(DeckConfig.Config);
            if(Directory.Exists(folder))File.WriteAllLines(Path.Combine(folder,"away-status.txt"),events.ToArray(),Encoding.UTF8);
        }catch{}
    }
    internal static string Summary {get{return Status+"   /   "+Recent;}}
    static void Post(Action work){
        var d=dispatcher;
        if(d!=null&&!d.HasShutdownStarted)d.BeginInvoke(DispatcherPriority.Send,new Action(()=>{
            try{work();}catch{lease.Cancel();Hide("Ошибка запуска");Note("Ошибка запуска");}
        }));
    }
    internal static void Start(){
        var worker=new System.Threading.Thread(()=>{
            try{
                try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
                dispatcher=Dispatcher.CurrentDispatcher;
                var clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};
                clock.Tick+=(s,e)=>{try{Check();}catch{lease.Cancel();Hide("Ошибка показа");}};
                clock.Start();Dispatcher.Run();
            }catch{Status="Заставка недоступна";}finally{Hide("Отключено");}
        }){IsBackground=true,Name="TaktDex displays"};
        worker.SetApartmentState(System.Threading.ApartmentState.STA);worker.Start();
    }
    internal static void Stop(){Post(()=>{Hide("Выход");Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Send);});}
    internal static void Reset(){Post(()=>{lease.Reset();lastAway=false;Hide("Сеанс прерван");Status="Ожидание камеры";});}
    internal static void Reconfigure(DeckConfig cfg){
        Post(()=>{
            settings=cfg;
            string veto=Veto(cfg);
            if(veto!=null&&!preview){lease.Suspend();Hide(veto);}
        });
    }
    internal static bool Visible {get{return windowCount>0;}}
    static volatile int windowCount;
    internal static void Receive(DeckConfig cfg,long serial,int state,int seconds,int scene=0){
        long at=Now;
        Post(()=>{
            uint tick;
            if(Now-at>2000||!InputTime(out tick))return;
            long idle=unchecked((uint)Environment.TickCount-tick);
            string veto=Veto(cfg);
            if(!lease.Step(serial,state,seconds,at,cfg.PcAwayDelay,idle,veto==null))return;
            if(Transfers.Locked)lease.Reset();
            settings=cfg;signals++;
            bool edge=lastAway!=(state==2);
            if(edge&&state==2){departures++;retry=0;Note("Телефон · уход");}
            lastAway=state==2;
            if(preview)return;
            if(lease.Visible){
                if(!Visible)Show(cfg,tick,false,scene);
            }else{
                string why=veto??(state==0?"Ожидание лица":state==1?"На месте":
                    (!lease.Armed?"Нужно снова показаться камере":lease.Dismissed?"Закрыто вручную":
                     seconds<cfg.PcAwayDelay?"Задержка ПК":"Ожидание простоя ПК"));
                Hide(why);
                if(state==2&&!lease.Dismissed)Note(why);
            }
            if(edge||signals==1||signals%8==0)Snapshot();
        });
    }
    internal static void Preview(DeckConfig cfg){Preview(cfg,5);}
    internal static void Preview(DeckConfig cfg,int seconds){
        cfg=DeckConfig.Read(cfg.Json());
        Post(()=>{uint tick;if(Transfers.Locked||!InputTime(out tick))return;
            lease.Cancel();Hide("Проверка");Show(cfg,tick,true);deadline=Now+1000*Math.Min(60,Math.Max(5,seconds));});
    }
    static string Screens(){return string.Join("|",Screen.AllScreens.Select(s=>s.DeviceName+s.Primary+s.Bounds.ToString()));}
    static void Check(){
        if(!Visible)return;
        uint tick;
        string reason=null;
        if(!InputTime(out tick)||tick!=baseline){lease.Cancel();reason="Ввод с ПК";}
        else if(Transfers.Locked){lease.Reset();reason="Блокировка Windows";}
        else if(preview&&Now>=deadline)reason="Конец проверки";
        else if(!preview&&lease.Expired(Now)){lease.Reset();reason="Нет сигнала 6 с";}
        else if(topology!=Screens()){lease.Suspend();reason="Смена мониторов";}
        else if(!preview&&(reason=Veto(settings))!=null)lease.Suspend();
        if(reason!=null)Hide(reason);else UpdateScenes();
    }
    static void Hide(string why){
        bool changed=Visible;
        if(changed&&!preview)Note(why+" · "+Math.Max(0,(Now-opened)/1000)+" с");
        Status=why;preview=false;windowCount=0;
        if(!changed&&surfaces.Count==0&&views.Count==0)return;
        EndScenes();
        if(power){SetThreadExecutionState(0x80000000);power=false;}
        foreach(var window in surfaces)try{window.Dispose();}catch{}
        surfaces.Clear();
        if(changed){restores++;Snapshot();}
    }
    static Drawing RenderImage(byte[] bytes,int width=2560){
        using(var stream=new MemoryStream(bytes)){
            var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;
            img.DecodePixelWidth=width;img.StreamSource=stream;img.EndInit();img.Freeze();
            return new ImageDrawing(img,new System.Windows.Rect(0,0,img.PixelWidth,img.PixelHeight));
        }
    }
    static void Show(DeckConfig cfg,uint tick,bool test,int scene=0){
        if(!test){var preset=cfg.SceneSets.FirstOrDefault(x=>x.Matches(DateTime.Now.Hour));if(preset!=null){cfg=DeckConfig.Read(cfg.Json());cfg.AwayPlan=preset.Plan;}}
        preview=test;baseline=tick;deadline=Now+5000;
        topology=Screens();var screens=Ordered(cfg.AwayPlan);
        var plan=cfg.AwayPlan;
        var old=GetForegroundWindow();
        BeginScenes(cfg,screens,scene);
        for(int i=0;i<screens.Length;i++){
            if(!plan.Active(i,screens.Length)&&plan.Idle==2)continue;
            var monitor=screens[i];
            var b=monitor.Bounds;
            var options=new HwndSourceParameters("TaktDex · Отошёл",b.Width,b.Height){
                WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x08000080,PositionX=b.X,PositionY=b.Y};
            var surface=new HwndSource(options);surfaces.Add(surface);
            surface.CompositionTarget.BackgroundColor=Colors.Black;
            var scale=surface.CompositionTarget.TransformFromDevice;
            surface.RootVisual=AttachScene(i,screens,scale);
            if(!SetWindowPos(surface.Handle,new IntPtr(-1),b.X,b.Y,b.Width,b.Height,0x0050))throw new InvalidOperationException();
        }
        if(surfaces.Count==0||GetForegroundWindow()!=old){
            if(!test&&++retry<=2)lease.Suspend();else lease.Cancel();
            Hide("Окно изменилось");
            if(!test)Note(retry<=2?"Повтор показа":"Окно изменилось трижды");
            return;
        }
        windowCount=surfaces.Count;
        opened=Now;
        if(!test)Note("Показ · "+windowCount+" экр.");
        Status="Заставка · "+windowCount+" экр.";
        if(!test&&cfg.PcAwayPower)power=SetThreadExecutionState(0x80000003)!=0;
        shows++;Snapshot();
        StartFilms();
    }
}
