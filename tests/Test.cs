using System;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Linq;
class Checks {
    class Board { public Card[] tasks; public Limit first,second; public long limitsAt; }
    class Card { public string name,key; public long time; public int? used,capacity; public bool pinned; }
    class Limit { public int minutes,used; }
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("OK "+name);}
    [STAThread]static void Main(string[] args){
        StudioWindow.EnableDpi();
        Application.EnableVisualStyles();
        string dir=Path.GetFullPath(args[0]);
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
        var multi=board(prefs);
        Check(multi.tasks.Length==4&&multi.tasks.Select(x=>x.used).SequenceEqual(new int?[]{1000,2300,3200,4100}),"one old pin, three latest tasks, no worker or fifth task");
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
        var live=DeckConfig.Read(c.Json());live.Active=0;live.Accent=4;live.Face=2;live.Clock=3;
        live.Session=@"C:\local\private-log-path";var wire=live.PublicState("b");
        Check(!wire.Contains("private")&&wire.Contains("\"font\":2")&&wire.Contains("\"clock\":3")&&wire.Contains("\"accent\":4")&&wire.Contains(Environment.MachineName),"theme and computer name without targets or log file");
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
            for(int i=0;i<6;i++){
                ui.Navigate(i);Application.DoEvents();
                using(var bmp=new Bitmap(ui.Width,ui.Height)){
                    ui.DrawToBitmap(bmp,new Rectangle(Point.Empty,ui.Size));bmp.Save(Path.Combine(dir,"settings"+i+".png"));
                }
            }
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
