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
    internal bool Step(long serial,int state,int seconds,long now,int delay,long idle,bool eligible){
        if(serial<=sequence&&!Expired(now))return false;
        if(Expired(now))Reset();
        sequence=serial;beat=now;
        if(!eligible||state==0){Reset();return true;}
        if(state==1){seen=true;blocked=false;Visible=false;return true;}
        if(Visible&&idle<600)Cancel();
        if(seen&&!blocked&&seconds>=delay&&idle>=Math.Max(delay,5)*1000L)Visible=true;
        return true;
    }
}

internal static class AwayDesktop {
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
    sealed class Slides {
        internal int interval,index;
        internal string[] files;
        internal long next;
        internal bool loading;
    }
    static Slides slides;
    static void LoadPicture(int fallback){
        var owner=picture;
        var list=slides;
        if(list!=null)list.loading=true;
        int target=Screen.AllScreens.Max(m=>m.Bounds.Width);
        System.Threading.ThreadPool.QueueUserWorkItem(_=>{
            Drawing result=null;
            try{
                if(list==null){
                    int interval;bool shuffle;
                    string dir=Photos(out shuffle,out interval);
                    if(dir!=null){
                        var extensions=new[]{".bmp",".png",".jpg",".jpeg",".jfif",".tif",".tiff",".gif"};
                        var names=Directory.EnumerateFiles(dir).Take(3000).Where(f=>extensions.Contains(Path.GetExtension(f).ToLowerInvariant())).ToArray();
                        list=new Slides{files=shuffle?names.OrderBy(x=>Guid.NewGuid()).ToArray():names.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray(),interval=interval};
                    }
                }
                if(list!=null)for(int tries=0;tries<Math.Min(16,list.files.Length);tries++){
                    string file=list.files[list.index];list.index=(list.index+1)%list.files.Length;
                    try{
                        var item=new FileInfo(file);
                        if((item.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Hidden))!=0||item.Length>32*1024*1024)continue;
                        var pic=RenderImage(File.ReadAllBytes(file),Math.Min(3840,Math.Max(1920,target)));
                        pic.Freeze();result=pic;break;
                    }catch{}
                }
            }catch{}
            Post(()=>{
                if(owner!=picture||!Visible)return;
                if(result!=null){
                    owner.Children.Clear();owner.Children.Add(result);
                    list.loading=false;list.next=Now+list.interval;slides=list;
                    Status="Фото Windows · "+windowCount+" экр.";
                    Snapshot();
                }else if(slides==null){
                    try{Background(fallback);}catch{Status="Резервный фон · "+windowCount+" экр.";}
                }else slides=null;
            });
        });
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
    static MediaPlayer video;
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
            signals++;
            bool edge=lastAway!=(state==2);
            if(edge&&state==2)departures++;
            lastAway=state==2;
            if(!lease.Step(serial,state,seconds,at,cfg.PcAwayDelay,unchecked((uint)Environment.TickCount-tick),Eligible(cfg)))return;
            if(preview)return;
            if(lease.Visible){if(!Visible)Show(cfg,tick,false);}
            else Hide(!cfg.PcAway?"Выключено":Paused?"На паузе":!Eligible(cfg)?"Пауза · игра, исключение или батарея":state==0?"Ожидание лица":state==1?"На месте":"Ожидание простоя");
            if(edge||signals==1||signals%8==0)Snapshot();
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
        }else if(slides!=null&&slides.files.Length>1&&!slides.loading&&Now>=slides.next)LoadPicture(0);
    }
    static void Hide(string why){
        bool changed=Visible;
        Status=why;preview=false;windowCount=0;slides=null;
        if(power){SetThreadExecutionState(0x80000000);power=false;}
        foreach(var window in surfaces)try{window.Dispose();}catch{}
        surfaces.Clear();
        var p=video;video=null;picture=null;
        if(p!=null)try{p.Close();}catch{}
        if(changed){restores++;Snapshot();}
    }
    static DrawingGroup picture;
    static Drawing RenderImage(byte[] bytes,int width=2560){
        using(var stream=new MemoryStream(bytes)){
            var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;
            img.DecodePixelWidth=width;img.StreamSource=stream;img.EndInit();img.Freeze();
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
        shows++;Snapshot();
        LoadPicture(cfg.Scene);
    }
}
