using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Linq;
using System.IO.Compression;
using Microsoft.Win32;

internal static class WindowsStart {
    const string magic=Release.PublicMagic;
    static readonly string root=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string cache=Path.Combine(root,"packages");
    static readonly string tools=Path.Combine(root,"platform-tools");
    static readonly string[] files={"adb.exe","AdbWinApi.dll","AdbWinUsbApi.dll","NOTICE.txt"};
    static readonly string[] hashes={
        "850DE62FF164027A78F23F4FF3E38B1C0B697D84B3271E72F27C345AAC02BB5A",
        "440711D973A1BEC0AA50BA6CC9092C6B20FCC9CABBD96774630EF1EAA3F93E9F",
        "FBDD4B8E9646DF7C8BFBEFAE742727FEB0EC23A364C33885DE62DAB86AF902A5",
        "50BA5419A9E1F9E1236DEC2AABB18C0A179D225E29155567C9B0BAF2FC94A302"
    };
    static bool Valid(string dir,int i){
        try{
            var path=Path.Combine(dir,files[i]);
            return File.Exists(path)&&new FileInfo(path).Length<=Release.Limit&&Download.Hash(File.ReadAllBytes(path))==hashes[i];
        }catch{return false;}
    }
    static bool ToolsPresent(string dir){
        return Enumerable.Range(0,files.Length).All(i=>Valid(dir,i));
    }
    static void GetTools(){
        if(ToolsPresent(tools))return;
        Directory.CreateDirectory(tools);
        string sdk=Environment.GetEnvironmentVariable("ANDROID_HOME");
        foreach(string other in new[]{Path.Combine(Release.Root,"build-20001"),String.IsNullOrEmpty(sdk)?null:Path.Combine(sdk,"platform-tools")}){
            if(other==null||!ToolsPresent(other))continue;
            for(int i=0;i<files.Length;i++)
                if(!Valid(tools,i))File.Copy(Path.Combine(other,files[i]),Path.Combine(tools,files[i]),true);
            if(ToolsPresent(tools))return;
        }
        byte[] zip=Download.Fetch(true);
        if(Download.Hash(zip)!="03970B47FA3FA4115287C1ED1A47226BBEE4D7AF467ABF42B31DDCDBAC02722A")
            throw new InvalidDataException("Проверка архива Google не пройдена");
        using(var archive=new ZipArchive(new MemoryStream(zip),ZipArchiveMode.Read)){
            for(int i=0;i<files.Length;i++){
                if(Valid(tools,i))continue;
                using(var input=archive.GetEntry("platform-tools/"+files[i]).Open())
                using(var output=File.Create(Path.Combine(tools,files[i])))input.CopyTo(output);
            }
        }
        if(!ToolsPresent(tools))throw new InvalidDataException("Проверка ADB не пройдена");
    }
    static void RecordVersion(int build){
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\DxE",true)){
                if(key!=null)key.SetValue("DisplayVersion",GitHubUpdates.Version(build));
            }
        }catch{}
    }
    static void CompactCache(int current){
        // Keep one verified predecessor and any newer package that arrived during startup.
        bool previous=false;
        foreach(var n in Release.Versions(cache).Where(n=>n<current)){
            var file=Path.Combine(cache,Release.Name(n));
            try{
                if(!previous&&!File.Exists(file+".failed")&&Release.Verify(Release.Read(file),magic)==n){
                    Release.Unpack(Release.Read(file),null,magic); previous=true;continue;
                }
                if(!File.Exists(file+".failed"))File.Delete(file);
                var dir=Path.Combine(root,"build-"+n);
                foreach(var name in Release.PublicFiles)File.Delete(Path.Combine(dir,name));
                if(Directory.Exists(dir))Directory.Delete(dir,false);
            }catch{}
        }
    }
    static void Run(string[] args){
        if(!ToolsPresent(tools))throw new Exception("Файлы ADB отсутствуют или изменились. Повторите установку TaktDex.");
        using(var ready=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\DXE.Ready.v2")){
            for(;;){
                int v=Release.Cached(cache,magic);
                if(v==0)throw new Exception("Проверенная версия не найдена. Повторите установку TaktDex.");
                string dir=Release.Prepare(cache,v,root,magic);
                string flags="--github "+v+(args.Contains("--work")?" --work":"")+(args.Contains("--settings")?" --settings":"");
                var start=new ProcessStartInfo(Path.Combine(dir,"DeckApp.exe"),flags){WorkingDirectory=dir,UseShellExecute=false};
                ready.Reset();
                bool healthy=false;
                try{
                    using(var child=Process.Start(start)){
                        while(!child.HasExited){
                            if(ready.WaitOne(250)){healthy=true;break;}
                        }
                        if(healthy){
                            RecordVersion(v);CompactCache(v);
                            child.WaitForExit();
                            if(child.ExitCode==42&&Release.Cached(cache,magic)>v)continue;
                            return;
                        }
                    }
                }catch(System.ComponentModel.Win32Exception){if(healthy)throw;}
                File.WriteAllText(Path.Combine(cache,Release.Name(v)+".failed"),"Startup error");
            }
        }
    }
    static bool Running(string name){
        Mutex m;
        if(!Mutex.TryOpenExisting(name,out m))return false;
        m.Dispose();return true;
    }
    [STAThread] static int Main(string[] args){
        bool install=args.Length==2&&args[0]=="--install";
        try{
            if(args.Length==1&&args[0]=="--busy")return Running(@"Local\DXE.Window.v2")||Running(@"Local\DXE.Supervisor.v2")?1:0;
            bool first;
            using(var m=new Mutex(true,@"Local\DXE.Supervisor.v2",out first)){
                if(!first||Running(@"Local\DXE.Window.v2")){
                    if(!install)try{using(var h=EventWaitHandle.OpenExisting(@"Local\DXE.Edit.v2"))h.Set();}catch{}
                    return 2;
                }
                if(install){
                    var data=Release.Read(args[1]);
                    Release.Unpack(data,null,magic);
                    int n=Release.Verify(data,magic);
                    if(n<Release.Cached(cache,magic))return 3;
                    GetTools();
                    string failed=Path.Combine(cache,Release.Name(n)+".failed");
                    if(File.Exists(failed))File.Delete(failed);
                    GitHubUpdates.Stage(data,cache,0);
                    if(Release.Cached(cache,magic)!=n)return 4;
                }else Run(args);
            }
            return 0;
        }catch(Exception e){
            if(!install)MessageBox.Show(e.Message,"TaktDex",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        }
    }
}
