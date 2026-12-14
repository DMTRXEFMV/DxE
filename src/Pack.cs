using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
class Pack {
    static void Main(string[] args){
        bool github=args.Length>0&&args[0]=="--github";
        string magic=github?Release.PublicMagic:"DXE2";
        if(github)args=Array.FindAll(args,a=>a!="--github");
        if(args.Length==1){
            var data=Release.Read(args[0]);Release.Unpack(data,null,magic);
            Console.WriteLine("OK "+Release.Verify(data,magic));return;
        }
        string folder=args[0];int build=int.Parse(args[1]);
        var file=Path.Combine(args[2],github?"DxE.deck":Release.Name(build));
        var key=Path.Combine(Release.Root,"Signing","release.key");
        using(var rsa=new RSACryptoServiceProvider()){
            rsa.PersistKeyInCsp=false;
            rsa.ImportCspBlob(ProtectedData.Unprotect(File.ReadAllBytes(key),null,DataProtectionScope.CurrentUser));
            using(var ms=new MemoryStream())
            using(var w=new BinaryWriter(ms)){
                w.Write(Encoding.ASCII.GetBytes(magic));w.Write(build);
                foreach(var name in github?Release.PublicFiles:Release.Files){
                    byte[] b=File.ReadAllBytes(Path.Combine(name=="DxE.apk"?args[2]:folder,name));
                    w.Write(b.Length);w.Write(b);
                }
                w.Flush();
                w.Write(rsa.SignData(ms.ToArray(),"SHA256"));w.Flush();
                byte[] package=ms.ToArray();
                if(Release.Verify(package,magic)!=build)throw new InvalidDataException();
                Release.Unpack(package,null,magic);
                using(var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write))f.Write(package,0,package.Length);
                Console.WriteLine(Path.GetFileName(file)+" verified");
            }
        }
    }
}
