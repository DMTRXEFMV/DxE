using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// DXE2 | build (little endian) | six length-prefixed payloads | RSA-3072 signature.
// Fixed file list: no archive paths or scripts. Verify the complete payload before parsing.
internal static class Release {
    // Keep public packages separate from the legacy synced-folder format.
    internal static readonly string[] PublicFiles={"DeckApp.exe","panel.html","DxE.apk"};
    internal const string PublicMagic="DXG1";
    internal static readonly string[] Files={"DeckApp.exe","panel.html","adb.exe","AdbWinApi.dll","AdbWinUsbApi.dll","NOTICE.txt"};
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DxE");
    internal static readonly string Cache=Path.Combine(Root,"packages");
    internal const int SignatureBytes=384,Limit=32*1024*1024;
    internal static string Name(int build){return "DxE-"+build.ToString("D8")+".deck";}
    internal static byte[] Read(string file){
        using(var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
            if(stream.Length>Limit||stream.Length<=SignatureBytes+8)throw new InvalidDataException("Размер пакета");
            var bytes=new BinaryReader(stream).ReadBytes((int)stream.Length);
            if(bytes.Length!=stream.Length)throw new EndOfStreamException();return bytes;
        }
    }
    internal static int Verify(byte[] b,string magic="DXE2"){
        if(b.Length<=SignatureBytes+8||b.Length>Limit||Encoding.ASCII.GetString(b,0,4)!=magic)throw new InvalidDataException("Формат пакета");
        using(var rsa=new RSACryptoServiceProvider()){
            rsa.PersistKeyInCsp=false;rsa.ImportCspBlob(Convert.FromBase64String(ReleaseKey.Blob));
            var sig=new byte[SignatureBytes];Buffer.BlockCopy(b,b.Length-sig.Length,sig,0,sig.Length);
            if(!rsa.VerifyHash(SHA256.Create().ComputeHash(b,0,b.Length-sig.Length),CryptoConfig.MapNameToOID("SHA256"),sig))throw new CryptographicException("Подпись не совпадает");
        }
        int v=BitConverter.ToInt32(b,4);
        if(v<1||v>99999999)throw new InvalidDataException("Номер сборки");return v;
    }
    internal static void Unpack(byte[] b,string dest,string magic="DXE2"){
        Verify(b,magic);
        using(var ms=new MemoryStream(b,0,b.Length-SignatureBytes,false))
        using(var br=new BinaryReader(ms)){
            ms.Position=8;
            foreach(string file in magic==PublicMagic?PublicFiles:Files){
                int len=br.ReadInt32();
                if(len<1||len>ms.Length-ms.Position)throw new InvalidDataException("Размер файла");
                var buf=br.ReadBytes(len);
                if(dest!=null)File.WriteAllBytes(Path.Combine(dest,file),buf);
            }
            if(ms.Position!=ms.Length)throw new InvalidDataException("Состав пакета");
        }
    }
    internal static IEnumerable<int> Versions(string dir){
        if(String.IsNullOrEmpty(dir)||!Directory.Exists(dir))return new int[0];
        return Directory.GetFiles(dir,"DxE-*.deck").Select(f=>Path.GetFileName(f))
        .Where(f=>Regex.IsMatch(f,@"^DxE-[0-9]{8}\.deck$")).Select(f=>int.Parse(f.Substring(4,8))).OrderByDescending(i=>i);
    }
    internal static int Pull(string dir,string cache,int current){
        Directory.CreateDirectory(cache);
        foreach(int version in Versions(dir).Where(n=>n>current)){
            string file=Path.Combine(cache,Name(version));
            if(File.Exists(file+".failed"))continue;
            var bytes=Read(Path.Combine(dir,Name(version)));
            if(Verify(bytes)!=version)throw new InvalidDataException("Неверная версия");
            Unpack(bytes,null);
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllBytes(temp,bytes);
            if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
            return version;
        }
        return current;
    }
    internal static int Cached(string cache,string magic="DXE2"){
        foreach(var v in Versions(cache)){
            var file=Path.Combine(cache,Name(v));
            if(File.Exists(file+".failed"))continue;
            try{
                var b=Read(file);
                if(Verify(b,magic)==v){if(magic==PublicMagic)Unpack(b,null,magic);return v;}
            }catch{}
        }
        return 0;
    }
    internal static string Prepare(string cache,int version,string root,string magic="DXE2"){
        string dest=Path.Combine(root,"build-"+version);
        Directory.CreateDirectory(dest);
        byte[] b=Read(Path.Combine(cache,Name(version)));
        if(Verify(b,magic)!=version)throw new InvalidDataException();
        Unpack(b,dest,magic);return dest;
    }
}
