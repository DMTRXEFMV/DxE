using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

internal static partial class ExistingWindow {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr w,StringBuilder text,int n);
    internal sealed class Target {
        internal readonly string Key=Guid.NewGuid().ToString("N");
        internal IntPtr Hwnd;
        internal uint Pid;
        internal string Path,Class,Name;
        internal bool Same(Target t){return t!=null&&Hwnd==t.Hwnd&&Pid==t.Pid&&Path==t.Path&&Class==t.Class;}
        internal bool Alive(){return Same(Inspect(Hwnd));}
        internal object Card(bool titles,int number){
            var text=new StringBuilder(108);
            if(titles)GetWindowText(Hwnd,text,text.Capacity);
            var path=Path;
            var raw=Looks.LocalPath(path)?Looks.IconBytes(new Tile(Name,"exe"){Target=path}):null;
            return new{key=Key,name=Name,title=titles?text.ToString():"",index=number,
                icon=raw==null||raw.Length>60000?null:"data:image/png;base64,"+Convert.ToBase64String(raw)};
        }
    }
    static readonly object historyGate=new object();
    static readonly List<Target> history=new List<Target>();
    static Target back;
    static long until;
    internal static bool Database(string exe){
        return new[]{"1cestart.exe","1cv8s.exe","1cv8c.exe","1cv8.exe"}.Contains(exe,StringComparer.OrdinalIgnoreCase);
    }
    static Target Inspect(IntPtr handle){
        if(handle==IntPtr.Zero)return null;
        var w=Describe(handle);
        uint pid;
        if(w==null||GetWindowThreadProcessId(handle,out pid)==0)return null;
        var exe=Path.GetFileName(w.Path);
        if(Eq(exe,"DeckApp.exe")||Eq(exe,"ShellExperienceHost.exe")||Eq(exe,"StartMenuExperienceHost.exe")||
           Eq(exe,"SearchHost.exe")||Eq(exe,"LockApp.exe")||Eq(exe,"explorer.exe")&&w.Class!="CabinetWClass")return null;
        string label=Database(exe)?"1С":Eq(exe,"explorer.exe")?"Проводник":Eq(exe,"Code.exe")?"VS Code":Path.GetFileNameWithoutExtension(exe);
        if(label.Length>22)label=label.Substring(0,22);
        return new Target{Hwnd=handle,Pid=pid,Path=w.Path,Class=w.Class,Name=label};
    }
    internal static Target SampleRecent(){
        lock(historyGate){
            var live=Inspect(GetForegroundWindow());
            if(live==null)return null;
            var same=history.FirstOrDefault(x=>x.Same(live));
            if(same!=null){history.Remove(same);live=same;}
            history.Insert(0,live);
            if(history.Count>3)history.RemoveAt(3);
            return live;
        }
    }
    internal static void Remember(Target t){
        if(t==null||Eq(t.Name,"Codex"))return;
        lock(historyGate){back=t;until=Stopwatch.GetTimestamp()+120*Stopwatch.Frequency;}
    }
    internal static object ReturnButton(){
        lock(historyGate){
            if(back==null)return null;
            if(Stopwatch.GetTimestamp()>until||!back.Alive())back=null;
            return back==null?null:new{key=back.Key,name=back.Name};
        }
    }
    internal static string Recent(bool titles){
        Target[] list;
        lock(historyGate){
            history.RemoveAll(x=>!x.Alive());list=history.ToArray();
        }
        return Cards(list,titles,"");
    }
    internal static string Cards(Target[] list,bool titles,string pick){
        return new JavaScriptSerializer().Serialize(new{pick=pick,items=list.Select((x,i)=>x.Card(titles,i+1)).ToArray()});
    }
    internal static string Return(string key){
        lock(historyGate){
            Target t=history.FirstOrDefault(x=>x.Key==key);
            if(back!=null&&back.Key==key&&Stopwatch.GetTimestamp()<=until){t=back;back=null;}
            if(t==null||!t.Alive())return "missing";
            Activate(t.Hwnd);
            return GetForegroundWindow()==t.Hwnd?"ok":"attention";
        }
    }
    internal static bool IsDatabaseStep(Tile t){
        if(t.Kind!="exe"||String.IsNullOrEmpty(t.Target))return false;
        string web;
        string target=t.Target.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)?Shortcut(t.Target,out web):t.Target;
        return target!=null&&Database(Path.GetFileName(target));
    }
    internal static Target[] Databases(){
        var rows=new List<Target>();
        FindFirst(w=>{
            if(Database(Path.GetFileName(w.Path))&&w.Class.StartsWith("V8",StringComparison.OrdinalIgnoreCase)){
                var h=Inspect(w.Hwnd);if(h!=null)rows.Add(h);
            }
            return rows.Count>=20;
        });
        return rows.ToArray();
    }
}

internal static class WorkSet {
    static readonly object gate=new object();
    static readonly string[] allowed={"exe","app","folder","files","tasks","calc","note","docs","music","pictures","downloads","codex","telegram","max"};
    internal static bool Allowed(string kind){return allowed.Contains(kind);}
    internal static IEnumerable<Tile> Order(Tile tile){
        return tile.Steps.Where((step,i)=>i!=tile.Final).Concat(new[]{tile.Steps[tile.Final]});
    }
    static long last;
    static Tile waiting;
    static string pending;
    static long expires;
    static ExistingWindow.Target[] choices;
    internal static string Select(string ticket,string key,Func<Tile,bool> current,Action<string> page){
        lock(gate){
            var t=waiting;
            if(t==null||ticket!=pending||Stopwatch.GetTimestamp()>expires||!current(t))return "missing";
            var found=choices.FirstOrDefault(x=>x.Key==key);
            waiting=null;
            if(found==null||!found.Alive())return "missing";
            return Run(t,found,page);
        }
    }
    internal static string Start(Tile t,bool titles,Action<string> page){
        lock(gate){
            if(DeckConfig.Problem(t,true)!=null)return "invalid";
            if(Stopwatch.GetTimestamp()-last<Stopwatch.Frequency*2)return "busy";
            waiting=null;
            if(t.Steps.Any(ExistingWindow.IsDatabaseStep)){
                choices=ExistingWindow.Databases();
                if(choices.Length>1){
                    pending=Guid.NewGuid().ToString("N");waiting=t;
                    expires=Stopwatch.GetTimestamp()+Stopwatch.Frequency*45;
                    return ExistingWindow.Cards(choices,titles,pending);
                }
                if(choices.Length==1)return Run(t,choices[0],page);
            }
            return Run(t,null,page);
        }
    }
    static string Run(Tile t,ExistingWindow.Target database,Action<string> page){
        last=Stopwatch.GetTimestamp();int failed=0;
        foreach(var step in Order(t))try{
            if(database!=null&&ExistingWindow.IsDatabaseStep(step)){
                if(database.Alive())ExistingWindow.Activate(database.Hwnd);else failed++;
            }else if(!Launch.Run(step))failed++;
        }catch{failed++;}
        if(failed==0&&t.Tab!="keep")page(t.Tab);
        return failed==0?"ok":"partial";
    }
}
