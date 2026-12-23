using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Rect=System.Windows.Rect;
using Point=System.Windows.Point;

// One dispatcher owns every media object, including both halves of a panorama.
internal static partial class AwayDesktop {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct DisplayDevice {
        public int size;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string description;
        public int flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string id;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string key;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string adapter,uint index,ref DisplayDevice details,uint flags);
    internal static string MonitorId(Screen screen){
        var info=new DisplayDevice{size=Marshal.SizeOf(typeof(DisplayDevice))};
        if(EnumDisplayDevices(screen.DeviceName,0,ref info,1)&&!String.IsNullOrEmpty(info.id))return info.id;
        return screen.DeviceName;
    }
    internal static Screen[] Ordered(DisplayPlan plan){
        return Screen.AllScreens.OrderBy(x=>x.Primary?0:MonitorId(x)==plan.Second?1:2).ThenBy(x=>x.DeviceName).ToArray();
    }
    internal static Rect Frame(Rect target,double width,double height,bool fill,int focus){
        double sx=target.Width/width,sy=target.Height/height,scale=fill?Math.Max(sx,sy):Math.Min(sx,sy);
        double x=width*scale,y=height*scale,f=fill?focus*.01:.5;
        return new Rect(target.X+(target.Width-x)*f,target.Y+(target.Height-y)*f,x,y);
    }
    internal static Rect[] Regions(Rect[] screens,int gap){
        double x=screens.Min(r=>r.X),y=screens.Min(r=>r.Y);
        return screens.Select(r=>new Rect(r.X-x+(r.X>x?gap:0),r.Y-y+(r.Y>y&&screens.All(b=>b.Bottom<=r.Y||b.Top>=r.Y)?gap:0),r.Width,r.Height)).ToArray();
    }
    sealed class View {
        internal Rect Bounds,Area;
        internal DrawingVisual FX=new DrawingVisual(),Image=new DrawingVisual(),Back=new DrawingVisual(),Overlay=new DrawingVisual();
        internal DisplayScene Opt;
        internal Feed Source;
        internal bool Clock;
        internal int Dim;
        internal int Ordinal;
        internal void Refresh(bool fade){
            if(Source==null||Source.Sample==null)return;
            var img=Source.Sample;var r=img.Bounds;
            if(r.IsEmpty||r.Width<=0||r.Height<=0)return;
            var crop=Frame(Area,r.Width,r.Height,Opt.Fit==0,Opt.Crop);
            using(var g=Back.RenderOpen()){
                if(Opt.Fit==2&&(Math.Abs(crop.Width-Area.Width)>1||Math.Abs(crop.Height-Area.Height)>1)){
                    // A reduced resolution copy keeps a live background blur affordable.
                    var frame=Frame(Area,r.Width,r.Height,true,50);
                    Back.Transform=new ScaleTransform(4,4);
                    Back.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=11,RenderingBias=System.Windows.Media.Effects.RenderingBias.Performance};
                    g.PushOpacity(.55);
                    g.DrawRectangle(new DrawingBrush(img){Stretch=Stretch.Fill},null,new Rect((frame.X-Bounds.X)/4,(frame.Y-Bounds.Y)/4,frame.Width/4,frame.Height/4));
                    g.Pop();
                }
            }
            var brush=new DrawingBrush(img){Stretch=Stretch.Fill};
            using(var g=Image.RenderOpen()){
                g.DrawRectangle(brush,null,new Rect(crop.X-Bounds.X,crop.Y-Bounds.Y,crop.Width,crop.Height));
            }
            if(fade)brush.BeginAnimation(Brush.OpacityProperty,new DoubleAnimation(.14,1,TimeSpan.FromMilliseconds(440)){FillBehavior=FillBehavior.Stop});
        }
        internal void Caption(DateTime now){
            bool night=plan.ByTime&&(now.Hour>=20||now.Hour<7);
            Dim=Source==null?0:night?Opt.Night:Opt.Dim;
            using(var g=Overlay.RenderOpen()){
                if(Dim>0)g.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)(Dim*2.55),0,0,0)),null,new Rect(0,0,Bounds.Width,Bounds.Height));
                if(!Clock)return;
                double s=Math.Min(Bounds.Height,Bounds.Width)*new[]{.067,.095,.135}[plan.ClockSize];
                var type=new Typeface(new FontFamily(DisplayPlan.Fonts[plan.Font]),System.Windows.FontStyles.Normal,System.Windows.FontWeights.SemiBold,System.Windows.FontStretches.Normal);
                var ink=new SolidColorBrush(new[]{Colors.White,Color.FromRgb(213,255,90),Color.FromRgb(155,215,255),Color.FromRgb(255,215,155)}[plan.Tint]);
                var culture=CultureInfo.GetCultureInfo("ru-RU");
                var title=new FormattedText(now.ToString("HH:mm"),culture,System.Windows.FlowDirection.LeftToRight,type,s,ink,1.0);
                var date=new FormattedText(now.ToString("dddd, d MMMM",culture),culture,System.Windows.FlowDirection.LeftToRight,type,s*.28,ink,1.0);
                double x=Bounds.Width*.5,y=(Bounds.Height-title.Height-date.Height)*new[]{.1,.5,.90}[plan.Position];
                if(plan.Drift){x+=.18*s*Math.Cos(now.Minute*.35);y+=.12*s*Math.Sin(now.Minute*.35);}
                g.PushOpacity(.96);
                g.DrawText(title,new Point(x-title.Width/2,y));
                g.DrawText(date,new Point(x-date.Width/2,y+title.Height));
                g.Pop();
                Overlay.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=9,ShadowDepth=2,Opacity=.8};
            }
        }
    }
    sealed class Feed {
        internal int Kind,Stock,Interval,Index;
        internal Drawing Sample;
        internal MediaPlayer Movie;
        internal string[] Slides;
        internal long Due,Deadline;
        internal bool Busy,Playing;
        internal DisplayScene Scene;
        internal int Generation;
        internal bool Current {get{return Generation==generation&&feeds.Contains(this);}}
        internal void Present(Drawing frame,string label,bool fade){
            Sample=frame;
            foreach(var item in views.Where(x=>x.Source==this))item.Refresh(fade);
            Status=label+" · "+DisplayPlan.Modes[plan.Mode]+" · "+windowCount+" экр.";
            Snapshot();
        }
        internal void Clear(){
            var movie=Movie;Movie=null;Playing=false;
            if(movie!=null)try{movie.Close();}catch{}
        }
        internal void Missing(){
            Clear();
            if(Scene.Kind==6&&(Sample==null||Sample is VideoDrawing)){
                Present(RenderImage(Looks.Resource("scene1.png")),"Резервный кадр",false);
            }
            Status="Источник недоступен · "+(Sample==null?"тёмный фон":"обложка");
            Snapshot();
        }
        internal void Video(string path){
            if(!Current)return;
            if(String.IsNullOrEmpty(path)||!DisplayScene.Accept(path,false)||!File.Exists(path)){Missing();return;}
            var movie=Movie=new MediaPlayer{IsMuted=true,Volume=0};
            Deadline=Now+12000;
            movie.MediaOpened+=(s,e)=>{
                if(!Current||movie!=Movie)return;
                if(movie.NaturalVideoWidth<1||movie.NaturalVideoHeight<1){Missing();return;}
                Playing=true;
                Present(new VideoDrawing{Player=movie,Rect=new Rect(0,0,movie.NaturalVideoWidth,movie.NaturalVideoHeight)},"Видео без звука",false);
            };
            movie.MediaFailed+=(s,e)=>{if(Current&&movie==Movie)Missing();};
            movie.MediaEnded+=(s,e)=>{if(Current&&movie==Movie){movie.Position=TimeSpan.Zero;movie.Play();}};
            try{movie.Open(new Uri(path,UriKind.Absolute));movie.Play();}catch{Missing();}
        }
        internal void StockFilm(int id){
            Stock=id;
            if(!Scenes.Ids.Contains(id)){Missing();return;}
            Present(RenderImage(Looks.Resource("scene"+id+".png")),"Открываем сцену",false);
            var variant=plan.Rate==1?"wide":"wide60";
            Fetch(()=>{for(int j=0;j<90&&Generation==generation;j++){
                var answer=Scenes.Request(id,variant);
                if(answer!="wait")return Scenes.Video(answer);
                System.Threading.Thread.Sleep(250);
            }return null;});
        }
        internal void Fetch(Func<string> read){
            System.Threading.ThreadPool.QueueUserWorkItem(_=>{
                string path=null;
                try{path=read();}catch{}
                Post(()=>{if(Current)Video(path);});
            });
        }
        internal void Start(){
            Kind=Scene.Kind;
            if(Kind==8)return;
            if(Kind==5){
                bool wide=span;
                Present(RenderImage(Looks.Resource(wide?"horizon-wide.png":"horizon.png")),"Открываем «Горизонт»",false);
                Fetch(()=>HorizonFilm.Get(wide));return;
            }
            if(Kind>=1&&Kind<=4){StockFilm(Scenes.Ids[Kind-1]);return;}
            if(Kind==9){Panel();return;}
            if(Kind==6){Local(Scene.File);return;}
            ReadPicture();
        }
        internal void Panel(){
            if(Scenes.Ids.Contains(panelScene))StockFilm(panelScene);
            else if(panelScene==3||panelScene==6)Local(Games.Copy().FileFor(panelScene));
            else Missing();
        }
        internal void Local(string file){
            if(!DisplayScene.Accept(file,false)){Missing();return;}
            if(DisplayScene.IsVideo(file))Video(file);
            else {Slides=new[]{file};ReadPicture();}
        }
        internal void ReadPicture(){
            Busy=true;
            System.Threading.ThreadPool.QueueUserWorkItem(_=>{
                Drawing img=null;
                try{
                    if(Slides==null){
                        bool shuffle=Scene.Shuffle;int duration=Scene.Interval*1000;
                        string dir=Kind==0?Photos(out shuffle,out duration):Scene.Folder;
                        Interval=duration;
                        if(DisplayScene.Accept(dir,true)&&Directory.Exists(dir)&&(File.GetAttributes(dir)&FileAttributes.ReparsePoint)==0){
                            var files=Directory.EnumerateFiles(dir).Take(3000).Where(DisplayScene.IsImage);
                            Slides=shuffle?files.OrderBy(x=>Guid.NewGuid()).ToArray():files.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
                        }
                    }
                    if(Slides!=null)for(int tries=0;tries<Math.Min(16,Slides.Length)&&Generation==generation;tries++){
                        string f=Slides[Index];Index=(Index+1)%Slides.Length;
                        try{
                            var file=new FileInfo(f);
                            if((file.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Hidden))!=0||file.Length>32*1024*1024)continue;
                            img=RenderImage(File.ReadAllBytes(f),3840);img.Freeze();break;
                        }catch{img=null;}
                    }
                }catch{}
                Post(()=>{
                    if(!Current)return;Busy=false;
                    if(img!=null){
                        bool fade=Sample!=null;
                        Present(img,Kind==0?"Фото Windows":"Фото",fade);
                        Due=Now+Interval;
                    }else{
                        Slides=null;
                        if(Kind==0&&Sample==null){Kind=9;Panel();}
                        else Missing();
                    }
                });
            });
        }
    }
    static readonly List<Feed> feeds=new List<Feed>();
    static readonly List<View> views=new List<View>();
    static DisplayPlan plan;
    static Rect[] regions;
    static Rect panorama;
    static bool span;
    static int panelScene,lastMinute;
    static volatile int generation;
    internal static int AwayScene(DeckConfig cfg,int reported){
        return reported>=1&&reported<=6?reported:cfg.Instruments.Scene;
    }
    static void BeginScenes(DeckConfig cfg,Screen[] monitors,int reported){
        plan=cfg.AwayPlan;panelScene=AwayScene(cfg,reported);
        span=plan.Mode==1&&monitors.Length>1;
        regions=Regions(monitors.Select(s=>new Rect(s.Bounds.X,s.Bounds.Y,s.Bounds.Width,s.Bounds.Height)).ToArray(),span?plan.Gap:0);
        panorama=new Rect(0,0,regions.Max(r=>r.Right),regions.Max(r=>r.Bottom));
        lastMinute=-1;
    }
    static ContainerVisual AttachScene(int i,Screen[] screens,Matrix scale){
        var box=regions[i];var target=span?panorama:box;
        var root=new ContainerVisual{Transform=new MatrixTransform(scale),Clip=new RectangleGeometry(new Rect(0,0,box.Width,box.Height))};
        var opt=plan.Items[plan.Index(i)];
        var view=new View{Bounds=box,Area=target,Opt=opt,Clock=plan.HasClock(i,screens.Length),Ordinal=i};
        views.Add(view);
        if(plan.Active(i,screens.Length)){
            var source=feeds.FirstOrDefault(x=>x.Scene.Same(opt));
            if(source==null){source=new Feed{Scene=opt,Generation=generation};feeds.Add(source);}
            view.Source=source;
            root.Children.Add(view.Back);root.Children.Add(view.Image);root.Children.Add(view.FX);
        }
        root.Children.Add(view.Overlay);
        return root;
    }
    static long first217,previous217,gap217,count217,over217,start217;
    internal static volatile string Last217="Тест ещё не запускался";
    static void Render217(object sender,EventArgs e){
        long now=Now;
        if(first217==0)first217=now;
        if(previous217>0){long dt=now-previous217;gap217=Math.Max(gap217,dt);if(dt>38)over217++;count217++;}
        previous217=now;
    }
    static void StartFilms(){
        if(preview){
            first217=previous217=gap217=count217=over217=0;start217=Now;
            CompositionTarget.Rendering+=Render217;
        }
        foreach(var f in feeds)try{f.Start();}catch{f.Missing();}
        UpdateScenes();BeginMotion();
    }
    static void UpdateScenes(){
        foreach(var f in feeds){
            if(f.Slides!=null&&f.Slides.Length>1&&!f.Busy&&Now>=f.Due)f.ReadPicture();
            if(f.Movie!=null&&!f.Playing&&Now>f.Deadline)f.Missing();
        }
        var now=DateTime.Now;
        if(lastMinute!=now.Minute){
            lastMinute=now.Minute;foreach(var item in views)item.Caption(now);
        }
    }
    // Particles live in scene coordinates, so both displays share the same motion.
    static DispatcherTimer effects;
    static long started,lastFrame,slowSince,cooled;
    static bool reduced;
    static readonly double[] particles217=Seed217();
    static double[] Seed217(){var r=new Random(9872);return Enumerable.Range(0,12288).Select(i=>r.NextDouble()).ToArray();}
    static readonly SolidColorBrush[] colors={Brushes.Transparent,Brushes.LightSteelBlue,Brushes.AliceBlue,Brushes.White,Brushes.Orange};
    static void BeginMotion(){
        if(!views.Any(x=>x.Source!=null&&x.Opt.Effect>0))return;
        started=lastFrame=Now;slowSince=cooled=0;reduced=false;
        effects=new DispatcherTimer(DispatcherPriority.Background);
        effects.Interval=TimeSpan.FromMilliseconds(plan.Rate==1?33:16);
        effects.Tick+=MoveParticles;effects.Start();
    }
    static void MoveParticles(object s,EventArgs e){
        if(!Visible||effects==null)return;
        long ms=Now;
        if(plan.Rate==0){
            if(ms-lastFrame>(reduced?63:36)){
                if(slowSince==0)slowSince=ms;cooled=0;
                if(ms-slowSince>=2500&&!reduced){reduced=true;effects.Interval=TimeSpan.FromMilliseconds(33);}
            }else{
                slowSince=0;if(cooled==0)cooled=ms;
                if(reduced&&ms-cooled>12000){reduced=false;effects.Interval=TimeSpan.FromMilliseconds(16);}
            }
        }
        lastFrame=ms;
        double time=(ms-started)/1000.0;
        foreach(var v in views)if(v.Source!=null&&v.Opt.Effect!=0){
            using(var g=v.FX.RenderOpen()){
                int type=v.Opt.Effect;
                int count=(int)(v.Area.Width/12);
                count=Math.Min(count,particles217.Length/3);
                for(int i=0;i<count;i++){
                    double depth=particles217[3*i],x=particles217[3*i+1],y=particles217[3*i+2];
                    double a=time*(.3+depth*.7);
                    double rise=type==1?.72:type==2?.115:type==3?.0016:-.164;
                    double dx=type==1?-.115*a:type==3?.0021*a:.025*Math.Sin(1.7*a+i)+a*.016;
                    double px=x+dx,py=y+rise*a;
                    px=(px-Math.Floor(px))*v.Area.Width+v.Area.X-v.Bounds.X;
                    py=(py-Math.Floor(py))*v.Area.Height+v.Area.Y-v.Bounds.Y;
                    if(px< -4||py< -24||px>v.Bounds.Width+5||py>v.Bounds.Height+2)continue;
                    double r=.6+1.15*depth*depth;
                    double alpha=type==4?.68*Math.Min(1,2*py/v.Area.Height):type==3?.32+.17*Math.Sin(a+i):type==2?.64:.23;
                    g.PushOpacity(alpha*(.22+.78*depth)*(1.0-v.Dim/100.0));
                    if(type==1)g.DrawLine(new Pen(colors[type],r*.72),new Point(px,py),new Point(px-2.6*r,py+14*r));
                    else g.DrawEllipse(colors[type],null,new Point(px,py),r,r);
                    g.Pop();
                }
            }
        }
    }
    static void EndScenes(){
        CompositionTarget.Rendering-=Render217;
        if(start217>0){
            Last217="WPF · "+((Now-start217)/1000.0).ToString("F1")+" с · "+count217+" интервалов · свыше 38 мс: "+over217+" · макс. "+gap217+" мс";
            start217=0;
        }
        if(effects!=null){effects.Stop();effects.Tick-=MoveParticles;effects=null;}
        generation++;
        foreach(var f in feeds)f.Clear();
        feeds.Clear();views.Clear();plan=null;
    }
}
