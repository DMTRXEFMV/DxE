using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Linq;

public class GameMap {
    public string Exe {get;set;}
    public string Title {get;set;}
    public bool Disabled {get;set;}
    public string[] Captions {get;set;}
    public string[] Codes {get;set;}
    public GameMap(){Exe="";Title="";Captions=new string[6];Codes=new string[6];for(int i=0;i<6;i++)Captions[i]=Codes[i]="F"+(i+1);}
    public bool Valid(){
        return !String.IsNullOrWhiteSpace(Title)&&Title.Length<=48&&!String.IsNullOrWhiteSpace(Exe)&&Exe.Length<=128&&
            Exe.IndexOfAny(Path.GetInvalidFileNameChars())<0&&Codes!=null&&Codes.Length==6&&Codes.All(k=>Games.Keys.Contains(k))&&
            Captions!=null&&Captions.Length==6&&Captions.All(t=>!String.IsNullOrWhiteSpace(t)&&t.Length<=20);
    }
    public override string ToString(){return Title;}
}
public class GameData {
    public List<GameMap> Maps {get;set;}
    public bool Follow {get;set;}
    public List<ModeRule> Rules {get;set;}
    public string Image {get;set;}
    // Image stays slot one so existing MP4 and photo selections survive upgrades.
    public string Image2 {get;set;}
    public string Label1 {get;set;}
    public string Label2 {get;set;}
    public GameData(){Follow=true;Rules=ModeRule.Defaults();Maps=new List<GameMap>();Image=Image2=Label1=Label2="";}
    public string Label(int i){
        var value=i==3?Label1:Label2;
        return String.IsNullOrWhiteSpace(value)?"Свой "+(i==3?"1":"2"):value.Trim();
    }
    public string FileFor(int i){return i==3?Image:Image2;}
    public void Validate(){
        ModeRule.Validate(Rules);
        if(new[]{Label1,Label2}.Any(x=>x!=null&&(x.Length>14||x.Any(Char.IsControl))))throw new Exception("Сократите подпись заставки до 14 символов.");
        if(Maps==null||Maps.Any(m=>m==null||!m.Valid())||Maps.Select(m=>Games.Normal(m.Exe)).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Maps.Count)
            throw new Exception("Проверьте название, EXE, подписи и отсутствие повторов.");
    }
}
static class Games {
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]static extern void keybd_event(byte key,byte scan,uint flag,UIntPtr info);
    public static readonly string[] Keys=Enumerable.Range(1,12).Select(i=>"F"+i).Concat("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".Select(c=>c.ToString())).ToArray();
    public static readonly string FileName=Path.Combine(Release.Root,"games.json");
    static readonly object gate=new object();
    static GameData data=new GameData();
    static string rev=Guid.NewGuid().ToString("N");
    static int index=-1;
    static uint pid;
    static FocusDelay focus=new FocusDelay();
    static FocusDelay rowDelay=new FocusDelay();
    static IntPtr commandWindow;
    static QuickAction[] commands;
    static string commandKey="";
    static void SampleRow(string process,uint currentPid){
        ModeRule rule=data.Follow&&index<0?data.Rules.FirstOrDefault(x=>x.Row!=null&&String.Equals(Normal(x.Exe.Trim()),process,StringComparison.OrdinalIgnoreCase)):null;
        IntPtr window=GetForegroundWindow();uint owner;
        GetWindowThreadProcessId(window,out owner);
        if(owner!=currentPid||window==IntPtr.Zero)rule=null;
        string key=rule==null?"":process+":"+currentPid+":"+window;
        rowDelay.Update(key,key,DateTime.UtcNow.Ticks);
        if(key!=rowDelay.Target||rule==null||commandWindow!=window){
            commandWindow=IntPtr.Zero;commands=null;commandKey="";
        }
        if(rule!=null&&key==rowDelay.Target&&commands==null){
            commandWindow=window;commands=rule.Row;commandKey=Guid.NewGuid().ToString("N");
        }
    }
    internal static bool QuickPress(string key,int slot){
        lock(gate){
            if(commands==null||key!=commandKey||slot<0||slot>=3||commandWindow==IntPtr.Zero||pid==0)return false;
            QuickAction action=commands[slot];
            if(!action.Valid()||GetForegroundWindow()!=commandWindow||Foreground()!=pid)return false;
            foreach(int mod in new[]{16,17,18,91,92})if(GetAsyncKeyState(mod)<0)return false;
            if(action.Kind!="keys")return Launch.Run(new Tile(action.Name,action.Kind){Target=action.Kind=="url"?action.Link:""});
            byte[] chord=QuickAction.Chord(action.Code);
            if(chord==null||GetForegroundWindow()!=commandWindow||Foreground()!=pid)return false;
            int pressed=0;
            try{
                foreach(var k in chord){
                    if(GetForegroundWindow()!=commandWindow)return false;
                    keybd_event(k,0,k>=33&&k<=40?1u:0u,UIntPtr.Zero);pressed++;
                }
            }finally{
                while(pressed>0){byte k=chord[--pressed];keybd_event(k,0,k>=33&&k<=40?3u:2u,UIntPtr.Zero);}
            }
            return true;
        }
    }
    static DateTime start;
    public static volatile string Snapshot="null";
    sealed class Slot {
        public int number;
        public string id=Guid.NewGuid().ToString("N"),video,photo,label;
        public bool Available {get{return photo!=null||video!=null;}}
    }
    static Slot[] media=new Slot[0];
    public static string Video(string request){lock(gate){
        var slot=media.FirstOrDefault(x=>x.id==request);
        return slot==null?null:slot.video;
    }}
    static byte[] LoadPicture(string path){
        if(String.IsNullOrEmpty(path))return null;
        if(!Path.IsPathRooted(path)||path.StartsWith("\\")||!File.Exists(path))throw new Exception("Выберите локальный файл.");
        byte[] bytes;
        using(var f=File.OpenRead(path)){
            if(f.Length>5000000||f.Length<16)throw new Exception("Нужен PNG или JPEG размером до 5 МБ.");
            bytes=new BinaryReader(f).ReadBytes((int)f.Length);
        }
        if(!(bytes[0]==255&&bytes[1]==216||bytes[0]==137&&bytes[1]==80))throw new Exception("Только PNG и JPEG.");
        using(var ms=new MemoryStream(bytes))using(var bmp=System.Drawing.Image.FromStream(ms)){
            if((long)bmp.Width*bmp.Height>12000000)throw new Exception("Разрешение больше 12 мегапикселей.");
        }
        return bytes;
    }
    public static string Picture(string id){lock(gate){
        var slot=media.FirstOrDefault(x=>x.id==id);
        return slot==null?"":slot.photo??"";
    }}
    static Slot ReadMedia(GameData d,int index,bool save){
        var slot=new Slot{number=index,label=d.Label(index)};
        string path=d.FileFor(index);
        if(String.IsNullOrEmpty(path))return slot;
        try{
            if(!Looks.LocalPath(path)||!File.Exists(path))throw new Exception("Выберите локальный файл.");
            if(new[]{".mp4",".webm"}.Contains(Path.GetExtension(path).ToLowerInvariant()))slot.video=path;
            else{
                var b=LoadPicture(path);
                slot.photo="data:image/"+(b[0]==137?"png":"jpeg")+";base64,"+Convert.ToBase64String(b);
            }
        }catch{
            if(save&&path!=data.FileFor(index))throw;
        }
        return slot;
    }
    public static GameData Copy(){lock(gate){var js=new JavaScriptSerializer();return js.Deserialize<GameData>(js.Serialize(data));}}
    public static void Set(GameData d,bool save){
        d.Validate();
        var prepared=new[]{ReadMedia(d,3,save),ReadMedia(d,6,save)};
        if(save){
            Directory.CreateDirectory(Release.Root);
            string tmp=FileName+".tmp";
            File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(d));
            if(File.Exists(FileName))File.Replace(tmp,FileName,FileName+".bak");else File.Move(tmp,FileName);
        }
        lock(gate){
            data=d;media=prepared;focus=new FocusDelay();rowDelay=new FocusDelay();commands=null;commandKey="";commandWindow=IntPtr.Zero;rev=Guid.NewGuid().ToString("N");index=-1;pid=0;
        }
    }
    public static void Load(){
        if(File.Exists(FileName))try{Set(new JavaScriptSerializer().Deserialize<GameData>(File.ReadAllText(FileName)),false);}catch{MessageBox.Show("Не удалось прочитать games.json. Проверьте копию перед сохранением.","TaktDex");}
        Sample();
    }
    public static void Edit(){
        var js=new JavaScriptSerializer();
        using(var f=new GameEditor(js.Deserialize<GameData>(js.Serialize(data)),d=>Set(d,true)))f.ShowDialog();
        Sample();
    }
    static uint Foreground(){uint id;GetWindowThreadProcessId(GetForegroundWindow(),out id);return id;}
    internal static int Match(GameData d,string exe){return d.Maps.FindIndex(g=>!g.Disabled&&String.Equals(Normal(g.Exe),Normal(exe),StringComparison.OrdinalIgnoreCase));}
    internal static string Normal(string s){return s.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?s.Substring(0,s.Length-4):s;}
    internal static volatile bool ShowFps=true;
    public static void Sample(){
        lock(gate){
            uint id=0;int active=-1;long mem=0;
            string process="";
            if(data.Maps.Count!=0||data.Follow)try{
                id=Foreground();
                using(var p=Process.GetProcessById((int)id)){
                    process=p.ProcessName;active=Match(data,process);if(active>=0)mem=p.WorkingSet64/1048576;
                }
            }catch{active=-1;}
            if(active!=index||id!=pid){if(active>=0||index>=0)rev=Guid.NewGuid().ToString("N");index=active;pid=id;start=DateTime.UtcNow;}
            string target=ModeRule.Target(data,process,index>=0);
            focus.Update(target==""?"":process.ToUpperInvariant(),target,DateTime.UtcNow.Ticks);
            LastProgram=process;
            SampleRow(process,id);
            GameMap g=index<0?null:data.Maps[index];
            Snapshot=new JavaScriptSerializer().Serialize(new{instruments=ReadFlight(),row=commands==null?null:new{id=commandKey,buttons=commands.Select(x=>x.Public()).ToArray()},follow=data.Follow,target=focus.Target,ticket=focus.Ticket,rev=rev,active=index,count=data.Maps.Count,media=media.Where(x=>x.Available).Select(x=>new{scene=x.number,label=x.label,video=x.video!=null,id=x.id}).ToArray(),fps=g!=null&&ShowFps?FrameRate.Read(pid):null,
                name=g==null?null:g.Title,labels=g==null?null:g.Captions,keys=g==null?null:g.Codes,mb=mem,seconds=g==null?0:(int)(DateTime.UtcNow-start).TotalSeconds});
        }
    }
    internal static object ReadFlight(){
        try{
            var f=new FileInfo(Path.Combine(Release.Root,"telemetry.json"));
            if(!f.Exists||f.Length>8192||DateTime.UtcNow-f.LastWriteTimeUtc>TimeSpan.FromSeconds(3))return null;
            var a=new JavaScriptSerializer().Deserialize<double[]>(File.ReadAllText(f.FullName));
            if(a==null||a.Length<10||a.Length>40||a.Any(x=>Double.IsNaN(x)||Double.IsInfinity(x)||Math.Abs(x)>1e15))return null;
            if((a[0]==1&&a.Length>=12)||(a[0]==3&&a.Length>=10))return a;
        }catch{}
        return null;
    }
    internal static bool IsGame(string app){lock(gate)return Match(data,app)>=0;}
    internal static bool InFocus { get { lock(gate)return index>=0; } }
    internal static volatile string LastProgram="";
    internal static bool LiveGame(string key){lock(gate)return index>=0&&rev==key&&pid!=0&&pid==Foreground();}
    internal static bool GestureSlot(int slot){
        lock(gate)return index>=0&&Press(rev+"/"+index+"/"+slot);
    }
    public static bool Press(string path){
        lock(gate){
            string[] parts=path.Split('/');int slot;
            if(index<0||parts.Length!=3||parts[0]!=rev||parts[1]!=index.ToString()||!Int32.TryParse(parts[2],out slot)||slot<0||slot>=6)return false;
            var map=data.Maps[index];
            if(pid==0||Foreground()!=pid)return false;
            using(var p=Process.GetProcessById((int)pid))if(Match(data,p.ProcessName)!=index)return false;
            foreach(int mod in new[]{16,17,18,91,92})if(GetAsyncKeyState(mod)<0)return false;
            string k=map.Codes[slot];
            if(!Keys.Contains(k))return false;
            byte code=k.Length==1?(byte)k[0]:(byte)(111+Int32.Parse(k.Substring(1)));
            if(Foreground()!=pid)return false;
            keybd_event(code,0,0,UIntPtr.Zero);keybd_event(code,0,2,UIntPtr.Zero);return true;
        }
    }
}
class GameEditor: Form {
    GameData config;
    ComboBox choose;
    TextBox game,exe;
    Label picture;
    TextBox[] captions=new TextBox[6];ComboBox[] keys=new ComboBox[6];
    int current=-1;bool filling;
    T Put<T>(T c,int x,int y,int w,int h,string t) where T:Control{
        c.Bounds=new Rectangle(x,y,w,h);c.Text=t;c.BackColor=Color.FromArgb(37,44,58);c.ForeColor=Color.White;Controls.Add(c);return c;
    }
    void LabelAt(int x,int y,int w,string s){Put(new Label(),x,y,w,23,s).BackColor=BackColor;}
    void Btn(int x,int y,int w,string s,Action click){
        var b=Put(new Button(),x,y,w,35,s);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Click+=(o,e)=>click();
    }
    void Store(){
        if(current<0)return;
        var m=config.Maps[current];m.Title=game.Text.Trim();m.Exe=exe.Text.Trim();
        if(m.Exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))m.Exe=m.Exe.Substring(0,m.Exe.Length-4);
        for(int i=0;i<6;i++){m.Captions[i]=captions[i].Text.Trim();m.Codes[i]=(string)keys[i].SelectedItem;}
    }
    void SelectMap(int ix){
        filling=true;current=ix;choose.Items.Clear();
        foreach(var m in config.Maps)choose.Items.Add(String.IsNullOrWhiteSpace(m.Title)?"Новая игра":m.Title);choose.SelectedIndex=ix;
        GameMap entry=ix<0?new GameMap():config.Maps[ix];game.Text=entry.Title;exe.Text=entry.Exe;
        game.Enabled=exe.Enabled=ix>=0;
        for(int i=0;i<6;i++){
            captions[i].Text=entry.Captions[i];keys[i].SelectedItem=entry.Codes[i];keys[i].Enabled=captions[i].Enabled=ix>=0;
        }
        filling=false;
    }
    void PickGame(){
        using(var f=new OpenFileDialog{Filter="Игра|*.exe",RestoreDirectory=true}){
            if(f.ShowDialog(this)!=DialogResult.OK)return;
            Store();var n=Path.GetFileNameWithoutExtension(f.FileName);
            config.Maps.Add(new GameMap{Title=n.Substring(0,Math.Min(24,n.Length)),Exe=n});SelectMap(config.Maps.Count-1);
        }
    }
    void Photo(){
        using(var f=new OpenFileDialog{Filter="Картинка|*.jpg;*.jpeg;*.png",RestoreDirectory=true}){
            if(f.ShowDialog(this)==DialogResult.OK){config.Image=f.FileName;picture.Text=Path.GetFileName(f.FileName);}
        }
    }
    public GameEditor(GameData d,Action<GameData> save){
        config=d;ClientSize=new Size(740,520);StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
        BackColor=Color.FromArgb(15,18,26);Font=new Font("Segoe UI",10);Text="TaktDex   /   Игры и фон";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        choose=Put(new ComboBox(),24,23,294,34,"");choose.DropDownStyle=ComboBoxStyle.DropDownList;
        choose.SelectedIndexChanged+=(s,e)=>{if(!filling){int i=choose.SelectedIndex;Store();SelectMap(i);}};
        Btn(330,19,152,"Выбрать EXE…",PickGame);
        Btn(490,19,104,"Новая",()=>{Store();d.Maps.Add(new GameMap());SelectMap(d.Maps.Count-1);});
        Btn(602,19,114,"Убрать",()=>{if(current>=0){d.Maps.RemoveAt(current);SelectMap(d.Maps.Count-1);}});
        LabelAt(24,73,340,"Имя на панели");LabelAt(372,73,340,"Имя процесса игры, например Game.exe");
        game=Put(new TextBox(),24,99,336,30,"");game.MaxLength=24;exe=Put(new TextBox(),372,99,344,30,"");exe.MaxLength=128;
        LabelAt(24,149,690,"Клавиши работают только пока окно этой игры активно. Одно касание — одна клавиша.");
        for(int i=0;i<6;i++){
            int x=24+(i%3)*234,y=184+(i/3)*53;
            captions[i]=Put(new TextBox(),x,y,144,31,"");captions[i].MaxLength=20;
            keys[i]=Put(new ComboBox(),x+149,y,70,31,"");keys[i].DropDownStyle=ComboBoxStyle.DropDownList;keys[i].Items.AddRange(Games.Keys);
        }
        LabelAt(24,306,670,"Картинка для режима «Фон»   /   PNG или JPEG до 5 МБ");
        picture=Put(new Label(),24,340,388,33,Path.GetFileName(d.Image));picture.TextAlign=ContentAlignment.MiddleLeft;picture.AutoEllipsis=true;
        Btn(423,339,180,"Выбрать картинку…",Photo);
        Btn(614,339,102,"Убрать",()=>{picture.Text="";d.Image="";});
        LabelAt(24,391,700,"Кнопки можно называть по действиям в самой игре. Сверьте её привязки клавиш.");
        Btn(423,452,104,"Отмена",Close);
        Btn(539,452,177,"Сохранить",()=>{try{Store();save(d);Close();}catch(Exception e){MessageBox.Show(this,e.Message,"TaktDex");}});
        SelectMap(d.Maps.Count>0?0:-1);
    }
}
