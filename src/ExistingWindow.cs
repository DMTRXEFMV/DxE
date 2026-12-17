using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

internal static partial class ExistingWindow {
    internal const string Telegram="web.telegram.org-418B0756_sb0g6fnkn3yk0!App";
    internal const string Max="web.max.ru-B67E795E_j73y7kxtkvwvj!App";
    internal const string Codex="OpenAI.Codex_2p2nqsd0c76g0!App";
    const string TelegramWeb="ibblmnobmgdmpoeblocemifbpglakpoi",MaxWeb="jaadefahflmkfinoajcpnhcejikckjdh";
    delegate bool EachWindow(IntPtr hwnd,IntPtr data);
    [DllImport("user32.dll")]static extern bool EnumWindows(EachWindow callback,IntPtr data);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern IntPtr GetLastActivePopup(IntPtr hwnd);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr hwnd,int command);
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,StringBuilder name,int count);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowTextLength(IntPtr hwnd);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(int access,bool inherit,uint pid);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder name,ref int length);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern int GetApplicationUserModelId(IntPtr process,ref uint length,StringBuilder id);
    [DllImport("shell32.dll")]static extern int SHGetPropertyStoreForWindow(IntPtr window,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IStore store);
    [DllImport("ole32.dll")]static extern int PropVariantClear(ref Value value);
    [StructLayout(LayoutKind.Sequential)]struct Key {public Guid fmtid;public uint pid;}
    [StructLayout(LayoutKind.Explicit,Size=24)]struct Value {[FieldOffset(0)]public ushort type;[FieldOffset(8)]public IntPtr data;}
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStore {
        void GetCount(out uint count);
        void GetAt(uint n,out Key key);
        [PreserveSig]int GetValue(ref Key key,out Value prop);
    }
    static string Property(IntPtr hwnd,uint id){
        IStore store=null;
        try{
            Guid iid=typeof(IStore).GUID;
            if(SHGetPropertyStoreForWindow(hwnd,ref iid,out store)!=0||store==null)return "";
            Key key=new Key{fmtid=new Guid("9f4c2855-9f79-4b39-a8d0-e1d42de1d5f3"),pid=id};
            Value prop;
            if(store.GetValue(ref key,out prop)==0)try{
                if(prop.type==31&&prop.data!=IntPtr.Zero)return Marshal.PtrToStringUni(prop.data)??"";
            }finally{PropVariantClear(ref prop);}
        }catch(COMException){}finally{if(store!=null)Marshal.ReleaseComObject(store);}
        return "";
    }
    internal class Window {
        internal IntPtr Hwnd;
        internal string Path,Class,ProcessId;
        string model,web;
        internal string AppId{get{return model??(model=Hwnd==IntPtr.Zero?"":Property(Hwnd,5));}set{model=value;}}
        internal string WebId{get{return web??(web=Hwnd==IntPtr.Zero?"":WebKey(Property(Hwnd,2)));}set{web=value;}}
    }
    static string WebKey(string command){
        return Regex.Match(command??"", @"(?:^|\s)--app-id=""?([a-p]{32})(?:\s|""|$)",RegexOptions.IgnoreCase).Groups[1].Value;
    }
    static string ClassName(IntPtr hwnd){
        var s=new StringBuilder(160);GetClassName(hwnd,s,s.Capacity);return s.ToString();
    }
    internal static Window Describe(IntPtr hwnd){
        uint pid;
        if(!IsWindowVisible(hwnd)||GetWindowThreadProcessId(hwnd,out pid)==0)return null;
        if((GetWindowLong(hwnd,-20)&0x08000080)!=0||GetWindowTextLength(hwnd)==0)return null;
        var window=DescribeProcess(pid);
        if(window!=null){window.Hwnd=hwnd;window.Class=ClassName(hwnd);}
        return window;
    }
    internal static Window DescribeProcess(uint pid){
        IntPtr process=OpenProcess(0x1000,false,pid);
        if(process==IntPtr.Zero)return null;
        try{
            var path=new StringBuilder(1024);int n=path.Capacity;
            if(!QueryFullProcessImageName(process,0,path,ref n))return null;
            var id=new StringBuilder(256);uint size=(uint)id.Capacity;
            string package=GetApplicationUserModelId(process,ref size,id)==0?id.ToString():"";
            return new Window{Path=path.ToString(),Class="",ProcessId=package};
        }finally{CloseHandle(process);}
    }
    internal static IntPtr FindFirst(Predicate<Window> match){
        IntPtr found=IntPtr.Zero;
        EnumWindows((hwnd,unused)=>{
            try{var item=Describe(hwnd);if(item!=null&&match(item)){found=hwnd;return false;}}catch{}
            return true;
        },IntPtr.Zero);
        return found;
    }
    static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    static bool App(Window w,string package,string web){
        if(Eq(w.ProcessId,package)||Eq(w.AppId,package))return true;
        return web!=""&&(w.AppId.IndexOf(web,StringComparison.OrdinalIgnoreCase)>=0||Eq(w.WebId,web));
    }
    // A regular browser window, Telegram Web and MAX may all share a single Edge process.
    // Use the window's AppUserModelID. Titles are neither read nor compared.
    internal static bool Matches(Window w,string kind,string target,string web){
        string exe=Path.GetFileName(w.Path);
        if(kind=="files")return Eq(w.Class,"CabinetWClass")&&Eq(exe,"explorer.exe");
        if(kind=="calc")return Eq(exe,"CalculatorApp.exe")||Eq(exe,"Calculator.exe")||
            (Eq(exe,"ApplicationFrameHost.exe")&&w.AppId.StartsWith("Microsoft.WindowsCalculator_",StringComparison.OrdinalIgnoreCase));
        if(kind=="app")return RunningApps.PackageId(target)&&(Eq(w.ProcessId,target)||Eq(w.AppId,target));
        if(kind=="note"&&Eq(exe,"Notepad.exe")&&(w.ProcessId??"").StartsWith("Microsoft.WindowsNotepad_",StringComparison.OrdinalIgnoreCase))return true;
        if(kind=="codex")return Eq(w.ProcessId,Codex)||Eq(w.AppId,Codex);
        if(kind=="telegram"||web==TelegramWeb)return App(w,Telegram,TelegramWeb);
        if(kind=="max"||web==MaxWeb)return App(w,Max,MaxWeb);
        if(!String.IsNullOrEmpty(web))return Eq(w.WebId,web)||w.AppId.IndexOf(web,StringComparison.OrdinalIgnoreCase)>=0;
        if(String.IsNullOrEmpty(target))return false;
        string launch=Path.GetFileName(target);
        if(Eq(launch,"1cestart.exe")||Eq(launch,"1cv8s.exe")){
            bool client=Eq(exe,"1cv8c.exe")||Eq(exe,"1cv8.exe")||Eq(exe,"1cv8s.exe");
            return Eq(w.Path,target)||(client&&w.Class.StartsWith("V8",StringComparison.OrdinalIgnoreCase));
        }
        if(!Eq(w.Path,target))return false;
        if(Eq(launch,"chrome.exe")||Eq(launch,"msedge.exe")){
            string id=w.AppId;
            return !id.StartsWith("web.",StringComparison.OrdinalIgnoreCase)&&id.IndexOf("_crx_",StringComparison.OrdinalIgnoreCase)<0;
        }
        return true;
    }
    static void Release(object obj){if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
    static object Read(object obj,string name,params object[] args){
        return obj.GetType().InvokeMember(name,System.Reflection.BindingFlags.GetProperty|System.Reflection.BindingFlags.InvokeMethod,null,obj,args);
    }
    static string Shortcut(string file,out string web){
        web="";
        object shell=null,link=null;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            link=Read(shell,"CreateShortcut",file);
            string arguments=(string)Read(link,"Arguments")??"";
            string target=Environment.ExpandEnvironmentVariables((string)Read(link,"TargetPath")??"");
            if(!Looks.LocalPath(target))return null;
            var exe=Path.GetFileName(target);
            if(Eq(exe,"msedge_proxy.exe")||Eq(exe,"chrome_proxy.exe")||Eq(exe,"msedge.exe")||Eq(exe,"chrome.exe"))
                web=WebKey(arguments);
            // Parameterised shortcuts may refer to a specific document, database or profile.
            if(!String.IsNullOrWhiteSpace(arguments)&&web=="")return null;
            return target;
        }catch{return null;}finally{Release(link);Release(shell);}
    }
    internal static bool SameFolder(string current,string target,bool downloads){
        if(String.IsNullOrWhiteSpace(current)||String.IsNullOrWhiteSpace(target))return false;
        if(downloads&&(Eq(current,"shell:Downloads")||Eq(current,"::{374DE290-123F-4565-9164-39C4925E467B}")||
           Eq(current,"::{088E3905-0323-4B02-9826-5D99428E115F}")))return true;
        if(current.StartsWith("file:",StringComparison.OrdinalIgnoreCase)){
            Uri uri;if(!Uri.TryCreate(current,UriKind.Absolute,out uri)||!uri.IsFile)return false;
            current=uri.LocalPath;
        }
        return Eq(current.TrimEnd('\\'),target.TrimEnd('\\'));
    }
    static IntPtr Folder(string target,bool downloads){
        object shell=null,windows=null;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            windows=Read(shell,"Windows");
            int count=Convert.ToInt32(Read(windows,"Count"));
            for(int i=0;i<count;i++){
                object item=null,doc=null,folder=null,self=null;
                try{
                    item=Read(windows,"Item",i);
                    IntPtr hwnd=new IntPtr(Convert.ToInt64(Read(item,"HWND")));
                    if(!Eq(ClassName(hwnd),"CabinetWClass"))continue;
                    if(SameFolder(Read(item,"LocationURL") as string,target,downloads))return hwnd;
                    doc=Read(item,"Document");folder=Read(doc,"Folder");self=Read(folder,"Self");
                    if(SameFolder(Read(self,"Path") as string,target,downloads))return hwnd;
                }catch{}finally{Release(self);Release(folder);Release(doc);Release(item);}
            }
        }catch{}finally{Release(windows);Release(shell);}
        return IntPtr.Zero;
    }
    internal static IntPtr Find(Tile tile,string path){
        if(tile.Kind=="url"||tile.Kind=="calendar")return IntPtr.Zero;
        if(tile.Kind=="folder"||tile.Kind=="downloads"||tile.Kind=="music"||tile.Kind=="pictures"||tile.Kind=="docs")
            return Folder(path,tile.Kind=="downloads");
        string web="",target=path;
        if(tile.Kind=="exe"&&path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
            target=Shortcut(path,out web);
            if(target==null)return IntPtr.Zero;
        }
        return FindFirst(w=>Matches(w,tile.Kind,target,web));
    }
    internal static void Activate(IntPtr hwnd){
        if(!IsWindowVisible(hwnd)||IsIconic(hwnd))ShowWindowAsync(hwnd,9);
        var popup=GetLastActivePopup(hwnd);
        if(popup!=IntPtr.Zero&&IsWindowVisible(popup))hwnd=popup;
        if(hwnd!=GetForegroundWindow())SetForegroundWindow(hwnd);
        // Windows may flash the taskbar instead of granting foreground focus.
        // Never start a second copy just because focus was refused.
    }
    static readonly object gate=new object();
    static readonly Dictionary<string,long> recent=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
    internal static bool Start(Tile tile,string path,ProcessStartInfo command){
        lock(gate){
            IntPtr hwnd=Find(tile,path);
            if(hwnd!=IntPtr.Zero){Activate(hwnd);return true;}
            string key=tile.Kind+"|"+path;
            long now=Stopwatch.GetTimestamp(),stamp;
            if(recent.TryGetValue(key,out stamp)&&now-stamp<Stopwatch.Frequency*(tile.Kind=="url"?0.65:3.0))return true;
            using(var child=Process.Start(command)){}
            if(recent.Count>64)recent.Clear();
            recent[key]=Stopwatch.GetTimestamp();
            return true;
        }
    }
}
