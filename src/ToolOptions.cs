using System;
using System.Linq;
using System.Collections.Generic;

public sealed class Phrase {
    public string Label {get;set;}
    public string Group {get;set;}
    public string Body {get;set;}
    public Phrase(){}
    internal Phrase(string name,string group,string body){Label=name;Group=group;Body=body;}
}

public sealed class ToolOptions {
    internal static readonly string[] Actions={"mic","sound","capture","shots","clips","alarms","timer","recent","templates","queue","previous","players","calc","downloads","calendar","lock"};
    internal static readonly string[] Names={"Микрофон","Звук","Скриншот","Снимки","Буфер","Уведомления","Таймер","Окна","Шаблоны","Следующая","Назад в чат","Плеер","Калькулятор","Загрузки","Календарь","Блокировка ПК"};
    internal static readonly string[] Lights={"Микрофон","Звук","Новые","Вопросы","Музыка","Камера","Нагрев"};
    public string[] Ribbon {get;set;}
    public bool[] Flags {get;set;}
    public bool Swipe {get;set;}
    public bool History {get;set;}
    public bool Shots {get;set;}
    // Local, per-profile consent. Neither the USB identifier nor its tag is sent to WebView.
    public string TextPanel {get;set;}
    public string KeyboardPanel {get;set;}
    internal static string PanelTag(string id){
        return String.IsNullOrEmpty(id)?"":Download.Hash(System.Text.Encoding.UTF8.GetBytes("TaktDex panel\n"+id));
    }
    internal static bool Matches(string saved,string tag){return !String.IsNullOrEmpty(tag)&&saved==tag;}
    public bool Covers {get;set;}
    public bool PlayerVolume {get;set;}
    public int Size {get;set;}
    public string Input {get;set;}
    public List<Phrase> Phrases {get;set;}
    public ToolOptions(){
        Swipe=Covers=PlayerVolume=true;Input="";Flags=Enumerable.Repeat(true,Lights.Length).ToArray();
        Ribbon=Actions.Take(8).ToArray();
        Phrases=new List<Phrase>{
            new Phrase("Продолжить","Задача","Продолжи работу."),
            new Phrase("Согласовать","Задача","Согласовано! Приступай к реализации."),
            new Phrase("Проверить","Задача","Проверь результат и исправь найденные ошибки."),
            new Phrase("Только план","Задача","Продумай план. Пока не разрабатывай."),
            new Phrase("Документация","Выпуск","Обнови документацию, GitHub и roadmap."),
            new Phrase("Итоги","Выпуск","Подведи итоги и предложи дальнейшие действия.")
        };
    }
    internal void Validate(){
        if(Ribbon==null||Ribbon.Length<1||Ribbon.Length>12||Ribbon.Distinct().Count()!=Ribbon.Length||Ribbon.Except(Actions).Any())
            throw new FormatException("Выберите от 1 до 12 разных кнопок шторки.");
        foreach(string tag in new[]{TextPanel,KeyboardPanel})
            if(!String.IsNullOrEmpty(tag)&&(tag.Length!=64||!tag.All(Uri.IsHexDigit)))throw new FormatException("Заново выберите устройство для обмена.");
        if(Flags==null||Flags.Length!=Lights.Length||Size<0||Size>2||Input==null||Input.Length>512)
            throw new FormatException("Проверьте параметры панели.");
        if(Phrases==null||Phrases.Count>20||Phrases.Any(p=>p==null||String.IsNullOrWhiteSpace(p.Label)||p.Label.Length>32||
            String.IsNullOrWhiteSpace(p.Group)||p.Group.Length>24||String.IsNullOrWhiteSpace(p.Body)||p.Body.Length>2000))
            throw new FormatException("Укажите группу, подпись и текст каждого шаблона.");
    }
    internal object Public(){
        return new{ribbon=Ribbon,flags=Flags,swipe=Swipe,history=History,shots=Shots,covers=Covers,volume=PlayerVolume,size=Size,
            phrases=Phrases.Select(p=>new{label=p.Label,group=p.Group}).ToArray()};
    }
}
