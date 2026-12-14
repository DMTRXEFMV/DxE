using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;

internal static class PublicReleaseTest {
    static void Check(bool success,string label){
        if(!success)throw new Exception(label);
        Console.WriteLine("OK "+label);
    }
    static void Reject(Action action,string label){
        try{action();}catch(CryptographicException){Check(true,label);return;}
        catch(InvalidDataException){Check(true,label);return;}
        throw new Exception(label);
    }
    internal static void Run(string dir,byte[] old,byte[] next){
        string cache=Path.Combine(dir,"public"),magic=Release.PublicMagic;
        Check(Download.Allowed(new Uri(Download.Latest),false)&&Download.Allowed(new Uri(Download.Sdk),true),"HTTPS release sources");
        Check(!Download.Allowed(new Uri("http://github.com/x"),false)&&!Download.Allowed(new Uri("https://github.com.example.org/x"),false)
              &&!Download.Allowed(new Uri("https://github.com:1234/x"),false),"reject unrelated redirects");
        Check(GitHubUpdates.Version(20100)=="2.1.0","build number formatting");
        Check(GitHubUpdates.Stage(old,cache,0)==20100,"initial public installation");
        Reject(()=>Release.Verify(old),"different channels cannot be mixed");
        Reject(()=>GitHubUpdates.Stage(next.Take(50).ToArray(),cache,20100),"reject short download");
        var bad=(byte[])next.Clone();bad[15]^=1;
        Reject(()=>GitHubUpdates.Stage(bad,cache,20100),"reject modified payload");
        bad=(byte[])next.Clone();bad[4]^=1;
        Reject(()=>GitHubUpdates.Stage(bad,cache,20100),"build number is signed");
        Check(Release.Cached(cache,magic)==20100,"damaged update leaves last build intact");
        Check(GitHubUpdates.Stage(next,cache,20100)==20101,"switch to signed public update");
        Check(GitHubUpdates.Stage(old,cache,20101)==20101&&GitHubUpdates.Stage(next,cache,20101)==20101,"no downgrade or repeat");
        string runtime=Release.Prepare(cache,20101,dir,magic);
        Check(Directory.GetFiles(runtime).Length==3&&Release.PublicFiles.All(f=>File.Exists(Path.Combine(runtime,f))),"deploy exactly host, UI and APK");
        File.WriteAllText(Path.Combine(cache,Release.Name(20101)+".failed"),"test");
        Check(Release.Cached(cache,magic)==20100&&GitHubUpdates.Stage(next,cache,20100)==20100,"failed build stays quarantined");
        Check(!Directory.GetFiles(cache,"*.part").Any(),"no partial packages");
        Android(runtime,dir);
    }
    static void Android(string folder,string state){
        var calls=new List<string>();
        string dump="  versionCode=1 minSdk=26 targetSdk=33\n";
        string result="Success\n";
        Func<string,int,string> device=(s,t)=>{
            calls.Add(s);
            if(s.StartsWith("shell dumpsys"))return dump;
            if(s.StartsWith("install -r "))return result;
            if(s.StartsWith("push "))return "ok";
            throw new Exception("unexpected command");
        };
        Func<bool,bool,bool> ensure=(installed,request)=>AndroidUpdate.Ensure(folder,"test-device",installed,request,state,device);
        Check(!ensure(false,false)&&calls.Count==0,"no first install on an unrelated device");
        Check(ensure(false,true)&&calls.Count==1&&calls[0].StartsWith("install -r "),"explicit initial installation");
        calls.Clear();
        Check(ensure(true,false)&&calls.Count==2&&calls[1].StartsWith("install -r "),"in-place Android update");
        calls.Clear();dump="versionCode=9999 minSdk=26";
        Check(ensure(true,true)&&calls.Count==1,"newer Android version retained");
        calls.Clear();dump="versionCode="+AndroidUpdate.VersionCode;
        Check(ensure(true,false)&&calls.Count==1,"current APK left alone");
        calls.Clear();dump="unreadable";
        Check(ensure(true,true)&&calls.Count==1,"unknown version never replaced");
        calls.Clear();dump="  versionCode=1\n";result="Failure [INSTALL_FAILED_USER_RESTRICTED]";
        Check(ensure(true,false)&&calls.Count==3&&calls.Last().EndsWith(AndroidUpdate.Target),"MIUI fallback to Downloads");
        calls.Clear();
        Check(ensure(true,false)&&calls.Count==1,"do not repeat declined USB request");
        calls.Clear();result="Failure [INSTALL_FAILED_UPDATE_INCOMPATIBLE]";
        Check(ensure(true,true)&&calls.Count==2&&AndroidUpdate.Status.Contains("Подпись"),"signature mismatch preserves installed client");
        calls.Clear();result="Success\r\n";
        Check(ensure(true,true)&&calls.Count==2&&Directory.GetFiles(state,"apk-*.txt").Length==0,"user-initiated retry clears marker");
    }
}
