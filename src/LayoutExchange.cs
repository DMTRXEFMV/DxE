using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Web.Script.Serialization;

// A portable file contains view options and optional *references* to launchers.
// Never create launch commands from a foreign file. Resolve only already configured local items.
public sealed class LayoutExchange {
    public int Format {get;set;}
    public string[] Blocks {get;set;}
    public bool Reverse {get;set;}
    public int Minutes {get;set;}
    public bool Silence {get;set;}
    public int Accent {get;set;}
    public int Font {get;set;}
    public int Clock {get;set;}
    public string[] Links {get;set;}
    internal static readonly string[] Names={"Телефон · Работа","Планшет · Обзор","Разработка","Фокус","Мультимедиа","Игровая"};
    internal static readonly string[][] Templates={
        DeskLayout.Order,"device limits timer tasks apps".Split(),"clock context limits tasks shots".Split(),
        "clock timer mic focus inbox".Split(),"clock device mic player apps".Split(),"clock device player apps timer".Split()
    };
    static string Reference(Tile t){
        if(t==null||t.Kind=="off"||t.Kind=="workflow")return "";
        return t.Kind+"|"+(t.Target??"");
    }
    internal static LayoutExchange Create(DeckConfig cfg,bool include){
        var x=cfg.Desk;
        return new LayoutExchange{Format=1,Blocks=x.Blocks.ToArray(),Reverse=x.Reverse,Minutes=x.Minutes,Silence=x.Silence,
            Accent=cfg.Accent,Font=cfg.Face,Clock=cfg.Clock,Links=include?cfg.Profiles[cfg.Active].Select(Reference).ToArray():null};
    }
    internal string Summary(){
        return String.Join("  ·  ",Blocks.Select(k=>DeskLayout.Names[Array.IndexOf(DeskLayout.Kinds,k)]))+
            Environment.NewLine+"Акцент, шрифты, фокус "+Minutes+" мин.  "+(Links==null?"Без путей и адресов.":"Ссылки на кнопки пульта");
    }
    internal static LayoutExchange Parse(string raw){
        if(String.IsNullOrEmpty(raw)||raw.Length>32768)throw new FormatException();
        var file=new JavaScriptSerializer{MaxJsonLength=32768,RecursionLimit=6}.Deserialize<LayoutExchange>(raw);
        if(file==null||file.Format!=1||file.Accent<0||file.Accent>6||file.Font<0||file.Font>3||file.Clock<0||file.Clock>4||
           file.Links!=null&&(file.Links.Length!=9||file.Links.Any(x=>x==null||x.Length>2400||x.Any(char.IsControl))))throw new FormatException();
        new DeskLayout{Blocks=file.Blocks,Minutes=file.Minutes}.Validate();
        return file;
    }
    internal bool Reorder(DeckConfig cfg,bool apply){
        if(Links==null)return false;
        var list=cfg.Profiles[cfg.Active].ToList();var mapped=new Tile[9];
        for(int i=0;i<mapped.Length;i++){
            int index=list.FindIndex(t=>Reference(t)==Links[i]);
            if(index<0)return false;
            mapped[i]=list[index];list.RemoveAt(index);
        }
        if(apply)cfg.Profiles[cfg.Active]=mapped;
        return true;
    }
    internal void Apply(DeckConfig cfg){
        cfg.Desk.Blocks=Blocks.ToArray();cfg.Desk.Reverse=Reverse;cfg.Desk.Minutes=Minutes;cfg.Desk.Silence=Silence;
        cfg.Accent=Accent;cfg.Face=Font;cfg.Clock=Clock;
    }
    internal string Json(){return new JavaScriptSerializer().Serialize(this);}
}

internal sealed partial class StudioWindow {
    bool exchange,withPaths;
    LayoutExchange imported;
    void ExchangePage(){
        B(page,"‹  Конструктор",5,0,180,35,()=>{exchange=false;Draw();});
        L(page,"Шаблоны и перенос   /   "+DeckConfig.Titles[d.Active],207,0,493,36,12);
        for(int i=0;i<LayoutExchange.Names.Length;i++){
            int k=i;
            B(page,LayoutExchange.Names[i],5+(i%3)*235,51+(i/3)*48,227,40,()=>{
                d.Desk.Blocks=LayoutExchange.Templates[k].ToArray();d.Desk.Reverse=false;imported=null;Draw();
            },d.Desk.Blocks.SequenceEqual(LayoutExchange.Templates[i]));
        }
        var file=imported??LayoutExchange.Create(d,withPaths);
        L(page,imported==null?"В файл попадут":"Предпросмотр импорта",5,153,385,38,12);
        L(page,file.Summary(),5,195,696,61,10,true);
        if(imported==null)SmallSwitch("Включить пути и URL кнопок",5,263,withPaths,v=>{withPaths=v;Draw();});
        else B(page,"Отменить импорт",5,263,288,36,()=>{imported=null;Draw();});
        if(file.Links!=null){
            B(page,"Просмотреть все адреса",375,263,325,36,()=>MessageBox.Show(this,String.Join(Environment.NewLine,file.Links.Select((x,i)=>(i+1)+"   "+(x==""?"—":x))),"Привязки пульта"));
        }
        string message=file.Links==null?"Программы, личные пути, чаты, снимки и буфер в файл не входят.":
            imported==null?"Внимание! В файле могут быть личные адреса. Проверьте их перед передачей.":
            "Привязки не запускаются. Совпадающие кнопки можно переставить вручную.";
        L(page,message,5,312,689,58,10,true);
        if(imported!=null)B(page,"Применить к профилю",5,392,340,43,()=>{
            imported.Apply(d);
            if(imported.Reorder(d,false)&&MessageBox.Show(this,"Все кнопки уже есть на этом ПК. Переставить их?","Порядок пульта",MessageBoxButtons.YesNo)==DialogResult.Yes)imported.Reorder(d,true);
            imported=null;exchange=false;Draw();Say("Проверьте результат и нажмите «Сохранить».");
        },true);
        else B(page,"Экспорт в файл",5,392,340,43,()=>{
            try{
                if(withPaths&&MessageBox.Show(this,"Добавить пути и URL из списка в файл?","Личные данные",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                using(var dlg=new SaveFileDialog{FileName="TaktDex-layout.json",Filter="Раскладка TaktDex|*.json"}){
                    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                    var text=file.Json();LayoutExchange.Parse(text);File.WriteAllText(dlg.FileName,text,new UTF8Encoding(false));
                    Say("Раскладка сохранена в файле.");
                }
            }catch{Say("Не удалось сохранить файл.");}
        },true);
        B(page,"Выбрать файл для импорта",357,392,343,43,()=>{
            try{using(var dlg=new OpenFileDialog{Filter="Раскладка TaktDex|*.json"}){
                if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                if(new FileInfo(dlg.FileName).Length>32768)throw new IOException();
                imported=LayoutExchange.Parse(File.ReadAllText(dlg.FileName));Draw();
            }}catch{Say("Проверьте формат раскладки. Настройки не изменены.");}
        });
    }
}
