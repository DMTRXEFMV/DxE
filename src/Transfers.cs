using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// The clipboard is only touched on the UI's STA. Snapshots and consent are scoped
// to one Windows session and one profile. No clipboard payload in /state or logs.
internal static class Transfers {
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref Focus info);
    [DllImport("user32.dll")] internal static extern bool LockWorkStation();
    [StructLayout(LayoutKind.Sequential)]struct Focus {
        public int size,flags;public IntPtr active,focus,capture,menu,move,caret;public Rectangle rect;
    }
    const int MaxPixels=8500000;
    sealed class Entry {
        internal string id=Guid.NewGuid().ToString("N"),time=DateTime.Now.ToString("HH:mm"),text,thumb;
        internal byte[] png;
        internal int width,height;
        internal bool pin,shared,revoked;
    }
    static readonly List<Entry> bank=new List<Entry>(),trash=new List<Entry>();
    static uint sequence;
    static long until;
    static int profile=-1;
    internal static volatile bool Locked;
    internal static volatile int Count,VisibleTexts,Changes;
    static string textPanel,keyboardPanel;
    internal static volatile bool Gallery;
    static readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=4000000};
    static string App(IntPtr h){
        uint pid;
        if(h!=IntPtr.Zero)try{
            GetWindowThreadProcessId(h,out pid);
            using(var p=Process.GetProcessById((int)pid))return p.ProcessName.ToLowerInvariant();
        }catch{}
        return "";
    }
    internal static bool Excluded(string app){
        return String.IsNullOrEmpty(app)||Regex.IsMatch(app,"keepass|bitwarden|password|passkey|enpass|dashlane|lastpass|protonpass|vault|authenticator|roboform|nordpass|passbolt|(^|[.])pass$",RegexOptions.IgnoreCase);
    }
    internal static bool SafeText(string s){
        return !String.IsNullOrWhiteSpace(s)&&s.Length<=4096&&!Regex.IsMatch(s,
            @"(?i)password\s*[:=]|bearer\s+\S+|BEGIN .*PRIVATE KEY|(^|\s)(gh[pousr]_|github_pat_|sk-)[a-z0-9_-]{10}|^\s*[0-9]{4,8}\s*$");
    }
    static bool Allowed(){
        foreach(string format in new[]{"ExcludeClipboardContentFromMonitorProcessing","CanIncludeInClipboardHistory","CanUploadToCloudClipboard","Clipboard Viewer Ignore","Clipboard History Ignore"})
            if(Clipboard.ContainsData(format))return false;
        return true;
    }
    internal static void Clear(){
        selection.Reset();bank.Clear();trash.Clear();Updated();sequence=GetClipboardSequenceNumber();until=0;ticket=null;
        System.Threading.Interlocked.Exchange(ref armed,0);
    }
    internal static void Configure(DeckConfig cfg){
        var opt=cfg.Tools[cfg.Active];
        if(profile!=cfg.Active||Gallery!=opt.Shots||history!=opt.History||textPanel!=opt.TextPanel||keyboardPanel!=opt.KeyboardPanel)Clear();
        textPanel=opt.TextPanel;keyboardPanel=opt.KeyboardPanel;
        profile=cfg.Active;Gallery=opt.Shots;history=opt.History;
    }
    static bool history;
    static long Now {get{return Stopwatch.GetTimestamp()*1000L/Stopwatch.Frequency;}}
    static long armed;
    // Some releases of Lightshot close the clipboard owner window during Ctrl+C.
    // Accept only the first image following an observed full-screen selection.
    internal sealed class Selection {
        long seen;
        bool open;
        internal void Mark(long now){seen=now;open=true;}
        internal void Reset(){open=false;}
        internal bool Recent(long now){return open&&now>=seen&&now-seen<=950;}
    }
    static readonly Selection selection=new Selection();
    internal static void Disarm(){System.Threading.Interlocked.Exchange(ref armed,0);}
    internal static void Arm(){if(Gallery)System.Threading.Interlocked.Exchange(ref armed,Now+120000);}
    // A standalone secret can look like ordinary prose. Automatic sharing is always opt-in.
    internal static bool AutoText(string value){
        if(!SafeText(value))return false;
        string s=value.Trim();
        if(Regex.IsMatch(s,@"(?i)парол|код\s*(из|для|вход|доступ|подтверж)|одноразов|секрет|токен|password|passphrase|passcode|secret|private[ _-]?key|api[ _-]?key|access[ _-]?token|authorization|bearer\s|(?:^|\W)(?:otp|pin|2fa|mfa|cvv|cvc|pwd|token|пин)(?:\W|$)|://[^/\s:]+:[^/\s]+@|eyJ[a-z0-9_-]{8,}\."))return false;
        if(Regex.IsMatch(s,@"(?<!\d)(?:\d[ \t-]?){4,19}(?!\d)|\b[a-fA-F0-9]{24,}\b|[A-Za-z0-9_+/=-]{36,}"))return false;
        if(!s.Any(Char.IsWhiteSpace)&&s.Length>=6&&s.Any(Char.IsLetter)&&
            (s.Any(Char.IsDigit)||s.Any(c=>"!@#$%^&*+=?".Contains(c))||s.Skip(1).Any(Char.IsUpper)))return false;
        return true;
    }
    internal static bool CollectText(string owner,string value,string tag=""){
        if(!history||Excluded(owner)||!SafeText(value))return false;
        bool share=ToolOptions.Matches(textPanel,tag)&&AutoText(value);
        var prior=bank.FirstOrDefault(x=>x.text==value);
        if(prior!=null){
            bank.Remove(prior);
            bank.Insert(0,prior);
            if(share&&!prior.revoked)prior.shared=true;
            Updated();return true;
        }
        return Add(new Entry{text=value,shared=share});
    }
    static void Updated(){
        Count=bank.Count(x=>x.png!=null);
        VisibleTexts=bank.Count(x=>x.text!=null&&x.shared);
        Changes++;
    }
    internal static bool AcceptShot(string owner,string tag,bool selectionSeen=false){
        return Gallery&&(owner=="lightshot"||owner==""&&selectionSeen)&&
            (Now<System.Threading.Interlocked.Read(ref armed)||ToolOptions.Matches(keyboardPanel,tag));
    }
    static bool Add(Entry e){
        bool pic=e.png!=null;
        var list=bank.Where(x=>(x.png!=null)==pic);
        if(list.Count()>=(pic?8:15)){
            var last=list.LastOrDefault(x=>!x.pin);if(last==null)return false;
            bank.Remove(last);
        }
        bank.Insert(0,e);Updated();return true;
    }
    static Bitmap Fit(Image image,int limit){
        double scale=Math.Min(1,limit/(double)Math.Max(image.Width,image.Height));
        var b=new Bitmap(Math.Max(1,(int)(image.Width*scale)),Math.Max(1,(int)(image.Height*scale)),PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(b)){
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(image,0,0,b.Width,b.Height);
        }
        return b;
    }
    internal static string Preview(Image image,int limit){
        using(var b=Fit(image,limit))using(var stream=new MemoryStream()){
            b.Save(stream,ImageFormat.Jpeg);
            return "data:image/jpeg;base64,"+Convert.ToBase64String(stream.ToArray());
        }
    }
    internal static bool Picture(Image image){
        if(image==null||(long)image.Width*image.Height>MaxPixels)return false;
        using(var stream=new MemoryStream()){
            image.Save(stream,ImageFormat.Png);
            if(stream.Length>8*1024*1024)return false;
            return Add(new Entry{width=image.Width,height=image.Height,png=stream.ToArray(),thumb=Preview(image,180),shared=true});
        }
    }
    internal static void Skip(){
        selection.Reset();sequence=GetClipboardSequenceNumber();Disarm();
    }
    static Image ClipboardImage(){
        var bitmap=Clipboard.GetImage();
        if(bitmap!=null)return bitmap;
        using(var stream=Clipboard.GetData("PNG") as MemoryStream){
            if(stream==null||stream.Length==0||stream.Length>8*1024*1024)return null;
            stream.Position=0;
            using(var src=Image.FromStream(stream)){
                if((long)src.Width*src.Height>MaxPixels)return null;
                return new Bitmap(src);
            }
        }
    }
    internal static void Observe(){
        if(Now>until)trash.Clear();
        if(Locked||(!history&&!Gallery))return;
        uint n=GetClipboardSequenceNumber();if(n==0)return;
        if(n==sequence){
            if(Gallery&&(keyboardPanel!=null||Now<System.Threading.Interlocked.Read(ref armed))&&PanelActions.SelectingLightshot())
                selection.Mark(Now);
            return;
        }
        try{
            string owner=App(GetClipboardOwner());
            string tag=DeckHost.SharingPanel;
            bool picture=AcceptShot(owner,tag,selection.Recent(Now));
            if(tag!=""&&(picture||history&&!Excluded(owner))&&Allowed()){
                if(picture&&(Clipboard.ContainsImage()||Clipboard.ContainsData("PNG"))){
                    using(var image=ClipboardImage()){
                        if(n!=GetClipboardSequenceNumber())return;
                        if(!Locked&&tag==DeckHost.SharingPanel&&Picture(image))Disarm();
                    }
                }else if(history&&!Excluded(App(GetForegroundWindow()))&&Clipboard.ContainsText()){
                    string text=Clipboard.GetText();
                    if(n!=GetClipboardSequenceNumber())return;
                    if(!Locked&&tag==DeckHost.SharingPanel)CollectText(owner,text,tag);
                }
            }
            selection.Reset();sequence=n;
        }catch(ExternalException){}catch{selection.Reset();sequence=n;}
    }
    internal static string[][] Texts(){
        return bank.Where(x=>x.text!=null).Select(x=>new[]{x.id,x.time,x.text,x.shared?"✓":""}).ToArray();
    }
    internal static void Share(string id,bool consent){
        var x=bank.Find(a=>a.id==id&&a.text!=null);if(x!=null){x.shared=consent;x.revoked=!consent;Updated();}
    }
    static string ticket,ticketKind;
    static IntPtr window,focus;
    static uint process;
    static IntPtr Focused(IntPtr h,out uint pid){
        uint tid=GetWindowThreadProcessId(h,out pid);
        var info=new Focus{size=Marshal.SizeOf(typeof(Focus))};
        return tid>0&&GetGUIThreadInfo(tid,ref info)&&info.active==h&&info.flags==0?info.focus:IntPtr.Zero;
    }
    static long issued;
    static bool Target(bool codex){
        uint pid;var h=GetForegroundWindow();string app=App(h);
        return h!=IntPtr.Zero&&h==window&&!Excluded(app)&&focus!=IntPtr.Zero&&Focused(h,out pid)==focus&&pid==process&&
            (!codex||app=="codex")&&!Regex.IsMatch(app,"^(powershell|pwsh|cmd|windowsterminal|conhost|terminal|mintty|run|deckapp|wezterm|wsl|bash|ubuntu|putty)$");
    }
    static string List(string kind,ToolOptions opt,bool refresh=false){
        if(!refresh){
            window=GetForegroundWindow();focus=Focused(window,out process);
            ticketKind=kind;ticket=Guid.NewGuid().ToString("N");issued=Now;
        }
        bool shots=kind=="shots";
        var entries=bank.Where(x=>x.shared&&(x.png!=null)==shots&&kind!="templates");
        string tag=DeckHost.SharingPanel;
        return json.Serialize(new{ticket=ticket,changes=Changes,autoText=ToolOptions.Matches(textPanel,tag),
            keyboard=ToolOptions.Matches(keyboardPanel,tag),canPaste=Target(kind=="templates"),undo=Now<until&&trash.Any(x=>(x.png!=null)==shots),
            count=kind=="clips"?bank.Count(x=>x.text!=null):0,
            entries=entries.Select(x=>new{x.id,x.time,x.text,x.thumb,x.width,x.height,x.pin}).ToArray()});
    }
    static Bitmap Combine(Entry[] items){
        int w=items.Max(x=>x.width),h=items.Sum(x=>x.height);
        if((long)w*h>MaxPixels*2L)return null;
        var result=new Bitmap(w,h,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(result)){
            int top=0;g.Clear(Color.White);
            foreach(var x in items)using(var ms=new MemoryStream(x.png))using(var image=Image.FromStream(ms)){
                g.DrawImageUnscaled(image,0,top);top+=image.Height;
            }
        }
        return result;
    }
    internal static string Run(string action,ToolOptions opt){
        if(Locked)return "locked";
        var parts=action.Split('/');string kind=parts[0];
        if(kind!="shots"&&kind!="clips"&&kind!="templates")return "invalid";
        if((kind=="shots"&&!opt.Shots)||(kind=="clips"&&!opt.History))return "off";
        if(parts.Length==1)return List(kind,opt);
        bool pics=kind=="shots",template=kind=="templates";
        if(parts.Length!=4||parts[1]!=ticket||ticketKind!=kind||Now-issued>60000)return "stale";
        string cmd=parts[2];
        if(cmd=="sync"&&!template&&parts[3]=="0")return List(kind,opt,true);
        if(cmd=="preview"&&pics){
            var x=bank.Find(a=>a.id==parts[3]&&a.png!=null);
            if(x==null)return "missing";
            using(var m=new MemoryStream(x.png))using(var img=Image.FromStream(m))return Preview(img,1500);
        }
        ticket=null;
        if(!template&&cmd=="undo"&&Now<until&&trash.Any()&&trash.All(a=>(a.png!=null)==pics)){
            if(bank.Count(x=>(x.png!=null)==pics)+trash.Count>(pics?8:15))return "limit";
            foreach(var x in trash.AsEnumerable().Reverse())Add(x);
            trash.Clear();return "ok";
        }
        if(!template&&cmd=="clear"){
            bank.RemoveAll(x=>(x.png!=null)==pics);trash.Clear();Updated();return "ok";
        }
        string text=null;Entry[] items=null;
        if(template){
            int index;
            if(!int.TryParse(parts[3],out index)||index<0||index>=opt.Phrases.Count)return "invalid";
            text=opt.Phrases[index].Body;
        }else{
            var ids=parts[3].Split('.');
            if(ids.Length>15||ids.Distinct().Count()!=ids.Length)return "invalid";
            items=ids.Select(i=>bank.Find(x=>x.id==i&&x.shared&&(x.png!=null)==pics)).ToArray();
            if(items.Any(x=>x==null))return "missing";
            if(cmd=="pin"){bool pin=items.Any(x=>!x.pin);foreach(var x in items)x.pin=pin;Updated();return "ok";}
            if(cmd=="delete"){
                trash.Clear();trash.AddRange(items);until=Now+12000;
                foreach(var x in items)bank.Remove(x);Updated();return "ok";
            }
            if(!pics)text=String.Join(Environment.NewLine,items.Select(x=>x.text));
        }
        if(cmd=="draft"){
            if(!pics||items==null||items.Length!=1||!Target(true))return "focus";
            template=true;cmd="paste";
        }
        if(cmd!="copy"&&cmd!="paste")return "invalid";
        if(cmd=="paste"&&!Target(template))return "focus";
        var payload=new DataObject();
        payload.SetData("ExcludeClipboardContentFromMonitorProcessing",false,new MemoryStream(new byte[]{1,0,0,0}));
        if(pics){
            using(var image=Combine(items)){
                if(image==null)return "limit";
                payload.SetImage(image);Clipboard.SetDataObject(payload,true,3,20);
            }
        }else{payload.SetText(text);Clipboard.SetDataObject(payload,true,3,20);}
        selection.Reset();sequence=GetClipboardSequenceNumber();
        if(cmd=="copy")return "ok";
        if(Locked||!Target(template)||GetClipboardSequenceNumber()!=sequence)return "focus";
        return PanelActions.Paste()?"ok":"busy";
    }
}
