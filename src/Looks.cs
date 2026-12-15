using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Web.Script.Serialization;
using System.Text;
using System.Text.RegularExpressions;

internal static class Looks {
    internal static readonly string[] Colors={"#a6f1d8","#c7acff","#ffb260","#d1fb62","#89caff","#ff98b2","#ececf3"};
    internal static readonly string[] Fonts={"Manrope","Exo2","RobotoCondensed","JetBrainsMono","Orbitron"};
    [DllImport("gdi32.dll")]static extern IntPtr AddFontMemResourceEx(byte[] buffer,int size,IntPtr reserved,ref uint count);
    internal static byte[] Resource(string name){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){
            if(stream==null)return null;
            using(var ms=new MemoryStream()){stream.CopyTo(ms);return ms.ToArray();}
        }
    }
    static readonly System.Drawing.Text.PrivateFontCollection faces=new System.Drawing.Text.PrivateFontCollection();
    static readonly List<GCHandle> memory=new List<GCHandle>();
    internal static Font GetFont(string name,float size,GraphicsUnit unit=GraphicsUnit.Point){
        var family=faces.Families.FirstOrDefault(x=>x.Name.StartsWith("DXE"+name,StringComparison.Ordinal));
        return family!=null?new Font(family,size,FontStyle.Regular,unit):new Font("Segoe UI",size,unit);
    }
    static string css;
    internal static string Style(){
        if(css!=null)return css;
        var sb=new StringBuilder();
        foreach(string name in Fonts){
            byte[] font=Resource(name+".ttf");if(font==null)continue;
            var handle=GCHandle.Alloc(font,GCHandleType.Pinned);
            memory.Add(handle);faces.AddMemoryFont(handle.AddrOfPinnedObject(),font.Length);
            uint n=0;AddFontMemResourceEx(font,font.Length,IntPtr.Zero,ref n);
            sb.Append("@font-face{font-family:").Append(name).Append(";src:url(data:font/ttf;base64,").Append(Convert.ToBase64String(font)).Append(") format('truetype');font-weight:500;}");
        }
        css=sb.ToString();return css;
    }
    public static bool LocalPath(string p){
        return p!=null&&p.Length>3&&Char.IsLetter(p[0])&&p[1]==':'&&p[2]=='\\'&&p.IndexOf(':',2)<0&&p.IndexOfAny(Path.GetInvalidPathChars())<0;
    }
    public static bool LocalImage(string p){return LocalPath(p)&&new[]{".png",".ico"}.Contains(Path.GetExtension(p).ToLowerInvariant());}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Info {
        public IntPtr hIcon;
        public int index;
        public uint attrs;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string type;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SHGetFileInfo(string path,uint attrs,out Info info,uint size,uint flags);
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHDefExtractIcon(string file,int index,uint flags,out IntPtr big,IntPtr small,uint size);
    [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int count,IntPtr findData,uint flags);
    }
    // Read a link without executing it or asking the shell to locate a missing target.
    // The usual SHGFI_ICON result includes the shortcut overlay, which looks like the web arrow.
    static byte[] AppIcon(string path){
        try{
            int index=0;
            if(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
                Info source;
                if(SHGetFileInfo(path,0,out source,(uint)Marshal.SizeOf(typeof(Info)),0x1000)!=IntPtr.Zero&&LocalPath(source.name)){
                    path=source.name;index=source.index;
                }else{
                    object link=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
                    try{
                        ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Load(path,0);
                        var buf=new StringBuilder(1024);
                        ((IShellLinkW)link).GetPath(buf,buf.Capacity,IntPtr.Zero,4);
                        path=Environment.ExpandEnvironmentVariables(buf.ToString());
                    }finally{Marshal.ReleaseComObject(link);}
                }
            }
            if(!LocalPath(path)||!File.Exists(path))return null;
            if(String.Equals(Path.GetFileName(path),"chrome.exe",StringComparison.OrdinalIgnoreCase))return Resource("chrome.png");
            if(String.Equals(Path.GetFileName(path),"Code.exe",StringComparison.OrdinalIgnoreCase))return Resource("vscode.png");
            IntPtr h;
            if(SHDefExtractIcon(path,index,0,out h,IntPtr.Zero,72)==0&&h!=IntPtr.Zero){
                try{using(var b=Icon.FromHandle(h).ToBitmap())return Png(b);}finally{DestroyIcon(h);}
            }
        }catch{}
        return null;
    }
    static byte[] Png(Image i){
        if(i==null||i.Width>2048||i.Height>2048)return null;
        using(var dest=new Bitmap(72,72))using(var g=Graphics.FromImage(dest))using(var m=new MemoryStream()){
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(i,new Rectangle(0,0,72,72));dest.Save(m,ImageFormat.Png);return m.ToArray();
        }
    }
    static byte[] Decode(byte[] src){
        using(var ms=new MemoryStream(src)){
            if(src.Length>=4&&src[0]==0&&src[1]==0&&src[2]==1&&src[3]==0){
                using(var ico=new Icon(ms,64,64))using(var bmp=ico.ToBitmap())return Png(bmp);
            }
            using(var b=Image.FromStream(ms,false,true))return Png(b);
        }
    }
    static string Site(string h){
        h=h.ToLowerInvariant();if(h.StartsWith("www."))h=h.Substring(4);
        switch(h){
            case "vscode.dev":return "vscode"; case "web.telegram.org":return "telegram";
            case "mail.google.com":return "gmail";case "drive.google.com":return "googledrive";
            case "github.com":return "github";case "youtube.com":return "youtube";case "twitch.tv":return "twitch";
            case "open.spotify.com":case "spotify.com":return "spotify";case "discord.com":return "discord";
            case "store.steampowered.com":return "steam";case "store.epicgames.com":return "epicgames";
            case "figma.com":return "figma";case "notion.so":case "notion.com":return "notion";
            default:return null;
        }
    }
    static string Cached(string host){return Path.Combine(Release.Root,"icons",Download.Hash(Encoding.UTF8.GetBytes(host))+".png");}
    // Explicit editor action only. No path, query, credentials, referral, redirect or third-party lookup.
    public static void DownloadIcon(string address){
        var uri=new Uri(address);
        if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.IsLoopback||uri.UserInfo!=""||uri.HostNameType!=UriHostNameType.Dns||!uri.Host.Contains("."))throw new Exception("Для загрузки значка нужен публичный сайт HTTPS.");
        var host=uri.IdnHost;
        foreach(var ip in Dns.GetHostAddresses(host)){
            byte[] n=ip.GetAddressBytes();
            if(n.Length!=4){if((n[0]&224)!=32)throw new IOException("Недоступный адрес");}
            else if(n[0]==0||n[0]==10||n[0]==127||n[0]>=224||n[0]==169&&n[1]==254||n[0]==192&&n[1]==168||n[0]==172&&n[1]>=16&&n[1]<=31||n[0]==100&&n[1]>=64&&n[1]<=127)throw new IOException("Локальный адрес");
        }
        var req=(HttpWebRequest)WebRequest.Create(new Uri(uri,"/favicon.ico"));req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=4500;
        using(var res=(HttpWebResponse)req.GetResponse())using(var stream=res.GetResponseStream())using(var buf=new MemoryStream()){
            if(res.StatusCode!=HttpStatusCode.OK)throw new IOException();
            byte[] b=new byte[8192];int count;
            while((count=stream.Read(b,0,b.Length))>0){if(buf.Length+count>512000)throw new IOException();buf.Write(b,0,count);}
            var file=Cached(host);var icon=Decode(buf.ToArray());Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllBytes(file,icon);
        }
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHParseDisplayName(string name,IntPtr context,out IntPtr item,uint attrs,out uint result);
    [DllImport("shell32.dll",EntryPoint="SHGetFileInfoW",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern IntPtr ShellImage(IntPtr item,uint attrs,out Info info,uint size,uint flags);
    static byte[] PackageIcon(string id){
        if(!RunningApps.PackageId(id))return null;
        IntPtr item=IntPtr.Zero;uint attrs;
        try{
            if(SHParseDisplayName(@"shell:AppsFolder\"+id,IntPtr.Zero,out item,0,out attrs)!=0||item==IntPtr.Zero)return null;
            Info info;
            if(ShellImage(item,0,out info,(uint)Marshal.SizeOf(typeof(Info)),0x108)==IntPtr.Zero||info.hIcon==IntPtr.Zero)return null;
            try{using(var b=Icon.FromHandle(info.hIcon).ToBitmap())return Png(b);}finally{DestroyIcon(info.hIcon);}
        }finally{if(item!=IntPtr.Zero)Marshal.FreeCoTaskMem(item);}
    }
    internal static byte[] IconBytes(Tile tile){
        try{
            string key=tile.Kind;
            var custom=tile.IconPath;
            if(LocalImage(custom)&&File.Exists(custom)&&new FileInfo(custom).Length<1000000)return Decode(File.ReadAllBytes(custom));
            if(key=="exe"||key=="folder"){
                string f=tile.Target;
                if(!LocalPath(f))return null;
                if(key=="exe"){var app=AppIcon(f);if(app!=null)return app;}
                Info i;
                if(SHGetFileInfo(f,0,out i,(uint)Marshal.SizeOf(typeof(Info)),0x100)!=IntPtr.Zero&&i.hIcon!=IntPtr.Zero){
                    try{using(var b=Icon.FromHandle(i.hIcon).ToBitmap())return Png(b);}finally{DestroyIcon(i.hIcon);}
                }
            }
            if(key=="url"){
                var uri=new Uri(tile.Target);var cached=Cached(uri.IdnHost);
                if(File.Exists(cached))return File.ReadAllBytes(cached);
                key=Site(uri.IdnHost);
            }
            if(key=="app"||key=="max")return PackageIcon(key=="app"?tile.Target:ExistingWindow.Max);
            if(key=="note")key="notepad";
            return key==null?null:Resource(key+".png");
        }catch{return null;}
    }
    internal static string Icons(DeckConfig config){
        return new JavaScriptSerializer().Serialize(config.Profiles[config.Active].Select(t=>{
            var b=IconBytes(t);return b==null?null:"data:image/png;base64,"+Convert.ToBase64String(b);
        }).ToArray());
    }
    public static Image Thumb(string key){
        var b=Resource(key+".png");if(b==null)return null;
        using(var ms=new MemoryStream(b))using(var img=Image.FromStream(ms))return new Bitmap(img);
    }
    public static Image Picture(Tile t){
        byte[] raw=IconBytes(t);if(raw==null)return null;
        using(var ms=new MemoryStream(raw))using(var b=Image.FromStream(ms))return new Bitmap(b);
    }
    public static bool StreamVideo(string path,string range,Stream output){
        if(path==null||!File.Exists(path))return false;
        using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
            long start=0,end=f.Length-1;
            var m=Regex.Match(range??"",@"^bytes=(\d+)-(\d*)$");
            if(m.Success){
                if(!Int64.TryParse(m.Groups[1].Value,out start)||start>end)return false;
                long last;if(Int64.TryParse(m.Groups[2].Value,out last))end=Math.Min(last,end);
                if(end<start)return false;
            }
            long left=end-start+1;
            string type=Path.GetExtension(path).ToLowerInvariant()==".mp4"?"video/mp4":"video/webm";
            var hdr=Encoding.ASCII.GetBytes("HTTP/1.1 "+(m.Success?"206 Partial Content":"200 OK")+"\r\nContent-Type: "+type+"\r\nAccept-Ranges: bytes\r\nContent-Length: "+left+(m.Success?"\r\nContent-Range: bytes "+start+"-"+end+"/"+f.Length:"")+"\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
            output.Write(hdr,0,hdr.Length);f.Position=start;
            var b=new byte[65536];int n;
            while(left>0&&(n=f.Read(b,0,(int)Math.Min(b.Length,left)))>0){output.Write(b,0,n);left-=n;}
            return true;
        }
    }
}
