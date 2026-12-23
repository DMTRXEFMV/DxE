using System;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Linq;
internal sealed partial class StudioWindow {
    internal void VerifyLayout(){
        foreach(int dpi in new[]{96,120,144,168}){
            SizeEditor(dpi,new Rectangle(0,0,3200,1800));
            for(int i=0;i<41;i++){
                flightEditor=i!=30;
                if(i==31||i==32)d.Instruments.Game=i-30;
                presets217=i==29;
                Navigate(i>=34?i-18:i==27||i==29?14:i==28?15:i==33?4:i>=30?1:i==22||i>=24?2:i==23?12:i>=20?i-8:i>=15?11:i<10?i:i==10?8:i==11?3:i==12?0:10);
                if(i==22||i>=24)pcAwayPage=true;
                if(i>=24&&i<27)displayTab=i-23;
                if(i==23)exchange=true;
                if(i>=15&&i<20)toolTab=i-15;
                if(i==10)actionSettings=true;
                if(i==11)editingSchedule=true;
                if(i==12)editingFlow=true;
                if(i==14)dayOptions=true;
                if(i>=10)Draw();
                var fields=page.Controls.Cast<Control>().Where(c=>c.Visible).ToArray();
                for(int j=0;j<fields.Length;j++)for(int k=0;k<j;k++){
                    var r=Rectangle.Intersect(fields[j].Bounds,fields[k].Bounds);
                    if(r.Width>1&&r.Height>1)throw new Exception("Overlapping fields, tab "+i+" dpi "+dpi+" "+fields[j].Bounds+" and "+fields[k].Bounds);
                }
            }
        }
    }
}
class Checks {
    class Library214 {public string ticket;public Picture214[] entries;}
    class Picture214 {public string id,thumb;}
    class Board { public Card[] tasks,tracker; public Limit first,second; public long limitsAt; }
    class Card { public string name,key,phase; public long time; public int? used,capacity; public bool pinned,unread,canOpen;public bool? busy; }
    class Limit { public int minutes,used; }
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("OK "+name);}
    [System.Runtime.InteropServices.DllImport("winsqlite3.dll",CallingConvention=System.Runtime.InteropServices.CallingConvention.Cdecl)]
    static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
    [System.Runtime.InteropServices.DllImport("winsqlite3.dll",CallingConvention=System.Runtime.InteropServices.CallingConvention.Cdecl)]
    static extern int sqlite3_exec(IntPtr db,byte[] sql,IntPtr cb,IntPtr data,IntPtr error);
    [System.Runtime.InteropServices.DllImport("winsqlite3.dll",CallingConvention=System.Runtime.InteropServices.CallingConvention.Cdecl)]
    static extern int sqlite3_close(IntPtr db);
    static void CheckReceipts(string home,string logs,Func<string,string> turn){
        // The entire SQLite fixture belongs to the unique test directory, never to the user's Codex home.
        string id=Guid.NewGuid().ToString("D"),name="rollout-2026-12-01T10-30-40-"+id+".jsonl";
        string path=Path.Combine(logs,name);
        File.WriteAllText(path,turn("task_complete"));
        var cfg=DeckConfig.Initial(0);cfg.Pins[0]=new CodexPin{File=path};cfg.FillRecent=false;
        var js=new System.Web.Script.Serialization.JavaScriptSerializer();
        IntPtr db;
        var file=System.Text.Encoding.UTF8.GetBytes(Path.Combine(home,"state_5.sqlite")+"\0");
        if(sqlite3_open_v2(file,out db,6,IntPtr.Zero)!=0)throw new Exception("Test database");
        try{
            Action<string> write=sql=>{
                if(sqlite3_exec(db,System.Text.Encoding.UTF8.GetBytes(sql+"\0"),IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)!=0)
                    throw new Exception("Test data");
            };
            write("CREATE TABLE threads(id,name,rollout_path,thread_section_id,project_id,archived,source);"+
                  "CREATE TABLE thread_sections(id,name);CREATE TABLE projects(id,name);"+
                  "INSERT INTO threads VALUES('"+id+"','Hidden title','"+name+"',null,null,0,'local');");
            Func<Card> read=()=>{CodexStats.Choices(cfg);return js.Deserialize<Board>(CodexStats.Read(cfg)).tasks.Single();};
            var old=read();
            Check(old.canOpen&&!old.unread,"index without receipts still permits local thread navigation");
            write("CREATE TABLE thread_read_receipts(thread_id,first_unread_turn);"+
                  "INSERT INTO thread_read_receipts VALUES('"+id+"','waiting');");
            var marked=read();
            string board=CodexStats.Read(cfg);
            Check(marked.unread&&marked.busy==false&&!board.Contains(id)&&!board.Contains("Hidden title")&&
                  CodexStats.LocalThread(marked.key,cfg)==id,"unread dot and opaque visible key without revealing thread id");
            write("UPDATE thread_read_receipts SET first_unread_turn=null;");
            Check(!read().unread,"desktop read clears dot without a new message or editing the log");
            write("UPDATE thread_read_receipts SET first_unread_turn='next';");
            File.AppendAllText(path,turn("task_started"));
            Check(!read().unread,"working status has priority over an old unread result");
            File.AppendAllText(path,turn("task_complete"));
            Check(read().unread,"completed task shows its unread result again");
            cfg.Pins[0]=null;CodexStats.Choices(cfg);
            var list=js.Deserialize<Board>(CodexStats.Read(cfg)).tracker;
            Check(list.Length==1&&list[0].key==marked.key&&CodexStats.LocalThread(marked.key,cfg)==id,"tracker keeps local chat accessible after unpin");
            DeckConfig next;
            DeckConfig favorite;
            Check(CodexStats.Edit(cfg,marked.key,"favorite",out favorite)=="ok"&&favorite.Bindings[favorite.Active].Favorite==id&&
                favorite.Bindings[favorite.Active].Hand[0]=="favorite"&&CodexStats.FavoriteKey(favorite)==marked.key&&
                !favorite.PublicState("probe").Contains(id),"favorite follows local chat identity without exposing it to the panel");
            Check(CodexStats.Edit(cfg,marked.key,"place3",out next)=="ok"&&next.Tracker.Single().Position==3&&next.Pins.All(p=>p==null),"tracker slot independent from context");
            Check(CodexStats.Edit(next,marked.key,"alarm5",out cfg)=="ok"&&cfg.Tracker.Single().RemindAt>DateTimeOffset.UtcNow.ToUnixTimeSeconds()+290,"task alarm");
            Check(CodexStats.Edit(cfg,marked.key,"watch",out next)=="ok"&&next.Tracker.Single().RemindAt==0&&next.Tracker.Single().WatchFrom>0,"replace timer by completion");
            Check(CodexStats.Edit(next,marked.key,"signal2",out cfg)=="ok"&&cfg.Tracker.Single().Signal==2,"per-task vibration");
            Check(CodexStats.Edit(cfg,marked.key,"pin",out next)=="ok"&&next.Pins[0].File==path,"pin from tracker");
            for(int i=1;i<6;i++)next.Pins[i]=new CodexPin{File=Path.Combine(logs,"rollout-test"+i+".jsonl")};
            next.Pins[0]=new CodexPin{File=Path.Combine(logs,"rollout-test0.jsonl")};
            Check(CodexStats.Edit(next,marked.key,"pin",out cfg)=="full","six slots require explicit replacement");
            Check(CodexStats.Edit(next,marked.key,"replace5",out cfg)=="ok"&&cfg.Pins[5].File==path,"replace only selected slot");
            Check(CodexStats.Edit(cfg,marked.key,"label-QVBJ",out next)=="ok"&&next.Pins[5].Label=="API","local alias");
            Check(CodexStats.Edit(next,marked.key,"mute",out cfg)=="ok"&&cfg.Tracker.Single().Muted,"mute task");
            Check(CodexStats.Edit(cfg,marked.key,"unpin",out next)=="ok"&&next.Pins[5]==null,"remove sixth pin");
            Check(CodexStats.Edit(next,marked.key,"hide",out cfg)=="ok"&&CodexStats.LocalThread(marked.key,cfg)==null,"hidden unpinned task loses navigation access");
            Check(cfg.Tracker.Single().Position==0&&cfg.Tracker.Single().WatchFrom==0,"hide releases the tracker slot and reminder");
            Check(CodexStats.Edit(cfg,marked.key,"place3",out next)=="missing","cannot hold a hidden chat");
            Check(CodexStats.Edit(cfg,marked.key,"pin",out next)=="missing","hidden key rejected");
            Check(CodexStats.Edit(cfg,marked.key,"restore",out next)=="ok"&&js.Deserialize<Board>(CodexStats.Read(next)).tracker.Single().name=="API","restore hidden task without touching Codex");
        }finally{sqlite3_close(db);}
    }
    static Button FindButton(Control root,string text){
        foreach(Control child in root.Controls){
            var b=child as Button;if(b!=null&&b.Text==text)return b;
            var nested=FindButton(child,text);if(nested!=null)return nested;
        }
        return null;
    }
    static Button WaitForButton(Control root,string text){
        var watch=System.Diagnostics.Stopwatch.StartNew();
        while(watch.ElapsedMilliseconds<4000){
            Application.DoEvents();var b=FindButton(root,text);
            if(b!=null)return b;
            System.Threading.Thread.Sleep(10);
        }
        throw new Exception("Missing button "+text);
    }
    static void CheckPrograms(){
        const string self=@"C:\DxE\build-20501\DeckApp.exe";
        Func<string,string> title=x=>"A long program name\nthat will fit the tile";
        var w=new ExistingWindow.Window{Class="",Path=self,ProcessId="",AppId="",WebId=""};
        var own=RunningApps.Identify(w,false,self,title);
        Check(own.Button.Target==@"C:\DxE\DxE.exe"&&own.Button.Name=="TaktDex"&&own.Matches("dxe"),"TaktDex pins stable launcher outside versioned directory");
        w.Path=@"C:\Apps\Alpha.exe";
        var exe=RunningApps.Identify(w,false,self,title);
        Check(exe.Button.Name.Length<=22&&DeckConfig.Problem(exe.Button,false)==null&&exe.Matches("ALPHA.exe")&&exe.Matches("LONG"),"file name or product search, validation and caption length");
        var hidden=RunningApps.Identify(w,true,self,title);
        w.Path=@"C:\Other\Alpha.exe";
        var other=RunningApps.Identify(w,false,self,title);
        var both=RunningApps.Unique(new[]{hidden,exe,other,exe,null});
        Check(both.Length==2&&both.All(x=>!x.Background),"one row per path, prefer visible, preserve separate installations");
        w.Path=@"\\remote\Apps\Alpha.exe";
        Check(RunningApps.Identify(w,false,self,title)==null,"no network path from process");
        w.Path=@"C:\Apps\msedge.exe";w.AppId=ExistingWindow.Max;
        var max=RunningApps.Identify(w,false,self,title);
        w.AppId=ExistingWindow.Telegram;
        var telegram=RunningApps.Identify(w,false,self,title);
        w.AppId="";
        var edge=RunningApps.Identify(w,false,self,title);
        Check(max.Button.Kind=="max"&&telegram.Button.Kind=="telegram"&&edge.Button.Kind=="exe"&&RunningApps.Unique(new[]{max,telegram,edge}).Length==3,"MAX, Telegram and browser stay distinct in app picker");
        w.ProcessId=ExistingWindow.Codex;
        var codex=RunningApps.Identify(w,false,self,title);
        Check(codex.Button.Kind=="codex"&&codex.Button.Target=="","Codex uses built-in action");
        w.ProcessId="Example.App_abcdefghijklm!App";
        w.Path=@"C:\Program Files\WindowsApps\Example_1.2\Example.exe";
        var store=RunningApps.Identify(w,false,self,title);
        Check(store.Button.Kind=="app"&&store.Button.Target==w.ProcessId&&ExistingWindow.Matches(w,"app",store.Button.Target,""),"packaged app uses an ID, not a versioned path");
        Check(!RunningApps.PackageId(w.ProcessId+" /x")&&!RunningApps.PackageId("cmd.exe")&&!RunningApps.PackageId(w.ProcessId+"\n")&&
            DeckConfig.Problem(new Tile("x","app"){Target=w.ProcessId+@"\x"},false)!=null,"reject shell arguments or malformed package IDs");
        var data=DeckConfig.Initial(0);data.Profiles[0][1]=store.Button;
        Check(DeckConfig.Read(data.Json()).Profiles[0][1].Target==w.ProcessId&&!data.PublicState("1").Contains(w.ProcessId),"packaged target persists only on PC");
        var original=data.Json();
        w.ProcessId="";w.Path=Path.Combine(Environment.SystemDirectory,"notepad.exe");
        var local=RunningApps.Identify(w,false,self,x=>"Local sample");
        int commits=0;
        using(var form=new StudioWindow(data,new GameData(),(cfg,g)=>{cfg.Validate();commits++;})){
            form.AppSource=show=>show?new[]{hidden}:new[]{exe,own,codex,telegram,edge,other,local};
            form.ShowInTaskbar=false;form.Opacity=0;form.Show();Application.DoEvents();
            WaitForButton(form,"Из запущенных").PerformClick();
            WaitForButton(form,"Далее").PerformClick();
            Check(WaitForButton(form,"Local sample")!=null,"next page of running apps");
            WaitForButton(form,"Фоновые  •  выкл").PerformClick();
            WaitForButton(form,hidden.Title);
            Check(FindButton(form,"Далее")==null&&FindButton(form,"Фоновые  •  вкл")!=null,"background switch refreshes and resets paging");
            WaitForButton(form,"Отмена").PerformClick();
            Check(data.Json()==original&&commits==0,"cancel leaves all shortcuts intact");
            WaitForButton(form,"Из запущенных").PerformClick();
            WaitForButton(form,"Далее");
            var input=form.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<Panel>()).SelectMany(p=>p.Controls.OfType<TextBox>()).Single(x=>x.MaxLength==80);
            input.Text="notepad.EXE";
            WaitForButton(form,"Local sample").PerformClick();
            Check(data.Profiles[0][0].Target==w.Path&&data.Profiles[0][1].Target==store.Button.Target&&data.Profiles[1][0].Kind=="prev"&&commits==0,"choose by executable into selected slot only, wait for Save");
            WaitForButton(form,"Сохранить").PerformClick();
            Check(commits==1&&!data.PublicState("2").Contains("notepad.exe"),"save one time, PC paths stay private");
            WaitForButton(form,"Из запущенных").PerformClick();
            form.Navigate(4);Application.DoEvents();
            Check(FindButton(form,"Проверить обновления")!=null&&FindButton(form,"Отмена")==null,"late scan cannot replace another tab");
        }
    }
    static void CheckAmbient(string dir){
        var launch=new PanelLaunch();long unit=System.Diagnostics.Stopwatch.Frequency;
        launch.Sent(0);
        Check(launch.Ready(unit)==1&&launch.Ready(2*unit)<0,"one startup measurement per launch");
        launch.Sent(226*unit);
        Check(launch.Ready(227*unit)==1&&launch.Attempts==1,"reopening Android excludes time in the installer");
        launch.Sent(240*unit);launch.Sent(252*unit);
        Check(launch.Ready(253*unit)==13&&launch.Attempts==2,"include retries within one launch");
        launch.Sent(270*unit);launch.Reset();
        Check(launch.Ready(280*unit)<0&&launch.Attempts==0,"ignore abandoned launch after reconnect");
        var watch=new PanelHandshake();long second=TimeSpan.TicksPerSecond;
        watch.Sent(0);
        Check(!watch.Retry(second*11,false,true)&&!watch.Retry(second*15,false,false),"allow cold WebView start and respect manual sleep");
        Check(watch.Retry(second*16,false,true)&&!watch.Retry(second*17,false,true),"single retry per missing heartbeat");
        watch.Sent(second*17);
        Check(!watch.Retry(second*33,false,true)&&watch.Retry(second*38,false,true),"second retry has longer grace period");
        watch.Sent(second*39);
        Check(!watch.Retry(second*90,false,true),"bounded retry");
        watch.Retry(second*91,true,true);watch.Sent(second*100);
        Check(watch.Retry(second*114,false,true),"success resets retry budget");
        Check(DeckHost.MatchesBinding("UsbFfs tcp:39165 tcp:61820\r\n","tcp:39165 tcp:61820")&&
            !DeckHost.MatchesBinding("UsbFfs tcp:39165 tcp:61820","tcp:39165 tcp:6182"),"tunnel ports must match exactly");
        var old=DeckConfig.Initial(0);old.Scene=3;
        var cfg=DeckConfig.Read(old.Json());Check(cfg.Scene==3&&cfg.ArtNight==-1&&cfg.ArtDelay==0,"legacy background slot and safe startup defaults");
        cfg.Scene=6;cfg.ArtDelay=5;cfg.ArtNight=2;cfg.ArtSlide=15;cfg.ArtStart=2;cfg.ArtFill=1;
        Check(DeckConfig.Read(cfg.Json()).ArtNight==2&&cfg.PublicState("0").Contains("\"slide\":15"),"ambient preferences persist");
        bool reject=false;
        try{cfg.ArtSlide=7;cfg.Validate();}catch(FormatException){reject=true;}
        Check(reject,"only known intervals are accepted");
        Check(Scenes.Ids.Length==4&&Scenes.Hashes.Count==36&&Scenes.Name(0,"wide")==null&&Scenes.Ids.All(id=>Scenes.Poster(id).StartsWith("data:image/png;base64,")&&
            new[]{"wide","pad","mini","wide24","pad24","mini24","wide60","mini60","pad60"}.All(x=>Scenes.Hashes[Scenes.Name(id,x)].Length==64)),"four posters with 36 pinned video digests");
        var from271=DeckConfig.Read(old.Json().Replace("\"Scene\":3","\"Scene\":0").Replace("\"ArtNight\":-1","\"ArtNight\":0"));
        Check(from271.Scene==1&&from271.ArtNight==1,"migrate both removed coast references");
        Check(DeckHost.Playback("play",100,1).Contains("1 %")&&DeckHost.Playback("play",1,3)=="Нет данных","playback diagnostics reject impossible samples");
        var rules=new GameData();rules.Validate();
        Check(QuickAction.Preset(0)==null&&Enumerable.Range(1,5).All(i=>QuickAction.Preset(i).Length==3&&QuickAction.Preset(i).All(x=>x.Valid())),"quick presets for browsers, editors, audio and custom actions");
        Check(QuickAction.Chord("Ctrl+Shift+T").SequenceEqual(new byte[]{17,16,84})&&QuickAction.Chord("ALT+left").Last()==37,"shortcut modifiers and arrows");
        Check(new[]{"Ctrl+Ctrl+T","Win+R","Shift+","Ctrl+F13","Ctrl+Alt+Del","Alt+Tab+Z"}.All(x=>QuickAction.Chord(x)==null),"shortcut validation");
        Check(ModeRule.Target(rules,"chrome",false)==""&&rules.Rules.Any(x=>x.Exe=="chrome"&&x.Row.Length==3),"row only without automatic page");
        Check(!new ModeRule{Exe="chrome",Page="keep",Row=new QuickAction[2]}.Valid()&&!new QuickAction{Name="test",Kind="url",Link="file:///C:/test"}.Valid(),"reject unsafe quick links or invalid row");
        Check(!Games.QuickPress(new string('f',32),0),"ignore stale quick actions without a window");
        var previewConfig=DeckConfig.Initial(0);
        Check(!new PanelDisplay{Shape=4}.Valid()&&!new PanelDisplay{Favorites=new[]{"play","exe","next"}}.Valid(),"display schema rejects unexpected actions");
        previewConfig.Displays["default"]=new PanelDisplay{Shape=2};
        previewConfig.Displays["test"]=new PanelDisplay{Shape=3};
        Check(PanelDisplay.Current(previewConfig,"test").Shape==3&&PanelDisplay.Current(previewConfig,"other").Shape==2,"display preferences stay per device");
        Check(CodexStats.Glance(previewConfig)=="{}","screensaver counters are opt in");
        Check(ModeRule.Target(rules,"codex",false)=="ai"&&ModeRule.Target(rules,"codex",true)=="game","games override window rules");
        rules.Follow=false;
        Check(ModeRule.Target(rules,"codex",true)=="","manual selection disables rules");
        rules.Rules.Add(new ModeRule{Exe="codex.EXE",Page="game"});bool badRule=false;
        try{rules.Validate();}catch(FormatException){badRule=true;}
        Check(badRule&&!new ModeRule{Exe="Test",Page="unknown"}.Valid(),"reject duplicate processes and unknown modes");
        var delay=new FocusDelay();long unitTicks=TimeSpan.TicksPerSecond;
        delay.Update("A","game",0);delay.Update("A","game",unitTicks*3-1);
        Check(delay.Ticket=="","no early change");
        delay.Update("A","game",unitTicks*3);var focusId=delay.Ticket;
        delay.Update("","",unitTicks*4);delay.Update("A","game",unitTicks*5);delay.Update("A","game",unitTicks*11);
        Check(delay.Ticket==focusId&&delay.Target=="game","ignore short Alt+Tab");
        delay.Update("","",unitTicks*12);delay.Update("","",unitTicks*15);
        Check(delay.Ticket!=focusId&&delay.Target=="","restore on exit");
        var engines=new System.Collections.Generic.Dictionary<string,double>();
        Check(!GpuMeter.Peak(engines).HasValue,"no fake GPU zero");
        GpuMeter.AddEngine(engines,"pid_9_luid_a_phys_0_eng_0_engtype_3D",19);
        GpuMeter.AddEngine(engines,"pid_61_luid_a_phys_0_eng_0_engtype_3D",40);
        GpuMeter.AddEngine(engines,"pid_9_luid_a_phys_0_eng_1_engtype_Video",51);
        GpuMeter.AddEngine(engines,"pid_9_luid_a_phys_0_eng_1_engtype_Video",Double.NaN);
        Check(GpuMeter.Peak(engines)==59,"GPU sums sessions per engine and selects the busiest");
        var levels=new System.Collections.Generic.List<string>{"Game","Chat","Music","Browser"};
        Check(!SessionMixer.Toggle(levels,"Foo")&&SessionMixer.Toggle(levels,"music")&&SessionMixer.Toggle(levels,"Foo")&&levels.Count==4,"four pins and removal by process");
        Check(SessionMixer.Apply(new string('f',32),"100")=="expired","stale mixer token never changes audio");
        Check(Scenes.Request(3,"wide")=="invalid"&&Scenes.Request(1,"../file")=="invalid","reject arbitrary asset names");
        reject=false;
        try{Scenes.Get("neon-mini",dir,u=>new byte[]{1,2,3});}catch(InvalidDataException){reject=true;}
        Check(reject,"reject incorrect scene digest before caching");
        var js=new System.Web.Script.Serialization.JavaScriptSerializer();
        var legacy=js.Deserialize<GameData>("{\"Maps\":[],\"Image\":\"old.mp4\"}");
        Check(legacy.Image=="old.mp4"&&legacy.Image2==""&&legacy.Label(3)=="Свой 1","keep previous custom file in slot one");
        string path=Path.Combine(dir,"clip-private.mp4");File.WriteAllBytes(path,new byte[20]);
        var pair=new GameData{Image=path,Image2=Path.GetFullPath("src/assets/scene2.png"),Label1="Первый",Label2="Второй"};
        Games.Set(pair,false);Games.Sample();
        var snapshot=js.Deserialize<MediaFixture>(Games.Snapshot);
        Check(!Games.Snapshot.Contains("clip-private")&&snapshot.media.Length==2&&Games.Video(snapshot.media[0].id)==path&&
            Games.Picture(snapshot.media[1].id).StartsWith("data:image/png"),"two opaque personal media references without file paths");
        pair.Image="";Games.Set(pair,false);Games.Sample();
        Check(Games.Video(snapshot.media[0].id)==null&&js.Deserialize<MediaFixture>(Games.Snapshot).media[0].scene==6,"independent second slot and stale media key rejection");
        var bytes=new byte[]{0,0,0,16,109,100,97,116,1,2,3,4,5,6,7,8};
        byte[] atom={0,0,0,20,115,116,99,111,0,0,0,0,0,0,0,1,0,0,0,8};
        foreach(string kind in new[]{"stbl","minf","mdia","trak","moov"}){
            atom=new byte[]{0,0,0,(byte)(atom.Length+8)}.Concat(System.Text.Encoding.ASCII.GetBytes(kind)).Concat(atom).ToArray();
        }
        var original=bytes.Concat(atom).ToArray();
        var movie=new FastMovie(new MemoryStream(original),true);
        var target=new MemoryStream();movie.Write(target,0,original.Length);
        atom[atom.Length-1]+=(byte)atom.Length;
        Check(movie.Optimized&&target.ToArray().SequenceEqual(atom.Concat(bytes)),"virtual MP4 fast start adjusts sample offsets");
        target=new MemoryStream();movie.Write(target,58,8);
        Check(target.ToArray().SequenceEqual(atom.Concat(bytes).Skip(58).Take(8)),"MP4 range across virtual boundary");
        Check(!new FastMovie(new MemoryStream(original),false).Optimized&&!new FastMovie(new MemoryStream(new byte[16]),true).Optimized,"WebM and unknown files stream without rewriting");
    }
    class MediaFixture {public MediaRow[] media;}
    class MediaRow {public string id;public int scene;}
    class DemoPlayer {
        public object GetPlaybackInfo(){return new{PlaybackStatus="Playing",Controls=new{
            IsPlayPauseToggleEnabled=false,IsPreviousEnabled=false,IsNextEnabled=true,IsPauseEnabled=true,IsPlaybackPositionEnabled=true}};}
        public object GetTimelineProperties(){return new{StartTime=TimeSpan.FromSeconds(10),EndTime=TimeSpan.FromSeconds(110)};}
    }
    static void CheckSwitches(string dir){
        var config=DeckConfig.Initial(0);
        var flow=new Tile("Workspace","workflow"){
            Steps=new[]{DeckConfig.Builtin("codex"),new Tile("Local only","folder"){Target=dir},DeckConfig.Builtin("calc")},
            Final=1,Tab="tracker"
        };
        config.Profiles[0][0]=flow;
        config=DeckConfig.Read(config.Json());
        Check(!config.WindowTitles&&!config.PublicState("demo").Contains("Local only")&&config.Profiles[0][0].Steps[1].Target==dir,
            "private scenario steps survive profile round trip without sending names or paths");
        Check(DeckConfig.Problem(flow,true)==null&&WorkSet.Order(flow).Select(x=>x.Kind).SequenceEqual(new[]{"codex","calc","folder"}),
            "final window is requested last");
        flow.Tab="shell";Check(DeckConfig.Problem(flow,false)!=null,"reject unknown scenario page");flow.Tab="keep";
        flow.Steps[0]=new Tile("nested","workflow");Check(DeckConfig.Problem(flow,false)!=null,"no nested scenarios");
        flow.Steps[0]=DeckConfig.Builtin("mute");Check(DeckConfig.Problem(flow,false)!=null,"not a media macro");
        Check(ExistingWindow.IsDatabaseStep(new Tile("Test","exe"){Target=@"C:\x\1cestart.exe"})&&
              !ExistingWindow.IsDatabaseStep(new Tile("Test","exe"){Target=@"C:\x\start.exe"}),"distinguish database launcher");
        var a=new ExistingWindow.Target{Hwnd=new IntPtr(1),Pid=15,Class="A",Path="private",Name="Demo"};
        var b=new ExistingWindow.Target{Hwnd=new IntPtr(2),Pid=15,Class="A",Path="private",Name="Demo"};
        var cards=ExistingWindow.Cards(new[]{a,b},false,"");
        Check(a.Key!=b.Key&&!a.Same(b)&&cards.Contains(a.Key)&&cards.Contains(b.Key)&&!cards.Contains("private"),"two windows in one process have separate opaque handles");
        Check(ExistingWindow.Return(Guid.NewGuid().ToString("N"))=="missing"&&WorkSet.Select("old","old",t=>true,s=>{})=="missing",
            "reject stale recent windows and scenario picks");
        var player=new DemoPlayer();string received="";
        Func<object,string,object[],bool> send=(session,method,args)=>{received=method+(args.Length>0?args[0].ToString():"");return session==player;};
        Check(Players.Command(player,"prev",send)=="disabled"&&Players.Command(player,"play",send)=="disabled"&&received=="","disabled media actions do not fall through to global commands");
        Check(Players.Command(player,"pause",send)=="ok"&&received=="TryPauseAsync"&&Players.Command(player,"next",send)=="ok"&&received=="TrySkipNextAsync","media commands sent to selected source");
        Check(Players.Command(player,"seek101",send)=="disabled"&&Players.Command(player,"seek50",send)=="ok"&&received=="TryChangePlaybackPositionAsync600000000","seek bounded to session timeline");
        var map=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,string>>(Scenes.Catalogue());
        Check(map.Count==40&&Scenes.Ids.All(id=>map["poster/"+id]==Download.Hash(Looks.Resource("scene"+id+".png"))&&map[id+"/wide60"].Length==64),"exact four posters and 36 signed video digests");
        Check(GitHubUpdates.Version(21000)=="2.10.0","two-digit minor release number");
    }
    static void CheckWorkday(string dir){
        var js=new System.Web.Script.Serialization.JavaScriptSerializer();
        var config=DeckConfig.Initial(0);
        Check(config.Days[0].Do[0]=="tracker"&&config.Days[1].Do[0]=="deck","independent startup actions");
        config.Days[1].Do[4]="player";config.Days[0].Delay[2]=30;
        var copy=DeckConfig.Read(js.Serialize(config));
        Check(copy.Days[1].Do[4]=="player"&&copy.Days[0].Delay[2]==30,"day rules roundtrip");
        foreach(var cmd in new[]{"run.exe","player","summary"}){
            config.Days[0].Do[1]=cmd;
            bool blocked=false;
            try{config.Days[0].Validate();}catch(FormatException){blocked=true;}
            Check(blocked,"reject wrong action "+cmd);
        }
        var file=Path.Combine(dir,"days.json");
        var today=DateTime.Today;
        long at=new DateTimeOffset(today.AddHours(11)).ToUnixTimeSeconds();
        long reset=new DateTimeOffset(today.AddDays(2)).ToUnixTimeSeconds();
        File.WriteAllText(file,js.Serialize(new[]{
            new DailyTotals{date=DailyStats.DateKey(today.AddDays(-33)),reset=reset,spent=70,shots=80},
            new DailyTotals{date=DailyStats.DateKey(today.AddDays(-3)),reset=reset-604800,spent=80},
            new DailyTotals{date=DailyStats.DateKey(today.AddDays(-2)),reset=reset,spent=10},
            new DailyTotals{date=DailyStats.DateKey(today.AddDays(-1)),reset=reset,spent=20}
        }));
        DailyStats.Init(file,true);
        var schedule=new WorkSchedule{Days=127};
        var pace=new WorkSchedule.Day{measuredToday=true,spent=5};
        Func<long,long,string> estimate=(measured,end)=>js.Serialize(DailyStats.Forecast(schedule,at,measured,end,45,pace));
        Check(estimate(at,reset).Contains("\"balance\":30")&&estimate(at,reset).Contains("\"samples\":2"),"quota outlook excludes different reset and counts today once");
        Check(estimate(at-700,reset).Contains("\"balance\":null")&&estimate(at,reset+60).Contains("\"balance\":null"),"no projection with stale or insufficient data");
        Workday.Reset();
        Func<string,int,Workday.Row> row=(phase,sec)=>new Workday.Row{key="sampleKey",name="private title",phase=phase,at=at+sec,watch=at+1,reminder=at+7,unread=phase=="done"};
        Workday.Observe(new[]{row("run",0)},at,at,reset,10,0);
        Check(Workday.Feed(at).Contains("\"events\":[]")&&!Workday.Feed(at).Contains("private title"),"no historical noise or surplus names");
        Workday.Presence(false,true,at+1);
        Workday.Presence(true,true,at+2);
        Workday.Presence(false,false,at+3);
        Workday.Observe(new[]{row("done",4)},at+5,at+5,reset,12,0);
        Check(Workday.Feed(at+5).Contains("\"summary\":null")&&!Workday.Watching("sampleKey",at+1),"camera return while locked and single finish notification");
        Workday.Presence(true,false,at+6);
        for(int i=7;i<=8;i++)Workday.Observe(new[]{row("done",4)},at+i,at+5,reset,12,0);
        var feed=Workday.Feed(at+8);
        Check(feed.Contains("\"spent\":2")&&feed.Contains("\"done\":1")&&feed.Contains("\"unread\":1")&&feed.Contains("\"duration\":5"),"combined return, task results and valid quota delta");
        Check(feed.Split(new[]{"\"phase\":\"remind\""},StringSplitOptions.None).Length==2,"timer fires only once");
        Workday.Presence(false,true,at+9);Workday.Presence(false,false,at+10);
        Workday.Observe(new[]{row("done",4)},at+11,at+11,reset,12,0);
        Check(Workday.Feed(at+11).Contains("\"summary\":null"),"no changes, no interruption");
        Workday.Presence(false,true,at+12);
        Workday.Observe(new[]{row("run",13)},at+13,at+13,reset,12,0);
        Workday.Presence(false,false,at+14);
        Workday.Observe(new[]{row("done",15)},at+15,at+15,reset+604800,1,0);
        feed=Workday.Feed(at+15);
        Check(feed.Contains("\"spent\":null")&&!feed.Contains("\"signal\":3")&&!Workday.Silent,"no cross-week delta or sound during absence");
        Workday.Observe(new[]{row("run",16)},at+16,at+16,reset,1,0);
        Workday.Observe(new[]{row("done",17)},at+17,at+17,reset,1,0);
        Check(!Workday.Feed(at+17).Contains("\"signal\":3"),"consumed completion reminder does not repeat after a new run");
        var ended=row("done",19);ended.signal=2;ended.muted=true;
        Workday.Observe(new[]{ended},at+19,at+19,reset,1,0);
        Check(Workday.Feed(at+19).Contains("\"signal\":2"),"vibration independent of muted PC sound");
        Workday.Beat(1,true,true,342,80,false,at);
        Workday.Beat(2,false,false,359,78,true,at+5);
        Workday.Beat(2,false,false,369,75,false,at+60);
        Workday.Disconnect(false);Workday.Disconnect(false);
        DailyStats.Gesture(1,317,"ok");DailyStats.Gesture(2,0,"zone");
        var stats=DailyStats.Report(30);
        Check(stats.Contains("\"camera\":5")&&stats.Contains("\"video\":5")&&stats.Contains("\"loss\":1")&&stats.Contains("\"peak\":359")&&stats.Contains("\"shots\":0"),"bounded time, temperature, retention and link interruptions");
        Check(stats.Contains("\"latency\":[0,317,0,0]")&&stats.Contains("\"reasons\":[0,1,"),"gesture latency and rejected gesture");
        var from=DeckConfig.Initial(0);
        from.Profiles[0][0]=new Tile("Local","url"){Target="https://example.org/a"};
        from.Profiles[0][1]=new Tile("Other","url"){Target="https://example.org/b"};
        var to=DeckConfig.Read(js.Serialize(from));
        to.Profiles[0][0]=new Tile("New","url"){Target="https://example.org/c"};
        to.Profiles[0][1]=from.Profiles[0][0];
        DailyStats.Count(t=>{t.tiles[0]=4;t.tiles[1]=7;});
        DailyStats.Layout(from,to);
        Check(DailyStats.Report(1).Contains("\"tiles\":[0,4,"),"tile counts follow moved apps without inheriting replaced shortcuts");
        DailyStats.Flush(true);
        var data=File.ReadAllText(file);
        Check(!data.Contains("private title")&&!data.Contains("sampleKey")&&!data.Contains("example.org"),"aggregate privacy");
        DailyStats.Enable(false);DailyStats.Count(t=>t.active=123);
        Check(DailyStats.Report(7).Contains("\"history\":[]")&&estimate(at,reset)=="null","opt out hides data and suspends estimates");
        DailyStats.Enable(true);
        Check(!DailyStats.Report(7).Contains("\"active\":123"),"opt out stops recording");
        DailyStats.Clear();Workday.Reset();
        Check(!File.Exists(file)&&Workday.Feed(at).Contains("\"events\":[]"),"clear local counters and event log");
    }
    static void Check216(){
        var plan=new DisplayPlan();plan.Validate();
        Check(plan.Mode==0&&plan.Active(1,2)&&plan.Index(1)==0,"single feed on cloned monitors");
        plan.Mode=4;plan.Idle=1;
        Check(!plan.Active(0,2)&&plan.Active(1,2)&&plan.HasClock(0,2)&&plan.Active(0,1)&&plan.Index(0)==1,"single display and dock removal fallback");
        plan.Mode=2;
        Check(plan.Index(1)==1&&plan.Index(0)==0&&plan.Items[0].Same(plan.Items[1]),"two independent options, identical movie can share its clock");
        var rects=AwayDesktop.Regions(new[]{new System.Windows.Rect(0,0,1920,1080),new System.Windows.Rect(-1920,-60,1920,1200)},30);
        Check(rects[0].Left==1950&&rects[1].Left==0&&rects[0].Top==60,"offset displays, negative origin and bezel");
        var span=new System.Windows.Rect(0,0,3840,1080);
        Check(AwayDesktop.Frame(span,1920,1080,false,0).Left==960&&AwayDesktop.Frame(span,1920,1080,true,50).Top==-540&&AwayDesktop.Frame(span,3840,1080,true,75)==span,"span, contain and cover geometry");
        plan.Items[0].Kind=6;plan.Items[0].File="https://invalid.invalid/no.mp4";
        try{plan.Validate();throw new Exception("URL accepted");}catch(FormatException){}
        var resumed=new PresenceLease();
        resumed.Step(1,1,0,100,0,0,true);
        resumed.Step(2,2,60,1300,0,61000,false);
        Check(!resumed.Visible,"veto holds off the desktop while the panel is away");
        resumed.Step(3,2,61,2400,0,62000,true);
        Check(resumed.Visible,"same live session can resume after AC or game veto");
        resumed.Suspend();resumed.Step(4,2,62,3500,0,63000,true);
        Check(resumed.Visible,"retry a transient screen change without a new departure");
        resumed.Cancel();resumed.Step(5,2,63,4600,0,64000,false);resumed.Step(6,2,64,5700,0,65000,true);
        Check(!resumed.Visible,"pause does not undo a manual exit");
        resumed.Reset();resumed.Step(7,2,65,6800,0,66000,true);
        Check(!resumed.Visible,"a hard reset still requires a face");
        var c=DeckConfig.Initial(0);
        var media=new GameData();
        c.AwayPlan.Items[0].File=@"C:\private\local-video.mp4";
        c.AwayPlan.Items[0].Kind=6;
        c.PcAwaySkip="secret-app.exe";
        var wire=c.PublicState("probe");
        Check(wire.Contains("awaySettings")&&!wire.Contains("secret-app")&&!wire.Contains("local-video"),"panel learns source kinds, not local PC paths or exclusions");
        var edit="away/1/1/45/50/4/1/30/2/6/3".Split('/');
        Check(c.AcceptAway(edit,media)&&c.PcAwayDelay==30&&c.AwayPlan.Mode==2&&c.AwayPlan.Items[1].Kind==3&&
            c.Instruments.Delay==45&&c.Instruments.Dim==50&&c.Instruments.Scene==4,"accept shared fields, preserve local source");
        Check(AwayDesktop.AwayScene(c,0)==4&&AwayDesktop.AwayScene(c,6)==6&&c.Scene==1,"mirror actual Away choice, never the default Art scene");
        var before=c.Json();
        foreach(string invalid in new[]{"away/1/1/45/50/4/1/30/2/6/6","away/1/1/45/50/4/1/30/2/6/7","away/1/1/45/50/4/1/30/2/6/0",
            "away/1/1/45/50/3/1/30/2/6/3","away/1/1/45/95/4/1/30/2/6/3","away/1/1/45/50/4/1/1/2/6/3",
            "away/1/1/45/50/4/1/30/2/6/3/4","away/1/1/45/50/4/1/30/2/6/path"})
            Check(!c.AcceptAway(invalid.Split('/'),media)&&c.Json()==before,"reject invalid panel edit atomically");
        c.Instruments.Sync=false;Check(!c.AcceptAway(edit,media),"no PC writes when shared settings are off");
        c.Instruments.Sync=true;media.Image="sample.jpg";edit[5]="3";
        Check(c.AcceptAway(edit,media)&&DeckConfig.Read(c.Json()).Instruments.Scene==3,"shared custom phone slot survives reload");
        var phone=new PresenceLease();
        phone.Step(1,1,0,14000,0,0,true);phone.Step(2,2,6,15000,0,4000,true);
        Check(!phone.Visible,"phone timing respects five seconds of PC idle");
        phone.Step(3,2,7,16000,0,5000,true);Check(phone.Visible,"follow actual phone absence without another delay");
        var x=new PresenceLease();
        Check(AwayDesktop.Excluded("Zoom.exe, POWERPNT.exe","powerpnt")&&
            !AwayDesktop.Excluded("Zoom.exe, POWERPNT.exe","zoomchat")&&!AwayDesktop.Excluded(null,""),"foreground screen saver exceptions use exact names");
        x.Step(1,2,70,1000,30,41000,true);Check(!x.Visible,"no overlay before face");
        x.Step(2,1,0,2000,30,0,true);x.Step(3,2,29,3100,30,40000,true);
        Check(!x.Visible,"wait for presence delay");
        x.Step(4,2,30,4100,30,13000,true);Check(!x.Visible,"wait for keyboard and mouse idle");
        x.Step(5,2,31,5200,30,32000,true);Check(x.Visible,"both thresholds arm desktop");
        Check(!x.Step(4,1,0,5300,30,0,true)&&x.Visible,"ignore late phone packet");
        x.Cancel();x.Step(6,2,70,5550,30,45000,true);Check(!x.Visible,"manual dismiss stays dismissed");
        x.Step(7,1,0,6000,30,0,true);x.Step(8,2,65,6200,30,65000,true);
        x.Step(9,1,0,6250,30,65000,true);Check(!x.Visible,"return clears all screens");
        x.Step(10,2,61,6600,30,61000,true);Check(x.Visible&&!x.Expired(12599)&&x.Expired(12600),"six second USB lease");
        x.Step(1,2,77,13001,30,77000,true);Check(!x.Visible,"reconnect requires a face");
        x.Step(2,1,0,13100,30,0,true);x.Step(3,2,77,13300,30,77000,false);Check(!x.Visible,"battery, lock, game and pause veto presence");
        Check(!DeckHost.DraftWindow(false,2,true,true,true)&&!DeckHost.DraftWindow(false,1,true,true,false)&&
            !DeckHost.DraftWindow(true,1,true,true,true)&&!DeckHost.DraftWindow(false,1,true,false,true)&&
            DeckHost.DraftWindow(false,1,true,true,true),"refuse ambiguous draft destinations");
        Check(PanelActions.Program("chrome.exe",2)=="youtube"&&PanelActions.Program("1cv8",0)=="1c"&&
            PanelActions.Program("cmd",0)=="","fixed shortcut scopes only");
        var cfg=DeckConfig.Initial(0);
        cfg.Profiles[0][0]=new Tile("Site","url"){Target="https://example.org/not-exported"};
        var safe=LayoutExchange.Create(cfg,false).Json();
        Check(!safe.Contains("not-exported")&&!safe.Contains("Site")&&!safe.Contains("Spaces"),"portable export contains no targets by default");
        var f=LayoutExchange.Parse(safe);f.Apply(cfg);cfg.Validate();
        var full=LayoutExchange.Parse(LayoutExchange.Create(cfg,true).Json());
        full.Links[0]="exe|foreign.exe";
        Check(!full.Reorder(cfg,true)&&cfg.Profiles[0][0].Kind=="url","foreign launcher cannot be imported");
        bool reject=false;
        try{LayoutExchange.Parse(safe.Replace("clock","untrusted"));}catch(FormatException){reject=true;}
        Check(reject,"unknown widget rejected");
        foreach(var blocks in LayoutExchange.Templates){cfg.Desk.Blocks=blocks.ToArray();cfg.Validate();}
        Check(cfg.PcAway&&cfg.PcAwayDelay==0,"follow phone delay by default and six presets");
    }
    static void CheckDesk(){
        Check216();
        var data=DeckConfig.Initial(0);
        data.Validate();
        Check(data.Desk.Blocks.SequenceEqual(new[]{"clock","device","limits","tasks","apps"})&&data.Desk.Minutes==25&&data.Desk.Silence,"approved sections and focus defaults");
        var tiles=data.Profiles[0];
        tiles[1]=new Tile("Site","url"){Target="https://example.org/private"};
        string thread="local-private-thread";
        Check(!data.Desk.Assign(thread,tiles,new[]{1,1})&&!data.Desk.Assign(thread,tiles,new[]{-1})&&!data.Desk.Assign(thread,tiles,new[]{8})&&
            !data.Desk.Assign(thread,tiles,new[]{0,1,2,3,4,5}),"reject repeated, foreign, non-launch and excessive workspace slots");
        Check(data.Desk.Assign(thread,tiles,new[]{1,0})&&data.Desk.HasSpace(thread),"bind two local buttons");
        var saved=DeckConfig.Read(data.Json());
        Check(!saved.Json().Contains(thread)&&!saved.PublicState("rev").Contains("private")&&!saved.PublicState("rev").Contains("Spaces"),"no chat or executable targets in layout payload");
        tiles=saved.Profiles[0];var tmp=tiles[1];tiles[1]=tiles[3];tiles[3]=tmp;
        Check(saved.Desk.Links(thread,tiles).SequenceEqual(new[]{3,0}),"workspace follows a moved button");
        tiles[3].Target="https://example.org/replaced";
        Check(saved.Desk.Links(thread,tiles).SequenceEqual(new[]{0})&&!saved.Panels[1].HasSpace(thread),"no implicit target replacement or profile crossover");
        Check(saved.Desk.Assign(thread,tiles,new int[0])&&!saved.Desk.HasSpace(thread),"remove a workspace");
        var old=new DailyTotals{date="2026-12-20",modes=new[]{1,2,3,4,5,6}};
        Check(old.Valid()&&old.modes.Length==10&&old.modes[5]==6&&old.modes[9]==0,"preserve pre-2.15 daily totals");
        long total,idle;
        Check(DeckHost.CpuCounters("cpu  10 5 7 110 3 2 4 1 11 0",out total,out idle)&&total==142&&idle==113&&
          !DeckHost.CpuCounters("cpu 2 3 ? 5 6",out total,out idle),"phone CPU counts include iowait and exclude guest duplication");
        FocusSession.Configure(data.Desk,true);
        Check(FocusSession.Do("start",data.Desk)=="ok"&&FocusSession.Quiet&&FocusSession.Do("start",data.Desk)=="busy","focus session and double tap");
        Check(FocusSession.Do("pause",data.Desk)=="ok"&&!FocusSession.Quiet&&FocusSession.Do("start",data.Desk)=="ok"&&FocusSession.Quiet,"pause and resume focus");
        Check(FocusSession.Do("reset",data.Desk)=="ok"&&!FocusSession.Quiet,"reset restores notifications");
        data.Desk.Silence=false;
        Check(FocusSession.Do("start",data.Desk)=="ok"&&!FocusSession.Quiet,"respect opt-out for focus silence");
        FocusSession.Configure(data.Desk,true);
    }
    [STAThread]static void Main(string[] args){
        StudioWindow.EnableDpi();
        Application.EnableVisualStyles();
        string dir=Path.GetFullPath(args[0]);
        CheckDesk();CheckAmbient(dir);CheckSwitches(dir);CheckWorkday(dir);
        DeckConfig.Config=Path.Combine(dir,"test.json");
        var c=DeckConfig.Initial(0);
        c.Save();
        Check(DeckConfig.Load(1).Active==0,"work persisted");
        var t=new Tile("Тест","url"){Target="https://example.org/private"};
        Check(DeckConfig.Problem(t,true)==null,"https");
        c.Profiles[0][0]=t;
        Check(!c.PublicState("rev").Contains("private"),"paths stay on PC");
        Check(DeckConfig.Problem(new Tile("x","url"){Target="file:///C:/test"},true)!=null,"reject file scheme");
        Check(DeckConfig.Problem(new Tile("x","exe"){Target=@"C:\test.cmd"},false)!=null,"reject command scripts");
        Check(DeckConfig.Problem(new Tile("x","exe"){Target=Path.Combine(Environment.SystemDirectory,"notepad.exe")},true)==null,"installed program");
        Check(DeckConfig.Problem(new Tile("x","folder"){Target=dir},true)==null,"local folder");
        var flags=BindingFlags.Static|BindingFlags.NonPublic;
        var publish=typeof(DeckHost).GetMethod("Publish",flags);
        var rev=typeof(DeckHost).GetField("revision",flags);
        publish.Invoke(null,new object[]{c});
        string r=(string)rev.GetValue(null);
        Check(DeckHost.Resolve(r+"/0")==t&&DeckHost.Resolve(r+"/9")==null,"button references");
        c.Active=1;c.Save();publish.Invoke(null,new object[]{c});
        Check(DeckHost.Resolve(r+"/0")==null,"stale button rejected");
        Check(DeckConfig.Load(0).Active==1&&DeckConfig.Load(0).Profiles[0][0].Target==t.Target,"independent profiles");
        var game=new GameData();game.Maps.Add(new GameMap{Title="Demo",Exe="SampleGame"});
        game.Validate();Check(Games.Match(game,"samplegame")==0&&Games.Match(game,"other")==-1,"only the configured foreground name");
        Check(!Games.Press("bad/0/1"),"inactive game ignored");
        game.Maps[0].Codes[0]="F13";Check(!game.Maps[0].Valid(),"unknown key rejected");
        string oldHome=Environment.GetEnvironmentVariable("CODEX_HOME");
        var home=Path.Combine(dir,"codex-"+Guid.NewGuid().ToString("N"));
        var logs=Path.Combine(home,"sessions","2026","12","01");
        Directory.CreateDirectory(logs);
        Environment.SetEnvironmentVariable("CODEX_HOME",home);
        var js=new System.Web.Script.Serialization.JavaScriptSerializer();
        Func<DeckConfig,Board> board=cfg=>js.Deserialize<Board>(CodexStats.Read(DeckConfig.Read(cfg.Json())));
        Func<int,string> log=i=>Path.Combine(logs,"rollout-2026-12-01T10-0"+i+"-00-"+i.ToString("D36")+".jsonl");
        File.WriteAllText(Path.Combine(home,"session_index.jsonl"),js.Serialize(new{id=1.ToString("D36"),thread_name="Private title"})+"\n");
        var prefs=DeckConfig.Initial(0);
        Check(board(prefs).tasks.Length==0,"absent data stays unknown");
        var now=DateTimeOffset.UtcNow;
        Func<int,int,int,string> metric=(seconds,used,minutes)=>js.Serialize(new{
            timestamp=now.AddSeconds(seconds).ToString("o"),type="event_msg",payload=new{
                type="token_count",info=used<0?null:new{last_token_usage=new{total_tokens=used},model_context_window=5000},
                rate_limits=minutes==0?null:new{limit_id="codex",primary=new{used_percent=minutes==300?8:0,window_minutes=minutes}}}})+"\n";
        File.WriteAllText(log(1),metric(-8000,1000,300));
        var one=board(prefs);
        Check(one.tasks.Length==1&&one.tasks[0].used==1000&&one.tasks[0].capacity==5000&&one.second==null,"idle fallback preserves last reading and missing limit");
        prefs.Session=log(1);
        prefs=DeckConfig.Read(prefs.Json());
        Check(prefs.Session==null&&prefs.Pins[0].File==log(1),"upgrade the 2.2 session once");
        prefs.Pins[0].Label="Панель";
        File.WriteAllText(log(2),metric(-28,2300,0));
        File.WriteAllText(log(3),metric(-36,3200,0)+metric(-5,-1,10080)+"{\"type\":\"event_msg\"");
        File.WriteAllText(log(4),metric(-42,4100,0));
        File.WriteAllText(log(5),metric(-45,200,0));
        File.WriteAllText(log(6),"{\"type\":\"session_meta\",\"payload\":{\"source\":{\"subagent\":{}}}}\n"+metric(-1,899,300));
        File.WriteAllText(log(9),metric(-50,300,0));
        var legacy=DeckConfig.Read(prefs.Json());legacy.Pins=legacy.Pins.Take(4).ToArray();
        Check(DeckConfig.Read(legacy.Json()).Pins.Length==6&&DeckConfig.Read(legacy.Json()).Pins[0].Label=="Панель","migrate four pins and preserve labels");
        var multi=board(prefs);
        Check(multi.tasks.Length==6&&multi.tasks.Select(x=>x.used).SequenceEqual(new int?[]{1000,2300,3200,4100,200,300}),"one old pin, five latest tasks and no worker");
        Check(multi.first.minutes==10080&&multi.first.used==0&&multi.second==null&&multi.limitsAt==now.AddSeconds(-5).ToUnixTimeSeconds(),"new weekly-only snapshot replaces older 5h reading including zero usage");
        Check(multi.tasks[0].pinned&&multi.tasks[0].name=="Панель"&&multi.tasks[2].time==now.AddSeconds(-36).ToUnixTimeSeconds(),"pinned label and separate context time");
        File.AppendAllText(log(4),metric(-3,0,0));
        var again=board(prefs);
        Check(again.tasks[3].used==0&&again.tasks[3].key==multi.tasks[3].key,"a fresh event updates the same card with a real zero");
        prefs.FillRecent=false;
        var fixedOnly=board(prefs);
        Check(fixedOnly.tasks.Length==1&&fixedOnly.first.minutes==10080,"pinned-only view still reads account limits from other tasks");
        prefs.Pins[2]=new CodexPin{File=log(7),Label="Нет замера"};
        var missing=board(prefs);
        Check(missing.tasks[1].used==null&&missing.tasks[1].time==0,"missing pin stays empty instead of changing identity");
        Check(CodexStats.Sessions(prefs).Any(x=>x.Value.Contains("Private title")),"local title in Windows picker");
        string response=CodexStats.Read(prefs);
        Check(!response.Contains("Private")&&!response.Contains("rollout")&&!response.Contains("00000000")&&!response.Contains("sessions"),"no local titles, paths or session IDs on phone");
        Check(!CodexStats.Allowed(Path.Combine(logs,@"..\01\rollout-test.jsonl"))&&!CodexStats.Allowed(Path.Combine(dir,"rollout-test.jsonl")),"reject unrelated paths and traversal");
        prefs.Pins[1]=new CodexPin{File=log(1).ToUpperInvariant()};
        bool duplicate=false;try{prefs.Validate();}catch(FormatException){duplicate=true;}
        Check(duplicate,"reject duplicate pins");
        prefs.Pins[1]=null;
        var unpinned=DeckConfig.Read(prefs.Json());unpinned.Pins=new CodexPin[4];
        Check(board(unpinned).tasks.Length==0,"unpin all does not revive legacy pin");
        var split=Path.Combine(logs,"rollout-2026-12-01T10-30-15-"+8.ToString("D36")+"_"+9.ToString("D36")+".jsonl");
        File.AppendAllText(Path.Combine(home,"session_index.jsonl"),js.Serialize(new{id=8.ToString("D36"),thread_name="Split session"})+"\n");
        Func<string,string> turn=name=>js.Serialize(new{timestamp=now.ToString("o"),ordinal=500,type="event_msg",payload=new{type=name}})+"\n";
        File.WriteAllText(split,js.Serialize(new{type="session_meta",payload=new{id=8.ToString("D36")}})+"\n"+turn("task_started")+new string('x',650000)+"\n"+metric(-1,500,0));
        // Simulate a restart during a long turn, with the marker outside the recent scan.
        using(var largeTurn=new FileStream(split,FileMode.Append,FileAccess.Write)){
            largeTurn.SetLength(largeTurn.Length+34L*1024*1024);
        }
        File.AppendAllText(split,"\n"+metric(-1,500,0));
        var settings=DeckConfig.Initial(0);
        settings.Pins[0]=new CodexPin{File=split};
        Check(board(settings).tasks[0].busy==true&&!CodexStats.Read(settings).Contains("Split session"),"working status past large output with default title privacy");
        File.AppendAllText(split,metric(0,540,0));
        Check(board(settings).tasks[0].phase=="run","long turn survives a new usage reading without scanning earlier output again");
        settings.ShowTitles=true;
        Check(board(settings).tasks[0].name=="Split session","two IDs use metadata ID instead of trailing ID");
        File.AppendAllText(split,turn("task_complete"));
        Check(board(settings).tasks[0].busy==false,"a completed turn is waiting");
        File.AppendAllText(split,turn("task_started")+turn("turn_aborted"));
        Check(board(settings).tasks[0].busy==false,"cancelled turn stops activity");
        File.AppendAllText(split,turn("task_started"));
        File.AppendAllText(split,js.Serialize(new{timestamp=now.ToString("o"),type="response_item",payload=new{type="function_call",name="request_user_input_async"}})+"\n");
        Check(board(settings).tasks[0].phase=="ask","explicit request needs user input");
        File.AppendAllText(split,js.Serialize(new{timestamp=now.ToString("o"),type="response_item",payload=new{type="message",role="user",content=new[]{new{type="input_text",text="<send_user_message_question_reply>"}}}}).Replace("\\u003c","<").Replace("\\u003e",">")+"\n");
        Check(board(settings).tasks[0].phase=="run","reply resumes task");
        settings.Pins[0].Label="Alias";
        Check(board(settings).tasks[0].busy==true&&board(settings).tasks[0].name=="Alias","resumed task and label override");
        for(int i=10;i<42;i++)File.WriteAllText(log(i),metric(-i,100+i,0));
        Check(CodexStats.Sessions(settings).Length>32,"picker includes more than 24 tasks and excludes workers");
        CheckReceipts(home,logs,turn);
        var weekPath=Path.Combine(dir,"week.jsonl");
        Func<int,int,string> cumulative=(dt,total)=>js.Serialize(new{timestamp=now.AddSeconds(dt).ToString("o"),type="event_msg",
            payload=new{type="token_count",info=new{total_token_usage=new{total_tokens=total}}}})+"\n";
        long unix=now.ToUnixTimeSeconds();int errors;
        File.WriteAllText(weekPath,cumulative(-12*86400,1000)+cumulative(-7200,1300)+cumulative(-650,1300)+cumulative(-30,1320));
        Check(WeekIndex.Compute(new[]{weekPath},unix,out errors)[weekPath]==320&&errors==0,"seven days use cumulative deltas and skip repeated totals");
        string partial=cumulative(-2,1400);
        File.AppendAllText(weekPath,partial.Substring(0,40));
        Check(WeekIndex.Compute(new[]{weekPath},unix,out errors)[weekPath]==320,"incomplete analytics line deferred");
        File.AppendAllText(weekPath,partial.Substring(40));
        Check(WeekIndex.Compute(new[]{weekPath},unix,out errors)[weekPath]==400,"append counted only once");
        Check(WeekIndex.Compute(new[]{weekPath},unix+8*86400,out errors).Count==0,"rolling window evicts old hours");
        var schedule=settings.Schedule;
        long monday=new DateTimeOffset(2026,12,14,9,0,0,TimeSpan.Zero).ToUnixTimeSeconds();
        var utc=TimeZoneInfo.Utc;
        long reset=monday+604800;
        var week=schedule.Measure(monday+33*3600,monday+33*3600,reset,48,31,utc);
        Check(week.work&&week.plan==20&&week.spent==17&&week.sinceReset==null,"daily use is a difference, not total use or an hourly average");
        var first=schedule.Measure(monday+600,monday+600,reset,6,97,utc);
        Check(first.spent==6&&first.sinceReset=="09:00"&&first.plan==20,"first day has the whole budget after a reset");
        var late=schedule.Measure(monday+14*3600,monday+14*3600,reset,6,null,utc);
        Check(late.spent==first.spent&&late.plan==first.plan,"evening target matches morning target");
        Check(!schedule.Measure(monday+5*86400,monday+5*86400,reset,50,48,utc).work,"weekend reports spending without a daily target");
        Check(schedule.Measure(monday+86400,monday+86400,reset,48,null,utc).spent==null&&
              schedule.Measure(monday+86400,monday+86400,reset,30,40,utc).spent==null,"no invented baseline or negative daily use");
        long midnight=monday+15*3600;
        var previous=schedule.Measure(midnight+3,midnight-1,reset,17,0,utc);
        Check(!previous.measuredToday&&previous.spent==null,"do not label yesterday's recent reading as today");
        var east=TimeZoneInfo.CreateCustomTimeZone("Local+3",TimeSpan.FromHours(3),"Local","Local");
        Check(WorkSchedule.Midnight(midnight-2*3600,east)==midnight-3*3600,"midnight uses the PC timezone");
        Check(schedule.Measure(reset,monday,reset,20,0,utc)==null&&schedule.Measure(monday,monday,reset+1,20,0,utc)==null,"no expired or mismatched window");
        Check(new WorkSchedule{Days=96}.Measure(monday,monday,reset,5,null,utc).plan==50,"custom working days");
        Check(new WorkSchedule{Enabled=false}.Measure(monday,monday,reset,0,null,utc)==null,"disabled daily plan");
        string history=Path.Combine(dir,"daily.jsonl");
        Func<long,double,long,string> reading=(at,value,boundary)=>js.Serialize(new{timestamp=DateTimeOffset.FromUnixTimeSeconds(at).ToString("o"),
            type="event_msg",payload=new{type="token_count",rate_limits=new{limit_id="codex",secondary=new{used_percent=value,window_minutes=10080,resets_at=boundary}}}})+"\n";
        string before=reading(midnight-18,12,reset),after=reading(midnight,16,reset);
        File.WriteAllText(history,String.Concat(Enumerable.Repeat(before,3400))+reading(midnight-4,14,reset)+reading(midnight-2,99,reset-300)+String.Concat(Enumerable.Repeat(after,2400)));
        double opening;
        Check(CodexStats.BeforeDay(history,midnight,reset,0,out opening)==(midnight-4)*1000&&opening==14,"resumed chat crosses midnight, ignore other reset IDs and samples at midnight");
        Check(CodexStats.BeforeDay(history,midnight,reset,(midnight-3)*1000,out opening)==0,"older chat cannot replace a newer opening sample");
        File.WriteAllText(history,reading(midnight-2,0,reset)+new string('a',950000)+"\n"+after);
        Check(CodexStats.BeforeDay(history,midnight,reset,0,out opening)==(midnight-2)*1000&&opening==0,"skip a large tool result and retain a genuine zero");
        string thread=Guid.NewGuid().ToString("D"),sent=null;
        Action<string> capture=url=>sent=url;
        Check(DeckHost.NavigateThread(thread,()=>true,()=>0,capture)=="closed"&&
            DeckHost.NavigateThread(thread,()=>true,()=>2,capture)=="multiple"&&
            DeckHost.NavigateThread(thread,()=>false,()=>1,capture)=="unsupported"&&sent==null,"no navigation without exactly one Codex window and verified protocol");
        Check(DeckHost.NavigateThread("new",()=>true,()=>1,capture)=="missing"&&
            DeckHost.NavigateThread(thread+"?prompt=example",()=>true,()=>1,capture)=="missing"&&sent==null,"no free-form URI or prompt accepted");
        Check(DeckHost.NavigateThread(thread,()=>true,()=>1,capture)=="requested"&&sent=="codex://threads/"+thread,"only the local thread link is dispatched");
        Check(CodexStats.LocalThread("ffffffffffff",prefs)==null&&CodexStats.LocalThread(thread,prefs)==null,"no navigation outside visible card keys");
        bool invalidDays=false;
        try{new WorkSchedule{Days=0}.Validate();}catch(FormatException){invalidDays=true;}
        Check(invalidDays&&DeckConfig.Read(c.Json()).Schedule.Days==31,"nonempty schedule and settings round trip");
        var oldConfig=js.Deserialize<DeckConfig>("{\"Monitor\":{\"Day\":100,\"Night\":30}}");
        Check(oldConfig.Schedule.Enabled&&oldConfig.Schedule.Days==31&&oldConfig.Monitor.Day==100&&oldConfig.Monitor.DimIdle,"upgrade preserves brightness and adds day schedule");
        long end=monday+5400;
        var energyLog=EnergyHistory.Parse("ignored\n  DXE25|"+monday+"|98|305|2|1|1|0\n"+
            "DXE25|"+(monday+600)+"|98|295|0|0|2|1\n"+
            "DXE25|"+(monday+1800)+"|90|289|0|0|2|1\n"+
            "DXE25|"+(monday+2400)+"|89|280|0|0|2|1\n"+
            "DXE25|"+(monday+4200)+"|85|282|2|1|1|0\n"+
            "DXE25|"+end+"|87|293|2|1|1|1\n"+
            "DXE25|"+end+"|101|500|8|0|0|1\n",end);
        var report=energyLog.Read(monday,end);
        Check(energyLog.Samples.Length==6&&report.First==98&&report.Last==87&&report.Peak==305,"read only valid Android battery records");
        Check(report.Known==3600&&report.High==1800&&report.Powered==1800&&report.ScreenOff==1800,"strictly above 90, supply and screen independent, no restart interpolation");
        Check(energyLog.Read(monday+300,monday+900).Powered==300&&energyLog.Read(monday+300,monday+900).Known==600,"clip intervals to report boundaries");
        var gap=EnergyHistory.Parse("DXE25|"+monday+"|98|305|2|1|1|1\nDXE25|"+(monday+6000)+"|85|302|0|0|0|1",monday+6000);
        Check(gap.Read(monday,monday+6000).Known==0,"unknown time after a silent gap");
        var currentMeter=new EnergyHistory.Point{At=end+120,Level=87,Plug=2,Screen=1,Link=1,Temp=299,Continuous=true};
        Check(energyLog.WithCurrent(currentMeter).Read(end,end+120).High==0&&
            energyLog.WithCurrent(currentMeter).Read(end,end+120).Known==120&&energyLog.Samples.Length==6,"fresh connected endpoint leaves the Android journal intact");
        currentMeter.At=end+1300;
        Check(energyLog.WithCurrent(currentMeter)==energyLog,"no extension into missing history");
        Check(oldConfig.Monitor.OutsideSeconds==10,"existing monitor keeps its 10 second timeout");
        var longer=new MonitorOptions{OutsideSeconds=300};
        longer.Validate();
        Check(js.Deserialize<MonitorOptions>(js.Serialize(longer)).OutsideSeconds==300,"five minute Android timeout survives reload");
        bool rejectedTimeout=false;
        try{new MonitorOptions{OutsideSeconds=-1}.Validate();}catch(FormatException){rejectedTimeout=true;}
        Check(rejectedTimeout,"unsupported screen timeout rejected");
        var options=settings.Monitor;
        Check(!options.Enabled&&options.Brightness(21,false)==80&&options.Brightness(22,false)==20&&options.Brightness(6,false)==20&&options.Brightness(7,false)==80,"monitor opt-in and night boundaries");
        Check(options.Brightness(12,true)==15&&new MonitorOptions{Night=5}.Brightness(1,true)==5,"temperature cap never raises brightness");
        var power=new MonitorState();var mark=DateTime.UtcNow;
        power.OnLock(mark);Check(!power.Tick(mark.AddSeconds(14)),"short Windows lock does not sleep");
        power.Unlock();Check(!power.Tick(mark.AddSeconds(16)),"unlock cancels pending timer");
        power.OnLock(mark);Check(power.Tick(mark.AddSeconds(15))&&power.Paused,"screen sleeps after Windows lock delay");
        power.Suspended=true;power.Unlock();Check(power.Paused,"unlock cannot wake a suspended machine");
        power.Manual=true;power.Suspended=false;Check(power.Paused,"manual sleep persists on resume");
        var window=new ExistingWindow.Window{Class="V8TopLevelFrameSDI",Path=@"C:\Program Files\1cv8\8.3\bin\1cv8c.exe",AppId="",WebId="",ProcessId=""};
        Check(ExistingWindow.Matches(window,"exe",@"C:\Program Files\1cv8\common\1cestart.exe",""),"1C thin client matches 1C starter");
        window.Path=@"C:\Apps\msedge.exe";window.Class="Chrome_WidgetWin_1";window.AppId=ExistingWindow.Telegram;
        Check(ExistingWindow.Matches(window,"telegram","","")&&!ExistingWindow.Matches(window,"max","","")&&!ExistingWindow.Matches(window,"exe",window.Path,""),"Telegram is distinct from MAX and Edge");
        window.AppId=ExistingWindow.Max;
        Check(ExistingWindow.Matches(window,"exe",@"C:\Apps\msedge_proxy.exe","jaadefahflmkfinoajcpnhcejikckjdh")&&!ExistingWindow.Matches(window,"telegram","",""),"MAX shortcut matches existing web app only");
        window.AppId="MSEdge";
        Check(!ExistingWindow.Matches(window,"telegram","","")&&!ExistingWindow.Matches(window,"max","",""),"unrelated Edge window ignored");
        Check(ExistingWindow.SameFolder("file:///C:/Test%20Folder/Downloads/",@"C:\Test Folder\Downloads",true)&&
              !ExistingWindow.SameFolder(@"C:\Test Folder\Downloads\Sub",@"C:\Test Folder\Downloads",true),"Downloads matches its exact folder");
        Check(FrameRate.Calculate(2000,3000,119,3020)==119 && !FrameRate.Calculate(2000,3000,119,9950).HasValue && !FrameRate.Calculate(0,0,0,0).HasValue,"FPS and stale sample");
        game.Maps[0].Disabled=true;Check(Games.Match(game,"SampleGame")==-1,"disabled game never receives keys");
        game.Maps[0].Disabled=false;Check(Games.Match(game,"SampleGame.exe")==0,"EXE suffix");
        CheckPrograms();
        var live=DeckConfig.Read(c.Json());live.Active=0;live.Accent=4;live.Face=2;live.Clock=3;
        live.Session=@"C:\local\private-log-path";var wire=live.PublicState("b");
        Check(!wire.Contains("private")&&wire.Contains("\"font\":2")&&wire.Contains("\"clock\":3")&&wire.Contains("\"accent\":4")&&wire.Contains(Environment.MachineName),"theme and computer name without targets or log file");
        var settings214=DeckConfig.Initial(0);
        var tools214=settings214.Tools[0];
        Check(tools214.Swipe&&tools214.Ribbon.SequenceEqual(ToolOptions.Actions.Take(8))&&
              !tools214.History&&!tools214.Shots&&tools214.Covers&&tools214.PlayerVolume,"ribbon defaults and opt-in data transfer");
        tools214.Phrases[0].Body="private template";tools214.Input="private input";
        tools214.Ribbon[0]="queue";
        Check(settings214.Tools[1].Ribbon[0]=="mic"&&DeckConfig.Read(settings214.Json()).Tools[0].Phrases[0].Body=="private template"&&
            !settings214.PublicState("probe").Contains("private"),"separate ribbon profiles, private source id and template body");
        tools214.Ribbon[0]=tools214.Ribbon[1];bool duplicateRibbon=false;
        try{settings214.Validate();}catch(FormatException){duplicateRibbon=true;}
        Check(duplicateRibbon,"reject duplicate commands");
        tools214.Ribbon=ToolOptions.Actions.Take(12).ToArray();
        settings214.Validate();
        Check(PanelBindings.ValidId("mic")&&PanelBindings.ValidId("queue")&&!PanelBindings.ValidId("lock"),"gesture commands and no gesture lock");
        Check(Transfers.Excluded("KeePassXC")&&Transfers.Excluded("1Password")&&Transfers.Excluded("")&&!Transfers.Excluded("notepad")&&
            !Transfers.SafeText("123456")&&!Transfers.SafeText("password: sample")&&!Transfers.SafeText(new string('t',4097)),"exclude secrets, unknown sources and oversized text");
        Transfers.Configure(settings214);
        Check(Transfers.Run("clips",tools214)=="off"&&Transfers.Run("shots",tools214)=="off"&&!Transfers.CollectText("test","sample"),"both stores disabled");
        tools214.History=tools214.Shots=true;Transfers.Configure(settings214);
        var panelA=ToolOptions.PanelTag("testA");var panelB=ToolOptions.PanelTag("testB");
        Check(!Transfers.AcceptShot("lightshot",panelA),"keyboard screenshots require opt-in");
        tools214.KeyboardPanel=tools214.TextPanel=panelA;Transfers.Configure(settings214);
        Check(Transfers.AcceptShot("lightshot",panelA)&&!Transfers.AcceptShot("lightshot",panelB)&&!Transfers.AcceptShot("other",panelA)&&
            !settings214.PublicState("1").Contains(panelA),"only the paired panel can receive keyboard Lightshot copies");
        var selection215=new Transfers.Selection();
        selection215.Mark(1000);
        Check(Transfers.AcceptShot("",panelA,selection215.Recent(1300))&&!Transfers.AcceptShot("",panelB,true)&&
            !Transfers.AcceptShot("other",panelA,true)&&!Transfers.AcceptShot("",panelA,false),
            "ownerless Lightshot copy requires a matching panel and observed selection");
        Check(!selection215.Recent(2000),"expired selection cannot admit an unrelated bitmap");
        selection215.Reset();
        Check(!selection215.Recent(1100),"next clipboard change consumes the selection");
        Transfers.CollectText("notepad","Local note",panelB);
        Check(!Transfers.Run("clips",tools214).Contains("Local note"),"a different phone cannot see automatic copies");
        Check(!Transfers.AutoText("Код входа 123 567")&&!Transfers.AutoText("123456")&&!Transfers.AutoText("Пароль для сайта")&&
            !Transfers.AutoText("Api_key: sample")&&!Transfers.AutoText("sample29!")&&Transfers.AutoText("Черновик готов"),
            "filter likely codes and passwords before automatic display");
        Transfers.CollectText("notepad","Черновик готов",panelA);
        var visible=Transfers.Run("clips",tools214);
        var liveTicket=(string)js.Deserialize<System.Collections.Generic.Dictionary<string,object>>(visible)["ticket"];
        Transfers.CollectText("notepad","Вторая строка",panelA);
        var clipRefresh=Transfers.Run("clips/"+liveTicket+"/sync/0",tools214);
        Check(visible.Contains("Черновик готов")&&clipRefresh.Contains("Вторая строка")&&clipRefresh.Contains(liveTicket)&&Transfers.VisibleTexts==2,
            "refreshing the open drawer keeps the original paste ticket");
        Transfers.Share(Transfers.Texts().First()[0],false);
        Transfers.CollectText("notepad","Вторая строка",panelA);
        Check(!Transfers.Run("clips",tools214).Contains("Вторая строка"),"manual hide survives repeated copying");
        tools214.KeyboardPanel=tools214.TextPanel=null;Transfers.Configure(settings214);
        Check(Transfers.VisibleTexts==0&&!Transfers.AcceptShot("lightshot",panelA),"withdraw device consent and clear shared history");
        for(int i=0;i<20;i++)Transfers.CollectText("notepad","private"+i);
        var clip=Transfers.Texts().First()[0];
        Check(Transfers.Texts().Length==15&&!Transfers.Run("clips",tools214).Contains("private"),"only approved excerpts leave Windows");
        Transfers.Share(clip,true);
        string clips=Transfers.Run("clips",tools214);
        Check(clips.Contains("private19")&&!clips.Contains("private18"),"per-excerpt confirmation");
        Func<string,string> ticket214=x=>(string)js.Deserialize<System.Collections.Generic.Dictionary<string,object>>(x)["ticket"];
        string pin214="clips/"+ticket214(clips)+"/pin/"+clip;
        Check(Transfers.Run(pin214,tools214)=="ok"&&Transfers.Run(pin214,tools214)=="stale","one-use ticket");
        using(var bmp=new Bitmap(60,40))for(int i=0;i<10;i++)Transfers.Picture(bmp);
        var shots=js.Deserialize<Library214>(Transfers.Run("shots",tools214));
        Check(shots.entries.Length==8&&shots.entries[0].thumb.StartsWith("data:image/jpeg;base64,")&&
            Transfers.Run("shots/"+shots.ticket+"/preview/"+shots.entries[1].id,tools214).StartsWith("data:image/jpeg;base64,"),"gallery limit and preview");
        Check(Transfers.Run("shots/"+shots.ticket+"/delete/"+shots.entries[0].id+"."+shots.entries[1].id,tools214)=="ok"&&Transfers.Count==6&&
            Transfers.Run("shots/"+ticket214(Transfers.Run("shots",tools214))+"/undo/0",tools214)=="ok"&&Transfers.Count==8,"gallery multiselect and undo");
        Transfers.Locked=true;
        Check(Transfers.Run("shots",tools214)=="locked","no snapshots on lock");
        Transfers.Locked=false;settings214.Active=1;Transfers.Configure(settings214);
        Check(Transfers.Count==0&&Transfers.Texts().Length==0,"profile switch clears gallery and history");
        var controls211=DeckConfig.Initial(0);
        var legacy212=new PanelBindings{Hand=new[]{"capture","mute","waiting","recent"},OnlyIn=new[]{"a","","b",""}};
        legacy212.Validate();legacy212.Validate();
        Check(legacy212.Hand[2]=="capture"&&legacy212.OnlyIn[2]=="a"&&legacy212.OnlyIn[0]=="b","one migration with filters");
        legacy212.Hand[0]="capture";legacy212.Hand[2]="waiting";legacy212.Validate();
        Check(legacy212.Hand[0]=="capture","user can reverse migration");
        var custom212=new PanelBindings{Hand=new[]{"tile1","mute","favorite","recent"}};
        custom212.Validate();Check(custom212.Hand[0]=="tile1"&&custom212.Hand[2]=="favorite","retain custom gesture actions");
        Check(PanelActions.Classify("Codex.exe","",false)==1&&PanelActions.Classify("msedge","Video - YouTube - Edge",false)==2&&
              PanelActions.Classify("Excel","YouTube",false)==0&&PanelActions.Classify("game","",true)==3,"foreground gesture contexts");
        custom212.Layers[1].Hand[0]="ytplay";custom212.Validate();
        Check(custom212.Action(2,0)=="ytplay"&&custom212.Action(1,0)=="tile1"&&custom212.Action(2,2)=="favorite","per-pose inheritance");
        for(int i=0;i<36;i++)PanelActions.Record(0,"test",i,"ok");
        Check(PanelActions.History().Length==30&&PanelActions.History()[0][3]=="35 мс","bounded event log");
        Check(controls211.Bindings[0].Hand.SequenceEqual(new[]{"waiting","mute","capture","recent"})&&
           !controls211.Bindings[0].RequirePalm&&!controls211.Bindings[0].InGames,"safe gesture defaults");
        controls211.Bindings[0].Favorite=@"C:\private\test";
        controls211.Bindings[0].OnlyIn[1]="Editor.exe";controls211.Bindings[0].Quick[1]="tile2";
        var wireActions=controls211.PublicState("probe");
        Check(!wireActions.Contains("private")&&!wireActions.Contains("Editor.exe")&&PanelActions.Matches("Editor.exe","EDITOR")&&
            !PanelActions.Matches("editor","Other")&&controls211.Bindings[1].Quick[1]=="players","gesture context, independent profiles and private paths");
        Check(wireActions.Contains("\"direct\":true"),"direct gestures on new profiles");
        controls211.Bindings[0].RequirePalm=true;
        Check(controls211.PublicState("probe").Contains("\"direct\":false"),"optional palm on work profile");
        controls211.Active=1;
        Check(controls211.PublicState("probe").Contains("\"direct\":true"),"independent direct home profile");
        controls211.Active=0;
        controls211.Bindings[0].Hand[0]="arbitrary-action";
        bool invalidHand=false;try{controls211.Validate();}catch(FormatException){invalidHand=true;}
        Check(invalidHand,"reject unknown action");
        live.Pins=prefs.Pins;
        using(var ui=new StudioWindow(live,new GameData(),(dd,gg)=>{})){
            ui.ShowInTaskbar=false;ui.Opacity=0;ui.Show();Application.DoEvents();
            var primary=ui.Controls.OfType<Button>().Single(b=>b.Text=="Сохранить");
            using(var pixels=new Bitmap(primary.Width,primary.Height)){
                primary.DrawToBitmap(pixels,primary.ClientRectangle);
                var center=pixels.GetPixel(primary.Width/2,4);
                var corner=pixels.GetPixel(0,0);
                bool soft=false;
                for(int y=0;y<primary.Height/4;y++)for(int x=0;x<primary.Height/4;x++){
                    Color px=pixels.GetPixel(x,y);
                    if(px!=center&&px!=corner&&px.A==255)soft=true;
                }
                Check(primary.Region==null&&center!=corner&&soft,"rounded button corners contain antialiased edge pixels");
            }
            for(int i=0;i<10;i++){
                ui.Navigate(i);Application.DoEvents();
                using(var bmp=new Bitmap(ui.Width,ui.Height)){
                    ui.DrawToBitmap(bmp,new Rectangle(Point.Empty,ui.Size));bmp.Save(Path.Combine(dir,"settings"+i+".png"));
                    if(i==3){
                        ui.Controls.OfType<Button>().Single(b=>b.Text=="План на день").PerformClick();
                        Application.DoEvents();ui.DrawToBitmap(bmp,new Rectangle(Point.Empty,ui.Size));bmp.Save(Path.Combine(dir,"schedule.png"));
                        Check(ui.Controls.OfType<Button>().Any(b=>b.Text=="К задачам"),"schedule page and return");
                    }
                }
            }
            var plan217=new SceneSet217{Enabled=true,From=21,To=5,Plan=new DisplayPlan()};
            Check(plan217.Matches(23)&&plan217.Matches(0)&&!plan217.Matches(5)&&!plan217.Matches(18),"overnight display schedule excludes end hour");
            var deck217=DeckConfig.Read(live.Json());
            Check(deck217.Instruments.Pages.Length==11&&deck217.Instruments.Pages[3].Slots[1]==10&&deck217.Instruments.Pages.All(p=>p.Layout==2),"instrument presets, longitude and page sizes round trip");
            deck217.Instruments.Pages[5].Slots[1]=100;
            bool rejected217=false;
            try{deck217.Validate();}catch(FormatException){rejected217=true;}
            Check(rejected217,"reject invalid instrument index");
            ui.VerifyLayout();Check(true,"Windows control bounds at 100%, 125%, 150% and 175%");
        }
        Environment.SetEnvironmentVariable("CODEX_HOME",oldHome);
        foreach(string family in Looks.Fonts)using(var f=Looks.GetFont(family,12))Check(f.Name.StartsWith("DXE"+family),"font loaded "+family);
        Check(Looks.Style().Contains("JetBrainsMono")&&Looks.IconBytes(DeckConfig.Builtin("codex"))!=null,"fonts and icons embedded");
        using(var ge=new GameEditor(new GameData(),g=>{})){
            ge.ShowInTaskbar=false;ge.Opacity=0;ge.Show();Application.DoEvents();
            var add=ge.Controls.OfType<Button>().Single(b=>b.Text=="Новая");add.PerformClick();
            var fields=ge.Controls.OfType<TextBox>().ToList();
            fields.Single(x=>x.MaxLength==24).Text="Демо · игра";
            fields.Single(x=>x.MaxLength==128).Text="DemoGame.exe";
            var slots=fields.Where(x=>x.MaxLength==20).OrderBy(x=>x.Top).ThenBy(x=>x.Left).ToList();
            var actions=new[]{"Карта","Инвентарь","Задания","Камера","Гараж","Меню"};
            for(int i=0;i<6;i++)slots[i].Text=actions[i];
            using(var bmp=new Bitmap(ge.Width,ge.Height)){ge.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dir,"game-editor.png"));}
        }
        var draft=DeckConfig.Initial(0);
        bool applied=false;
        using(var form=new Editor(draft,d=>{applied=true;d.Save();})){
            form.ShowInTaskbar=false;form.Opacity=0;form.Show();Application.DoEvents();
            var buttons=form.Controls.OfType<Button>().ToArray();
            var press=typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic);
            Action<Button> click=b=>press.Invoke(b,new object[]{EventArgs.Empty});
            using(var bmp=new Bitmap(form.Width,form.Height)){
                form.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dir,"editor.png"));
            }
            click(buttons.First(b=>b.Text==DeckConfig.Titles[1]));
            Check(draft.Active==1,"editor home");
            click(buttons.First(b=>b.Text.StartsWith("05")));
            form.Controls.OfType<ComboBox>().Single().SelectedIndex=2;
            var inputs=form.Controls.OfType<TextBox>().ToList();
            inputs.Single(x=>x.MaxLength==22).Text="Кино";
            inputs.Single(x=>x.MaxLength==2048).Text="https://example.org";
            click(buttons.First(b=>b.Text.StartsWith("Сохранить")));
            Check(applied&&DeckConfig.Load(0).Profiles[1][4].Name=="Кино"&&draft.Profiles[0][4].Kind=="tasks","editor save");
        }
    }
}
