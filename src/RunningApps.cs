using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// A snapshot exists only while the picker is open. Never copy a PID, a window title
// or process arguments into a button. A program may have closed before selection.
internal static class RunningApps {
    internal sealed class Choice {
        internal Tile Button;
        internal string Title,File;
        internal bool Background;
        internal string Key{get{return Button.Kind+"|"+Button.Target;}}
        internal bool Matches(string query){
            return String.IsNullOrEmpty(query)||Title.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0||
                File.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||
                Path.GetFileName(Button.Target).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
        }
    }
    static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    // Only a package family followed by an application id is legal after shell:AppsFolder\.
    internal static bool PackageId(string id){
        return !String.IsNullOrEmpty(id)&&id.Length<=128&&Regex.IsMatch(id,@"\A[A-Za-z0-9.-]{3,50}_[A-Za-z0-9]{13}![A-Za-z0-9][A-Za-z0-9.-]{0,63}\z");
    }
    internal static string Clean(string text,string fallback){
        string name=Regex.Replace(text??"",@"[\p{C}\s]+"," ").Trim();
        return name.Length==0?fallback:name;
    }
    static string Product(string path){
        try{
            var info=FileVersionInfo.GetVersionInfo(path);
            return String.IsNullOrWhiteSpace(info.ProductName)?info.FileDescription:info.ProductName;
        }catch{return null;}
    }
    // Never pin the unpacked build-xxxxx\DeckApp.exe. That directory rolls off at the next updates.
    internal static string Launcher(string path){
        var dir=Path.GetDirectoryName(path);
        if(!Eq(Path.GetFileName(path),"DeckApp.exe")||!Regex.IsMatch(Path.GetFileName(dir)??"",@"^build-\d+$"))return path;
        string parent=Path.GetDirectoryName(dir);
        return parent==null?path:Path.Combine(parent,"DxE.exe");
    }
    internal static Choice Identify(ExistingWindow.Window w,bool background,string self,Func<string,string> product){
        if(w==null||!Looks.LocalPath(w.Path)||!w.Path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return null;
        string path=w.Path,file=Path.GetFileName(path),kind="exe",target=path,title=null;
        if(Eq(path,self)||Eq(path,Launcher(self))){
            target=Launcher(self);title="TaktDex";
        }else if(Eq(file,"explorer.exe")&&ExistingWindow.Matches(w,"files","",""))kind="files";
        else if(ExistingWindow.Matches(w,"calc","",""))kind="calc";
        else if(ExistingWindow.Matches(w,"codex","",""))kind="codex";
        else if(ExistingWindow.Matches(w,"telegram","",""))kind="telegram";
        else if(ExistingWindow.Matches(w,"max","",""))kind="max";
        else if(Eq(file,"Notepad.exe")&&(w.ProcessId??"").StartsWith("Microsoft.WindowsNotepad_",StringComparison.OrdinalIgnoreCase))kind="note";
        else if(Eq(file,"Taskmgr.exe")&&Eq(path,Path.Combine(Environment.SystemDirectory,"Taskmgr.exe")))kind="tasks";
        else if(PackageId(w.ProcessId)||PackageId(w.AppId)){
            kind="app";target=PackageId(w.ProcessId)?w.ProcessId:w.AppId;
        }else if(Eq(file,"ApplicationFrameHost.exe")||path.IndexOf(@"\WindowsApps\",StringComparison.OrdinalIgnoreCase)>=0||
            ((Eq(file,"msedge.exe")||Eq(file,"chrome.exe"))&&!ExistingWindow.Matches(w,"exe",path,"")))return null;
        Tile button;
        if(kind!="exe"&&kind!="app"){
            button=DeckConfig.Builtin(kind);title=button.Name;
        }else{
            if(title==null)title=Clean(product(path),Path.GetFileNameWithoutExtension(path));
            if(Eq(file,"Code.exe")&&title.IndexOf("Visual Studio Code",StringComparison.OrdinalIgnoreCase)>=0)title="VS Code";
            if(Eq(file,"chrome.exe")&&Eq(title,"Google Chrome"))title="Chrome";
            if(Eq(file,"ApplicationFrameHost.exe"))title=target.Split('_')[0];
            button=new Tile(title.Substring(0,Math.Min(22,title.Length)).TrimEnd(),kind){Target=target};
        }
        if(DeckConfig.Problem(button,false)!=null)return null;
        return new Choice{Button=button,Title=title,File=file,Background=background};
    }
    internal static Choice[] Unique(IEnumerable<Choice> source){
        return source.Where(x=>x!=null).OrderBy(x=>x.Background).GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase)
            .Select(g=>g.First()).OrderBy(x=>x.Background).ThenBy(x=>x.Title,StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(x=>x.Button.Target,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static Choice[] Scan(bool includeBackground){
        var found=new List<Choice>();
        var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        string self=Application.ExecutablePath;
        Func<string,string> name=path=>{
            string value;
            if(!names.TryGetValue(path,out value))names[path]=value=Product(path);
            return value;
        };
        ExistingWindow.FindFirst(w=>{
            if(!Looks.LocalPath(w.Path)||!File.Exists(w.Path))return false;
            paths.Add(w.Path);
            found.Add(Identify(w,false,self,name));
            return false;
        });
        if(includeBackground){
            int session;
            using(var me=Process.GetCurrentProcess())session=me.SessionId;
            string system=Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\')+"\\";
            foreach(var p in Process.GetProcesses())using(p)try{
                if(p.SessionId!=session)continue;
                var w=ExistingWindow.DescribeProcess((uint)p.Id);
                if(w==null||!Looks.LocalPath(w.Path)||w.Path.StartsWith(system,StringComparison.OrdinalIgnoreCase)||
                   !paths.Add(w.Path)||!File.Exists(w.Path))continue;
                found.Add(Identify(w,true,self,name));
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(ArgumentException){}
        }
        return Unique(found);
    }
}

internal sealed partial class StudioWindow {
    internal Func<bool,RunningApps.Choice[]> AppSource=RunningApps.Scan;
    RunningApps.Choice[] programs;
    bool picking,showBackground;
    string filter="";
    int offset;
    const int PageLength=6;
    Panel results;
    TextBox programSearch;
    void OpenPrograms(){
        picking=true;showBackground=false;programs=null;filter="";offset=0;Draw();
    }
    void ClosePrograms(){
        picking=false;programs=null;filter="";results=null;programSearch=null;
    }
    void BackToDeck(){ClosePrograms();Draw();}
    void PickProgram(RunningApps.Choice option){
        var t=option.Button;
        if(DeckConfig.Problem(t,true)!=null){Say("Файл недоступен. Обновите список или выберите другую программу.");return;}
        d.Profiles[d.Active][slot]=t;
        BackToDeck();Say("Кнопка "+(slot+1).ToString("00")+"  ·  "+t.Name+"   /   Нажмите «Сохранить»");
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(!picking&&key==(Keys.Control|Keys.F)){Navigate(15);return true;}
        if(picking&&key==Keys.Escape){BackToDeck();return true;}
        if(picking&&key==Keys.Enter&&programSearch!=null&&programSearch.Focused){
            var first=results.Controls.OfType<Button>().FirstOrDefault();
            if(first!=null)first.PerformClick();
            return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    void Programs(){
        L(page,"Поиск",5,4,60,34,10,true);
        programSearch=Input(filter,67,4,288,80,q=>{filter=q;offset=0;DrawPrograms();});
        programSearch.AccessibleName="Поиск по названию или имени EXE";
        B(page,showBackground?"Фоновые  •  вкл":"Фоновые  •  выкл",366,3,179,36,()=>{
            showBackground=!showBackground;programs=null;offset=0;Draw();
        },showBackground);
        B(page,"Обновить",554,3,150,36,()=>{programs=null;offset=0;Draw();});
        results=new SurfacePanel{Bounds=R(5,53,699,408),BackColor=back};
        page.Controls.Add(results);
        programSearch.Focus();
        DrawPrograms();
        if(programs!=null)return;
        var panel=results;
        var scan=AppSource;
        bool background=showBackground;
        ThreadPool.QueueUserWorkItem(delegate{
            RunningApps.Choice[] choices;
            try{choices=scan(background);}catch{choices=null;}
            try{
                BeginInvoke(new Action(()=>{
                    if(!picking||IsDisposed||results!=panel||panel.IsDisposed)return;
                    programs=choices??new RunningApps.Choice[0];
                    DrawPrograms();
                    if(choices==null)Say("Не удалось получить список программ. Нажмите «Обновить».");
                }));
            }catch(InvalidOperationException){}
        });
    }
    void DrawPrograms(){
        if(!picking||results==null)return;
        results.SuspendLayout();ResetControls(results);
        try{
            if(programs==null){L(results,"Ищем запущенные программы…",0,95,695,42,12,true);return;}
            string query=filter.Trim();
            var rows=programs.Where(p=>p.Matches(query)).ToArray();
            if(rows.Length==0){
                L(results,"Программы не найдены",5,102,695,43,13);
                L(results,"Измените запрос, включите фоновые процессы или обновите список.",5,145,690,45,10,true);
                return;
            }
            int end=Math.Min(rows.Length,offset+PageLength);
            for(int i=offset;i<end;i++){
                var item=rows[i];
                var b=B(results,item.Title,0,(i-offset)*59,699,53,()=>PickProgram(item));
                b.Image=Looks.Picture(item.Button);
                string desc=item.Button.Kind=="exe"?item.Button.Target:
                            item.Button.Kind=="app"?"Приложение Windows":
                            item.Button.Kind=="max"||item.Button.Kind=="telegram"?"Веб-приложение":"Встроенное действие TaktDex";
                b.AccessibleName=item.Title+"  "+item.File+"  "+desc;
                b.Content=g=>{
                    if(b.Image!=null)ArtImage(g,b.Image,R(13,11,31,31));
                    else TypeLine(g,item.Title.Substring(0,1).ToUpperInvariant(),FontAt(14),ink,R(12,6,34,39),true);
                    TypeLine(g,item.Title,FontAt(10.3f),ink,R(57,2,320,26));
                    TypeLine(g,desc,FontAt(8.7f),muted,R(57,25,605,23));
                    TypeLine(g,(item.Background?"Фон  ·  ":"")+item.File,FontAt(9),muted,R(392,2,265,26));
                    TypeLine(g,"+",FontAt(16),d.Light?ink:accent,R(653,0,43,52),true);
                };
            }
            L(results,(offset+1)+"–"+end+"  из  "+rows.Length,3,362,202,36,10,true);
            if(offset>0)B(results,"Назад",400,362,145,36,()=>{offset-=PageLength;DrawPrograms();});
            if(end<rows.Length)B(results,"Далее",554,362,145,36,()=>{offset+=PageLength;DrawPrograms();});
        }finally{results.ResumeLayout(true);}
    }
}
