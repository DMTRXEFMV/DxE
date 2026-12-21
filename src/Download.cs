using System;
using System.IO;
using System.Net;
using System.Diagnostics;
using System.Security.Cryptography;

internal static class Download {
    internal const string Latest="https://github.com/DMTRXEFMV/TaktDex/releases/latest/download/DxE.deck";
    internal const string Sdk="https://dl.google.com/android/repository/platform-tools_r37.0.4-win.zip";
    internal static string Hash(byte[] value){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(value)).Replace("-","");
    }
    internal static bool Allowed(Uri uri,bool google){
        if(!uri.IsAbsoluteUri||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!="")return false;
        string host=uri.IdnHost.ToLowerInvariant();
        if(google)return host=="dl.google.com"||host.EndsWith(".gvt1.com",StringComparison.Ordinal);
        return host=="github.com"||host=="release-assets.githubusercontent.com"||host=="objects.githubusercontent.com";
    }
    internal static byte[] Fetch(bool google){return Fetch(google,null);}
    internal static byte[] Fetch(bool google,Action<string> trace){return Read(google?Sdk:Latest,google,trace);}
    internal static byte[] Scene(string url){return Read(url,false,null);}
    static byte[] Read(string url,bool google,Action<string> trace){
        ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
        Uri uri=new Uri(url);
        var clock=Stopwatch.StartNew();
        for(int i=0;i<6;i++){
            if(!Allowed(uri,google))throw new InvalidDataException("Недопустимый адрес загрузки");
            var req=(HttpWebRequest)WebRequest.Create(uri);
            req.AllowAutoRedirect=false;
            req.Timeout=20000; req.ReadWriteTimeout=20000; req.UserAgent="DxE-Updater/2.1";
            req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            // Only record the allow-listed host. Redirect query strings contain temporary credentials.
            if(trace!=null)trace("GET "+uri.IdnHost);
            using(var res=(HttpWebResponse)req.GetResponse()){
                int code=(int)res.StatusCode;
                if(trace!=null)trace("HTTP "+code+" after "+clock.ElapsedMilliseconds+"ms");
                if(code==301||code==302||code==303||code==307||code==308){
                    uri=new Uri(uri,res.Headers["Location"]);continue;
                }
                if(code!=200||res.ContentLength>Release.Limit)throw new InvalidDataException("Ответ сервера");
                using(var stream=res.GetResponseStream())
                using(var output=new MemoryStream()){
                    byte[] buf=new byte[32768];int n;
                    while((n=stream.Read(buf,0,buf.Length))>0){
                        if(output.Length+n>Release.Limit)throw new InvalidDataException("Размер пакета");
                        if(clock.Elapsed.TotalSeconds>120)throw new TimeoutException();
                        output.Write(buf,0,n);
                    }
                    if(res.ContentLength>=0&&res.ContentLength!=output.Length)throw new EndOfStreamException();
                    if(trace!=null)trace("Received "+output.Length+" bytes in "+clock.ElapsedMilliseconds+"ms");
                    return output.ToArray();
                }
            }
        }
        throw new InvalidDataException("Слишком много перенаправлений");
    }
}
