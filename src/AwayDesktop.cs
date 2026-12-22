using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
    internal bool Step(long serial,int state,int seconds,long now,int delay,long idle,bool eligible){
        if(serial<=sequence&&!Expired(now))return false;
        if(Expired(now))Reset();
        sequence=serial;beat=now;
        if(!eligible||state==0){Reset();return true;}
        if(state==1){seen=true;blocked=false;Visible=false;return true;}
        if(Visible&&idle<600)Cancel();
        if(seen&&!blocked&&seconds>=delay&&idle>=delay*1000L)Visible=true;
        return true;
    }
}

internal static class AwayDesktop {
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
    static MediaPlayer video;
    static bool power,preview;
    static long deadline;
    static uint baseline;
    static string topology;
    internal static volatile bool Paused;
    internal static volatile string Status="Ожидание камеры";
    static volatile DeckConfig settings;
    static bool InputTime(out uint tick){
        Input input=new Input{size=8};bool ok=GetLastInputInfo(ref input);tick=input.tick;return ok;
    }
    internal static bool Excluded(string names,string active){
        if(String.IsNullOrWhiteSpace(names))return false;
        if(String.IsNullOrWhiteSpace(active))return true;
        return names.Split(',', ';').Any(s=>String.Equals(Games.Normal(s.Trim()),Games.Normal(active),StringComparison.OrdinalIgnoreCase));
    }
    static bool Eligible(DeckConfig cfg){
        return cfg!=null&&cfg.PcAway&&!Paused&&!Transfers.Locked&&!Games.InFocus&&
            !Excluded(cfg.PcAwaySkip,Games.LastProgram)&&
            SystemInformation.PowerStatus.PowerLineStatus!=PowerLineStatus.Offline;
    }
    static void Post(Action work){
        var d=dispatcher;
        if(d!=null&&!d.HasShutdownStarted)d.BeginInvoke(DispatcherPriority.Send,new Action(()=>{
            try{work();}catch{lease.Cancel();Hide("Не удалось открыть заставку");}
        }));
    }
    internal static void Start(){
        var worker=new System.Threading.Thread(()=>{
            try{
                try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
                dispatcher=Dispatcher.CurrentDispatcher;
                var clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};
                clock.Tick+=(s,e)=>{try{Check();}catch{lease.Cancel();Hide("Возврат к рабочему столу");}};
                clock.Start();Dispatcher.Run();
            }catch{Status="Заставка недоступна";}finally{Hide("Отключено");}
        }){IsBackground=true,Name="TaktDex displays"};
        worker.SetApartmentState(System.Threading.ApartmentState.STA);worker.Start();
    }
    internal static void Stop(){Post(()=>{Hide("Выход");Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Send);});}
    internal static void Reset(){Post(()=>{lease.Reset();Hide("Ожидание камеры");});}
    internal static bool Visible {get{return windowCount>0;}}
    static volatile int windowCount;
    internal static void Receive(DeckConfig cfg,long serial,int state,int seconds){
        long at=Now;
        Post(()=>{
            uint tick;
            if(Now-at>2000||!InputTime(out tick))return;
            settings=cfg;
            if(!lease.Step(serial,state,seconds,at,cfg.PcAwayDelay,unchecked((uint)Environment.TickCount-tick),Eligible(cfg)))return;
            if(preview)return;
            if(lease.Visible){if(!Visible)Show(cfg,tick,false);}
            else Hide(!cfg.PcAway?"Выключено":Paused?"На паузе":!Eligible(cfg)?"Пауза · игра, исключение или батарея":state==0?"Ожидание лица":state==1?"На месте":"Ожидание простоя");
        });
    }
    internal static void Preview(DeckConfig cfg){
        Post(()=>{uint tick;if(Transfers.Locked||!InputTime(out tick))return;
            lease.Cancel();Hide("Проверка");Show(cfg,tick,true);});
    }
    static string Screens(){return string.Join("|",Screen.AllScreens.Select(s=>s.Bounds.ToString()));}
    static void Check(){
        if(!Visible)return;
        uint tick;
        if(!InputTime(out tick)||tick!=baseline||Transfers.Locked||topology!=Screens()||
           (preview?Now>=deadline:lease.Expired(Now)||!Eligible(settings))){
            lease.Cancel();Hide("Рабочий стол");
        }
    }
    static void Hide(string why){
        Status=why;preview=false;windowCount=0;
        if(power){SetThreadExecutionState(0x80000000);power=false;}
        foreach(var window in surfaces)try{window.Dispose();}catch{}
        surfaces.Clear();
        var p=video;video=null;picture=null;
        if(p!=null)try{p.Close();}catch{}
    }
    static DrawingGroup picture;
    static Drawing RenderImage(byte[] bytes){
        using(var stream=new MemoryStream(bytes)){
            var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;
            img.DecodePixelWidth=2560;img.StreamSource=stream;img.EndInit();img.Freeze();
            return new ImageDrawing(img,new System.Windows.Rect(0,0,img.PixelWidth,img.PixelHeight));
        }
    }
    static void Background(int scene){
        string path=null;
        if(Scenes.Ids.Contains(scene)){
            picture.Children.Add(RenderImage(Looks.Resource("scene"+scene+".png")));
            path=Scenes.Video(Scenes.Request(scene,"wide"));
        }else if(scene==3||scene==6){
            path=Games.Copy().FileFor(scene);
            if(string.IsNullOrEmpty(path)||!Looks.LocalPath(path)||!File.Exists(path))return;
            if(!new[]{".mp4",".webm"}.Contains(Path.GetExtension(path).ToLowerInvariant())){
                if(new FileInfo(path).Length<=32*1024*1024)picture.Children.Add(RenderImage(File.ReadAllBytes(path)));
                return;
            }
        }
        if(string.IsNullOrEmpty(path))return;
        var p=video=new MediaPlayer{IsMuted=true,Volume=0};
        p.MediaOpened+=(s,e)=>{
            if(p!=video||p.NaturalVideoWidth<1||p.NaturalVideoHeight<1)return;
            picture.Children.Clear();
            picture.Children.Add(new VideoDrawing{Player=p,Rect=new System.Windows.Rect(0,0,p.NaturalVideoWidth,p.NaturalVideoHeight)});
            Status="Видео без звука · "+windowCount+" экр.";
        };
        p.MediaEnded+=(s,e)=>{if(p==video){p.Position=TimeSpan.Zero;p.Play();}};
        p.MediaFailed+=(s,e)=>{if(p==video)Status="Видео недоступно · резервный фон";};
        p.Open(new Uri(path,UriKind.Absolute));p.Play();
    }
    static void Show(DeckConfig cfg,uint tick,bool test){
        preview=test;baseline=tick;deadline=Now+5000;
        topology=Screens();var screens=Screen.AllScreens;
        var old=GetForegroundWindow();
        picture=new DrawingGroup();
        foreach(var monitor in screens){
            var b=monitor.Bounds;
            var options=new HwndSourceParameters("TaktDex · Отошёл",b.Width,b.Height){
                WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x08000080,PositionX=b.X,PositionY=b.Y};
            var surface=new HwndSource(options);surfaces.Add(surface);
            surface.CompositionTarget.BackgroundColor=Colors.Black;
            var scale=surface.CompositionTarget.TransformFromDevice;
            var visual=new DrawingVisual();
            using(var g=visual.RenderOpen()){
                var brush=new DrawingBrush(picture){Stretch=Stretch.UniformToFill};
                g.DrawRectangle(brush,null,new System.Windows.Rect(0,0,b.Width*scale.M11,b.Height*scale.M22));
            }
            surface.RootVisual=visual;
            if(!SetWindowPos(surface.Handle,new IntPtr(-1),b.X,b.Y,b.Width,b.Height,0x0050))throw new InvalidOperationException();
        }
        windowCount=surfaces.Count;
        if(windowCount==0||GetForegroundWindow()!=old){lease.Cancel();Hide("Окно изменилось");return;}
        Status="Заставка · "+windowCount+" экр.";
        if(!test&&cfg.PcAwayPower)power=SetThreadExecutionState(0x80000003)!=0;
        try{Background(cfg.Scene);}catch{Status="Резервный фон · "+windowCount+" экр.";}
    }
}
