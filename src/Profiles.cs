using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;

public class Tile {
    public string Name {get;set;}
    public string Kind {get;set;}
    public string Target {get;set;}
    public string IconPath {get;set;}
    public Tile[] Steps {get;set;}
    public int Final {get;set;}
    public string Tab {get;set;}
    public Tile(){}
    public Tile(string name,string kind){Name=name;Kind=kind;Target="";}
}
public class CodexPin {
    public string File {get;set;}
    public string Label {get;set;}
}
public class TaskOption : CodexPin {
    public int Mark {get;set;}
    public int Position {get;set;}
    public long RemindAt {get;set;}
    public long WatchFrom {get;set;}
    public int Signal {get;set;}
    public bool Hidden {get;set;}
    public bool Muted {get;set;}
}
public sealed class InstrumentPage {
 public int[] Slots {get;set;}
 public int Layout {get;set;}
 public bool[] ConvertUnits {get;set;}
 public int[] Warn {get;set;}
 public InstrumentPage(){ConvertUnits=new bool[4];Warn=new int[4];}
 public static InstrumentPage Make(string ids){return new InstrumentPage{Layout=2,Slots=ids.Select(c=>c-'0').ToArray()};}
}
public sealed class FlightDesk {
 public int Game {get;set;}
 public int[] Start {get;set;}
 public InstrumentPage[] Pages {get;set;}
 public string[] Visits {get;set;}
 public string[] Notes {get;set;}
 public int[] Inventory {get;set;}
 public bool CameraOverride {get;set;}
 public int[] Holds {get;set;}
 public bool Buzz {get;set;}
 public bool Sync {get;set;}
 public bool Away {get;set;}
 public bool Pause {get;set;}
 public int Delay {get;set;}
 public int Dim {get;set;}
 public int Scene {get;set;}
 public string Stamp {get;set;}
 public FlightDesk(){
  Holds=new[]{300,500,350,350};Buzz=true;Start=new[]{0,5,8};Pages="0123 0145 0641 7:01 5891 0127 4560 0231 0123 0456 7823".Split(' ').Select(InstrumentPage.Make).ToArray();
  Visits=new string[8];Notes=new string[8];Inventory=new int[8];Sync=Pause=Away=true;Delay=30;Dim=35;Scene=1;
 }
 public void Validate(){
  if(Holds==null||Holds.Length!=4||Holds.Any(v=>v<200||v>2000||v%50!=0)||Game<0||Game>2||Start==null||Start.Length!=3||Start[0]<0||Start[0]>4||Start[1]<5||Start[1]>7||Start[2]<8||Start[2]>10||
     Pages==null||Pages.Length!=11||Visits==null||Visits.Length!=8||Notes==null||Notes.Length!=8||Inventory==null||Inventory.Length!=8||
     Visits.Concat(Notes).Any(x=>x!=null&&(x.Length>100||x.Any(char.IsControl)))||Dim<5||Dim>90||Delay<5||Delay>600||Scene<1||Scene>6)
   throw new FormatException("Проверьте параметры панели.");
  for(int i=0;i<Pages.Length;i++){
   var p=Pages[i];if(p==null||p.Slots==null||p.Slots.Length!=4||p.Slots.Any(n=>n<0||n>=(i<5?11:i<8?8:9))||p.Warn==null||p.Warn.Length!=4||p.ConvertUnits==null||p.ConvertUnits.Length!=4||p.Layout<0||p.Layout>2)throw new FormatException("Проверьте приборы.");
  }
 }
}
public sealed class SceneSet217 {
 public string Name {get;set;}
 public DisplayPlan Plan {get;set;}
 public int From {get;set;}
 public int To {get;set;}
 public bool Enabled {get;set;}
 public bool Matches(int hour){return Enabled&&Plan!=null&&(From<To?hour>=From&&hour<To:hour>=From||hour<To);}
}
public class DeckConfig {
    public SceneSet217[] SceneSets {get;set;}
    public FlightDesk Instruments {get;set;}
    public ToolOptions[] Tools {get;set;}
    public const int Slots=6;
    public List<TaskOption> Tracker {get;set;}
    public bool TaskSound {get;set;}
    public int Active {get;set;}
    public int Accent {get;set;}
    public int Face {get;set;}
    public int Clock {get;set;}
    public int Scene {get;set;}
    public DisplayPlan AwayPlan {get;set;}
    public bool PcAway {get;set;}
    public int PcAwayDelay {get;set;}
    public string PcAwaySkip {get;set;}
    public bool PcAwayPower {get;set;}
    public int ArtStart {get;set;}
    public int ArtNight {get;set;}
    public int ArtDelay {get;set;}
    public int ArtSlide {get;set;}
    public int ArtFill {get;set;}
    public bool ArtEco {get;set;}
    public bool Night {get;set;}
    public bool Animate {get;set;}
    public bool Alerts {get;set;}
    public bool ShowTime {get;set;}
    public bool WaitGame {get;set;}
    public bool Fps {get;set;}
    public bool Gpu {get;set;}
    public bool Quiet {get;set;}
    public bool Glance {get;set;}
    public int VideoRate {get;set;}
    public Dictionary<string,PanelDisplay> Displays {get;set;}
    public static readonly string[] FavoriteKinds={"prev","play","next","calc","calendar","downloads","files","tasks","mute","down","up"};
    public bool Light {get;set;}
    public bool Labels {get;set;}
    public bool Arrows {get;set;}
    public string Session {get;set;}
    public CodexPin[] Pins {get;set;}
    public bool FillRecent {get;set;}
    public bool ShowTitles {get;set;}
    public bool WindowTitles {get;set;}
    public bool Collect {get;set;}
    public DayRules[] Days {get;set;}
    public WorkSchedule Schedule {get;set;}
    public MonitorOptions Monitor {get;set;}
    public PanelBindings[] Bindings {get;set;}
    public int ShotKey {get;set;}
    public DeskLayout[] Panels {get;set;}
    internal DeskLayout Desk {get{return Panels[Active];}}
    public DeckConfig(){SceneSets=Enumerable.Range(0,4).Select(n=>new SceneSet217()).ToArray();Instruments=new FlightDesk();PcAway=true;AwayPlan=new DisplayPlan();PcAwayDelay=0;PcAwayPower=true;Panels=new[]{new DeskLayout(),new DeskLayout()};Tools=new[]{new ToolOptions(),new ToolOptions()};Collect=true;Days=new[]{new DayRules(),new DayRules(true)};ShotKey=PanelActions.Hotkey();Bindings=new[]{new PanelBindings(),new PanelBindings()};Displays=new Dictionary<string,PanelDisplay>();Scene=1;Gpu=true;ArtNight=-1;Schedule=new WorkSchedule();Monitor=new MonitorOptions();Pins=new CodexPin[Slots];Tracker=new List<TaskOption>();FillRecent=true;Accent=3;Night=Animate=Alerts=ShowTime=WaitGame=Fps=Labels=Arrows=true;}
    public Tile[][] Profiles {get;set;}
    public static readonly string[] Titles={"Работа","Дом"};
    public static readonly string[] Kinds={"exe","folder","url","files","tasks","calc","note","docs","music","pictures","prev","play","next","down","mute","up","off","calendar","downloads","codex","telegram","max","app","workflow"};
    public static readonly string[] Names={"Программа или ярлык","Папка","Сайт","Проводник","Диспетчер задач","Калькулятор","Блокнот","Документы","Музыка","Изображения","Назад","Пуск / пауза","Далее","Тише","Без звука","Громче","Пустая кнопка","Календарь","Загрузки","Codex","Telegram Web","MAX","Приложение Windows","Рабочий сценарий"};
    public static Tile Builtin(string id){return new Tile(Names[Array.IndexOf(Kinds,id)],id);}
    public static DeckConfig Initial(int active){
        return new DeckConfig{Active=active,Profiles=new[]{
            "files docs note calc tasks play down mute up".Split(' ').Select(Builtin).ToArray(),
            "prev play next down mute up music pictures files".Split(' ').Select(Builtin).ToArray()
        }};
    }
    public static string Problem(Tile tile,bool check){
        if(tile==null||!Kinds.Contains(tile.Kind)||tile.Name==null||tile.Name.Length>22||tile.Name.Any(char.IsControl))return "Проверьте подпись и действие.";
        if(tile.Kind!="off"&&String.IsNullOrWhiteSpace(tile.Name))return "Введите подпись.";
        if(!String.IsNullOrEmpty(tile.IconPath)&&!Looks.LocalImage(tile.IconPath))return "Выберите локальный PNG или ICO.";
        var s=tile.Target??"";
        if(s.Length>2048||s.Any(char.IsControl))return "Проверьте адрес.";
        if(tile.Kind=="workflow"){
            if(tile.Steps==null||tile.Steps.Length<1||tile.Steps.Length>4||tile.Final<0||tile.Final>=tile.Steps.Length||
               !ModeRule.Codes.Contains(tile.Tab)||tile.Steps.Any(x=>x==null||!WorkSet.Allowed(x.Kind)||x.Steps!=null||Problem(x,check)!=null))
                return "Проверьте действия, окно и страницу сценария.";
        }else if(tile.Kind=="app"){
            if(!RunningApps.PackageId(s))return "Выберите приложение Windows из запущенных.";
        }else if(tile.Kind=="url"){
            Uri u;
            if(!Uri.TryCreate(s,UriKind.Absolute,out u)||u.Host==""||u.UserInfo!=""||(u.Scheme!="https"&&u.Scheme!="http"))return "Введите адрес с https:// или http://.";
        }else if(tile.Kind=="exe"||tile.Kind=="folder"){
            if(s.Length<3||!Char.IsLetter(s[0])||s[1]!=':'||s[2]!='\\'||s.IndexOfAny(Path.GetInvalidPathChars())>=0||s.IndexOf(':',2)>=0)return "Выберите локальный путь с буквой диска.";
            if(tile.Kind=="exe"){
                var ext=Path.GetExtension(s).ToLowerInvariant();
                if(ext!=".exe"&&ext!=".lnk")return "Выберите программу .exe или ярлык .lnk.";
                if(check&&!File.Exists(s))return "Файл не найден.";
            }else if(check&&!Directory.Exists(s))return "Папка не найдена.";
        }
        return null;
    }
    public void Validate(){
        if(Instruments==null)Instruments=new FlightDesk();Instruments.Validate();
        if(SceneSets==null||SceneSets.Length!=4||SceneSets.Any(v=>v==null||v.From<0||v.To<0||v.From>23||v.To>23))throw new FormatException("Проверьте расписание мониторов.");
        foreach(var set in SceneSets)if(set.Plan!=null)set.Plan.Validate();
        if(AwayPlan==null)AwayPlan=new DisplayPlan();
        AwayPlan.Validate();
        if(!AwayDelays.Contains(PcAwayDelay))throw new FormatException("Проверьте время отсутствия.");
        if(PcAwaySkip!=null&&(PcAwaySkip.Length>240||PcAwaySkip.Any(char.IsControl)||PcAwaySkip.IndexOfAny(new[]{'/', '\\', ':', '*','?'})>=0))
            throw new FormatException("Укажите имена программ через запятую, без папок.");
        if(!new[]{0,24,30,60}.Contains(VideoRate)||Displays==null||Displays.Count>128||Displays.Any(pair=>pair.Value==null||!pair.Value.Valid()))throw new FormatException("Проверьте частоту видео и избранное.");
        if(Scene==0)Scene=1;if(ArtNight==0)ArtNight=1;
        if(Accent<0||Accent>6||Face<0||Face>3||Clock<0||Clock>4||Scene<0||Scene>6||ArtStart<0||ArtStart>2||ArtNight< -1||ArtNight>6||ArtFill<0||ArtFill>2||
            !new[]{0,1,5,10,15,30}.Contains(ArtDelay)||!new[]{0,5,15,30,60}.Contains(ArtSlide))throw new FormatException("Проверьте оформление.");
        if(Active<0||Active>1||Profiles==null||Profiles.Length!=2)throw new FormatException("Неверный профиль.");
        if(Days==null||Days.Length!=2||Days.Any(x=>x==null))throw new FormatException("Проверьте сценарии.");
        foreach(var day in Days)day.Validate();
        if(Panels==null||Panels.Length!=2||Panels.Any(p=>p==null))throw new FormatException("Проверьте раскладки обоих профилей.");
        foreach(var panel in Panels)panel.Validate();
        if(Monitor==null)Monitor=new MonitorOptions();
        Monitor.Validate();
        if(Bindings==null||Bindings.Length!=2||Bindings.Any(x=>x==null))throw new FormatException("Проверьте настройки жестов.");
        foreach(var map in Bindings)map.Validate();
        if(Tools==null||Tools.Length!=2||Tools.Any(t=>t==null))throw new FormatException("Проверьте оба профиля команд");
        foreach(var t in Tools)t.Validate();
        if(Schedule==null)Schedule=new WorkSchedule();
        Schedule.Validate();
        if(Pins!=null&&Pins.Length==4)Pins=Pins.Concat(new CodexPin[Slots-4]).ToArray();
        if(Pins==null||Pins.Length!=Slots)throw new FormatException("Нужно шесть позиций Codex.");
        if(Tracker==null)Tracker=new List<TaskOption>();
        foreach(var option in Tracker){
            if(option==null||option.Mark<0||option.Mark>4||option.Position<0||option.Position>3||option.Signal<0||option.Signal>3||option.RemindAt<0||option.WatchFrom<0||!CodexStats.Allowed(option.File)||option.Label!=null&&(option.Label.Length>22||option.Label.Any(Char.IsControl)))
                throw new FormatException("Проверьте настройки трекера.");
        }
        if(!String.IsNullOrEmpty(Session)&&Pins.All(p=>p==null)&&CodexStats.Allowed(Session)){
            Pins[0]=new CodexPin{File=Session};
        }
        Session=null;
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var pin in Pins.Where(p=>p!=null)){
            if(!CodexStats.Allowed(pin.File)||!seen.Add(pin.File))
                throw new FormatException("Проверьте выбранные сессии Codex. Каждую можно закрепить один раз.");
            pin.Label=(pin.Label??"").Trim();
            if(pin.Label.Length>22||pin.Label.Any(char.IsControl))throw new FormatException("Проверьте подпись Codex.");
        }
        foreach(var group in Profiles){
            if(group==null||group.Length!=9)throw new FormatException("Необходимо девять позиций.");
            foreach(var t in group){var error=Problem(t,false);if(error!=null)throw new FormatException(error);}
        }
    }
    public string Json(){return new JavaScriptSerializer().Serialize(this);}
    public static DeckConfig Read(string text){
        var data=new JavaScriptSerializer().Deserialize<DeckConfig>(text);
        data.Validate();return data;
    }
    public static string Config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DxE","profiles.json");
    public void Save(){
        Validate();Directory.CreateDirectory(Path.GetDirectoryName(Config));
        string temp=Config+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(temp,Json(),new UTF8Encoding(false));
        if(File.Exists(Config))File.Replace(temp,Config,Config+".bak");else File.Move(temp,Config);
    }
    public static DeckConfig Load(int initial){
        if(File.Exists(Config))return Read(File.ReadAllText(Config));
        var legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TactDeck","profiles.json");
        var data=String.Equals(Config,Path.Combine(Release.Root,"profiles.json"),StringComparison.OrdinalIgnoreCase)&&File.Exists(legacy)?Read(File.ReadAllText(legacy)):Initial(initial);
        data.Save();return data;
    }
    // The only fields the panel may edit for Away. Never deserialize a DisplayPlan from USB.
    internal static readonly int[] AwayDelays={0,5,15,30,60,120,300};
    internal string PhoneKey(){
        var x=Instruments;
        return new JavaScriptSerializer().Serialize(new{x.Sync,x.Away,x.Delay,x.Dim,x.Scene,x.CameraOverride,x.Buzz,x.Holds});
    }
    internal string AwayKey(){
        return new JavaScriptSerializer().Serialize(new{phone=PhoneKey(),Instruments.Pause,PcAway,PcAwayDelay,AwayPlan});
    }
    internal object AwayPublic(){
        return new{pc=PcAway,wait=PcAwayDelay,mode=AwayPlan.Mode,source=AwayPlan.Items.Select(i=>i.Kind).ToArray(),
            names=DisplayScene.Names,modes=DisplayPlan.Modes,delays=AwayDelays,scheduled=SceneSets.Any(s=>s.Matches(DateTime.Now.Hour))};
    }
    internal bool AcceptAway(string[] p,GameData games){
        if(!Instruments.Sync||p.Length!=11||p[0]!="away")return false;
        int[] v=new int[10];
        for(int i=0;i<10;i++)if(p[i+1].Length>3||!int.TryParse(p[i+1],out v[i])||v[i]<0)return false;
        if(v[0]>1||v[1]>1||v[2]<5||v[2]>600||v[2]%5!=0||v[3]<5||v[3]>90||v[3]%5!=0||
           v[4]<1||v[4]>6||v[5]>1||!AwayDelays.Contains(v[6])||v[7]>=DisplayPlan.Modes.Length)return false;
        if((v[4]==3||v[4]==6)&&String.IsNullOrEmpty(games.FileFor(v[4])))return false;
        for(int i=0;i<2;i++){
            int kind=v[8+i];
            // Existing local file/folder selections may be preserved but not activated remotely.
            if(kind>=DisplayScene.Names.Length||((kind==6||kind==7||kind==0)&&kind!=AwayPlan.Items[i].Kind))return false;
        }
        var a=Instruments;
        a.Away=v[0]>0;a.Pause=v[1]>0;a.Delay=v[2];a.Dim=v[3];a.Scene=v[4];
        PcAway=v[5]>0;PcAwayDelay=v[6];AwayPlan.Mode=v[7];
        AwayPlan.Items[0].Kind=v[8];AwayPlan.Items[1].Kind=v[9];
        return true;
    }
    public string PublicState(string revision){
        return new JavaScriptSerializer().Serialize(new{rev=revision,instruments=Instruments,awaySettings=AwayPublic(),desk=Desk.Public(Profiles[Active]),tools=Tools[Active].Public(),routine=Days[Active],collect=Collect,workdays=Schedule.Days,buttons=Bindings[Active].Public(Profiles[Active]),active=Active,profile=Environment.MachineName,
            accent=Accent,font=Face,clock=Clock,scene=Scene,art=new{start=ArtStart,night=ArtNight,idle=ArtDelay,slide=ArtSlide,fill=ArtFill,eco=ArtEco,rate=VideoRate,glance=Glance},night=Night,motion=Animate,alerts=Alerts,check=ShowTime,pinned=Pins.Any(p=>p!=null),fps=Fps,gpu=Gpu,quiet=Quiet,labels=Labels,arrows=Arrows,
            tiles=Profiles[Active].Select(t=>new{name=t.Name,kind=t.Kind,site=t.Kind=="url"?new Uri(t.Target).Host:""}).ToArray()});
    }
}
static class Launch {
    [DllImport("user32.dll")]static extern void keybd_event(byte k,byte scan,uint flags,UIntPtr info);
    public static bool Run(Tile t){
        if(DeckConfig.Problem(t,true)!=null)return false;
        int n=Array.IndexOf(DeckConfig.Kinds,t.Kind);
        if(n>=10&&n<=15){
            byte key=new byte[]{177,179,176,174,173,175}[n-10];
            keybd_event(key,0,0,UIntPtr.Zero);keybd_event(key,0,2,UIntPtr.Zero);return true;
        }
        string path;
        switch(t.Kind){
            case "files":path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");break;
            case "app":case "codex":case "telegram":case "max":
                if(t.Kind=="app"&&!RunningApps.PackageId(t.Target))return false;
                string id=t.Kind=="app"?t.Target:t.Kind=="codex"?ExistingWindow.Codex:t.Kind=="telegram"?ExistingWindow.Telegram:ExistingWindow.Max;
                return ExistingWindow.Start(t,id,new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),@"shell:AppsFolder\"+id){UseShellExecute=false});
            case "downloads":
                using(var reg=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders")){
                    path=(reg==null?null:reg.GetValue("{374DE290-123F-4565-9164-39C4925E467B}") as string)??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
                }break;
            case "calendar":
                using(var reg=Microsoft.Win32.Registry.ClassesRoot.OpenSubKey("outlookcal"))
                    path=reg==null?"https://calendar.google.com/":"outlookcal:";
                break;
            case "tasks":path=Path.Combine(Environment.SystemDirectory,"Taskmgr.exe");break;
            case "calc":path=Path.Combine(Environment.SystemDirectory,"calc.exe");break;
            case "note":path=Path.Combine(Environment.SystemDirectory,"notepad.exe");break;
            case "docs":path=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);break;
            case "pictures":path=Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);break;
            case "music":path=Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);break;
            case "folder":case "exe":case "url":path=t.Target;break;
            default:return false;
        }
        if(String.IsNullOrWhiteSpace(path))return false;
        return ExistingWindow.Start(t,path,new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory});
    }
}
