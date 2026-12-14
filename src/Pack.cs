using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
class Pack {
    static void Main(string[] args){
        if(args.Length==1){Console.WriteLine("OK "+Release.Verify(Release.Read(args[0])));return;}
        string folder=args[0];int build=int.Parse(args[1]);
        var file=Path.Combine(args[2],Release.Name(build));
        var key=Path.Combine(Release.Root,"Signing","release.key");
        using(var rsa=new RSACryptoServiceProvider()){
            rsa.PersistKeyInCsp=false;
            rsa.ImportCspBlob(ProtectedData.Unprotect(File.ReadAllBytes(key),null,DataProtectionScope.CurrentUser));
            using(var ms=new MemoryStream())
            using(var w=new BinaryWriter(ms)){
                w.Write(Encoding.ASCII.GetBytes("DXE2"));w.Write(build);
                foreach(var name in Release.Files){byte[] b=File.ReadAllBytes(Path.Combine(folder,name));w.Write(b.Length);w.Write(b);}
                w.Flush();
                w.Write(rsa.SignData(ms.ToArray(),"SHA256"));w.Flush();
                byte[] package=ms.ToArray();
                if(Release.Verify(package)!=build)throw new InvalidDataException();
                Release.Unpack(package,null);
                using(var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write))f.Write(package,0,package.Length);
                Console.WriteLine(Path.GetFileName(file)+" verified");
            }
        }
    }
}
