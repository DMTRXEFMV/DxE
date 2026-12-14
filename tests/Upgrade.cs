using System;
using System.IO;
using System.Security.Cryptography;
class Upgrade {
    static void Check(bool yes,string label){if(!yes)throw new Exception(label);Console.WriteLine("OK "+label);}
    internal static void Run(string[] a){
        string dir=Path.Combine(a[0],Guid.NewGuid().ToString("N"));
        string channel=Path.Combine(dir,"feed"),cache=Path.Combine(dir,"cache");
        Directory.CreateDirectory(channel);
        var b1=Release.Read(a[1]);var b2=Release.Read(a[2]);
        int v1=Release.Verify(b1),v2=Release.Verify(b2);Check(v2>v1,"monotonic builds");
        string first=Path.Combine(channel,Release.Name(v1)),second=Path.Combine(channel,Release.Name(v2));
        File.WriteAllBytes(first,b1);Check(Release.Pull(channel,cache,0)==v1,"first install");
        Check(Release.Cached(cache)==v1,"local fallback");
        Check(Release.Pull(channel,cache,v1)==v1,"no duplicate");
        var bad=(byte[])b2.Clone();bad[208]^=1;File.WriteAllBytes(second,bad);
        bool failed=false;try{Release.Pull(channel,cache,v1);}catch(CryptographicException){failed=true;}
        Check(failed&&Release.Cached(cache)==v1,"modified package rejected");
        File.WriteAllBytes(second,b2);Check(Release.Pull(channel,cache,v1)==v2,"valid update");
        Check(Release.Cached(cache)==v2,"cache selects latest");
        string prepared=Release.Prepare(cache,v2,dir);
        foreach(var file in Release.Files)Check(File.Exists(Path.Combine(prepared,file)),file);
        Check(Release.Pull(channel,cache,v2)==v2,"downgrade ignored");
        File.WriteAllText(Path.Combine(cache,Release.Name(v2)+".failed"),"test");
        Check(Release.Cached(cache)==v1&&Release.Pull(channel,cache,v1)==v1,"rollback to healthy package");
    }
}
