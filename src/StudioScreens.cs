using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

public sealed class PanelDisplay {
    public int Shape {get;set;}
    public string[] Favorites {get;set;}
    public PanelDisplay(){Favorites=new[]{"prev","play","next"};}
    internal bool Valid(){
        return Shape>=0&&Shape<=3&&Favorites!=null&&Favorites.Length==3&&Favorites.All(DeckConfig.FavoriteKinds.Contains);
    }
    internal static PanelDisplay Current(DeckConfig cfg,string key){
        PanelDisplay x;
        if(cfg!=null&&(cfg.Displays.TryGetValue(key,out x)||cfg.Displays.TryGetValue("default",out x)))return x;
        return new PanelDisplay();
    }
    internal object Public(){
        return new{shape=Shape,favorites=Favorites.Select(x=>new{kind=x,name=DeckConfig.Names[Array.IndexOf(DeckConfig.Kinds,x)]}).ToArray()};
    }
}
internal sealed partial class StudioWindow {
    int screenIndex,screenTab;
    internal static readonly string[] ScreenSizes={"1600 × 720","1280 × 800","1920 × 1200","1024 × 768"};
    static readonly int[] viewW={1600,1280,1920,1024},viewH={720,800,1200,768};
    void ScreenPage(){
        string key=DeckHost.DisplayKey();
        var pref=PanelDisplay.Current(d,key);
        var display=new PanelDisplay{Shape=pref.Shape,Favorites=(string[])pref.Favorites.Clone()};
        L(page,key=="default"?"По умолчанию для новых устройств":"Для подключённой панели на этом ПК",5,0,410,36,11);
        Select(new[]{"Авто по пропорциям","Телефон","Планшет 16∶10","Планшет 4∶3"},display.Shape,429,0,275,i=>{display.Shape=i;d.Displays[key]=display;});
        L(page,"Избранное на планшете",5,49,694,31,10,true);
        string[] names=DeckConfig.FavoriteKinds.Select(x=>DeckConfig.Names[Array.IndexOf(DeckConfig.Kinds,x)]).ToArray();
        for(int i=0;i<3;i++){
            int n=i;
            Select(names,Array.IndexOf(DeckConfig.FavoriteKinds,display.Favorites[n]),5+i*237,85,224,j=>{display.Favorites[n]=DeckConfig.FavoriteKinds[j];d.Displays[key]=display;});
        }
        L(page,"Предпросмотр",5,144,392,39,13);
        int[] modes=Enumerable.Range(0,ModeRule.Codes.Length).Where(i=>ModeRule.Codes[i]!="keep").ToArray();
        Select(modes.Select(i=>ModeRule.Titles[i]).ToArray(),Array.IndexOf(modes,screenTab),429,144,275,i=>screenTab=modes[i]);
        for(int i=0;i<4;i++){
            int n=i;
            B(page,ScreenSizes[n],5+i*177,195,168,39,()=>{screenIndex=n;Draw();},n==screenIndex);
        }
        var sketch=new SurfacePanel{Bounds=R(5,251,318,194),BackColor=back};page.Controls.Add(sketch);
        sketch.Paint+=(s,e)=>{
            var g=e.Graphics;Quality(g);
            float ratio=(float)viewW[screenIndex]/viewH[screenIndex];
            int h=Math.Min(176,(int)(296/ratio)),w=(int)(h*ratio),x=(318-w)/2,y=(194-h)/2;
            Round(g,R(x,y,w,h),10*zoom,C("#101417"),edge,1);
            int steps=screenIndex==0?3:4;
            int cw=(w-24)/3,ch=(h-24)/steps;
            for(int r=0;r<steps;r++)for(int col=0;col<3;col++)
                Round(g,R(x+11+col*cw,y+12+r*ch,cw-4,ch-4),4*zoom,r==steps-1?Mix(C("#161b1f"),accent,.26f):C("#2a3036"),Color.Transparent,0);
        };
        L(page,"Откроется интерактивная копия в браузере ПК. Данные демонстрационные, запуск программ отключён. Внутри можно переключать вкладки.",349,259,346,107,10,true);
        B(page,"Открыть предпросмотр",350,382,354,44,()=>{
            try{
                string file=Path.Combine(Release.Root,"preview-"+screenIndex+".html");
                Directory.CreateDirectory(Release.Root);
                File.WriteAllText(file,PreviewHtml(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"panel.html")),d,display,screenIndex,screenTab),new UTF8Encoding(false));
                Process.Start(new ProcessStartInfo(file){UseShellExecute=true});
            }catch{Say("Не удалось открыть предпросмотр.");}
        },true);
    }
    internal static string PreviewHtml(string html,DeckConfig cfg,PanelDisplay pref,int size,int tabIndex){
        var js=new JavaScriptSerializer{MaxJsonLength=16000000};
        Func<string,string> image=k=>"data:image/png;base64,"+Convert.ToBase64String(Looks.Resource(k+".png"));
        var icons=new[]{"codex","vscode","chrome","files","github","telegram","notion","figma","youtube"}.Select(image).ToArray();
        var posters=Scenes.Ids.ToDictionary(n=>n.ToString(),n=>image("scene"+n));
        string fixture=Encoding.UTF8.GetString(Looks.Resource("demo.js"))
            .Replace("DEMO_PAGE",ModeRule.Codes[tabIndex]).Replace("DEMO_ICONS",js.Serialize(icons))
            .Replace("DEMO_ART",js.Serialize(posters)).Replace("DEMO_MOTION","false");
        fixture+="\nsample.deck.desk="+js.Serialize(cfg.Desk.Public(DeckConfig.Initial(0).Profiles[0]))+";sample.deck.desk.allowed=[1,2,3,4,5,6,7,8];";
        var opt=cfg.Tools[cfg.Active];
        fixture+="\nsample.deck.tools=Object.assign(sample.deck.tools,"+js.Serialize(new{ribbon=opt.Ribbon,flags=opt.Flags,swipe=opt.Swipe,volume=opt.PlayerVolume,covers=opt.Covers,size=opt.Size})+");";
        fixture+="\nsample.deck.accent="+cfg.Accent+";sample.deck.font="+cfg.Face+";sample.deck.clock="+cfg.Clock+
            ";sample.power={enabled:false,display:"+js.Serialize(pref.Public())+"};\n";
        string boot="setInterval(tick,1050);tick();";
        string inner=html.Replace("/*FONTS*/",Looks.Style()).Replace("token=location.hash.slice(1)||sessionStorage.session||'';","token='';")
            .Replace("sessionStorage.session=token;history.replaceState(null,'','/');","")
            .Replace("<head>","<head><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; font-src data:\">")
            .Replace(boot,fixture+boot);
        return "<!doctype html><html lang='ru'><meta charset='utf-8'><title>TaktDex · Предпросмотр · "+ScreenSizes[size]+
            "</title><style>body{margin:0;display:grid;place-items:center;height:100vh;background:#080b0f;overflow:hidden}iframe{position:absolute;left:50%;top:50%;border:0;transform-origin:top left}</style>"+
            "<iframe sandbox='allow-scripts' title='TaktDex' width='"+viewW[size]+"' height='"+viewH[size]+"'></iframe>"+
            "<script>const f=document.querySelector('iframe');function fit(){f.style.transform='scale('+Math.min(innerWidth/f.width,innerHeight/f.height)+') translate(-50%,-50%)'}"+
            "onresize=fit;fit();f.srcdoc=new TextDecoder().decode(Uint8Array.from(atob('"+Convert.ToBase64String(Encoding.UTF8.GetBytes(inner))+"'),v=>v.charCodeAt(0)));</script></html>";
    }
}
