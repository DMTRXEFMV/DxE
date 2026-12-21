using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public sealed class ModeRule {
    public string Exe {get;set;}
    public string Page {get;set;}
    public QuickAction[] Row {get;set;}
    internal static List<ModeRule> Defaults(){
        var rules=new List<ModeRule>{new ModeRule{Exe="Codex",Page="ai"}};
        foreach(string exe in new[]{"chrome","msedge","firefox","Code","Spotify"})
            rules.Add(new ModeRule{Exe=exe,Page="keep",Row=QuickAction.Preset(exe=="Code"?2:exe=="Spotify"?3:1)});
        return rules;
    }
    internal static readonly string[] Codes={"deck","ai","tracker","analytics","game","art","keep","focus","panel","health","spaces"};
    internal static readonly string[] Titles={"Пульт","Codex","Задачи","Аналитика","Игры","Фон","Без смены","Фокус","Моя панель","Сводка телефона","Пространства"};
    internal bool Valid(){
        return !String.IsNullOrWhiteSpace(Exe)&&Exe.Length<=128&&Exe.IndexOfAny(Path.GetInvalidFileNameChars())<0
            &&Games.Normal(Exe.Trim()).Length>0&&Codes.Contains(Page)&&(Row==null||Row.Length==3&&Row.All(a=>a!=null&&a.Valid()));
    }
    internal static void Validate(List<ModeRule> list){
        if(list==null||list.Count>32||list.Any(x=>x==null||!x.Valid())||
            list.Select(x=>Games.Normal(x.Exe.Trim())).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=list.Count)
            throw new FormatException("Проверьте правила. Для каждого EXE можно выбрать один режим.");
    }
    internal static string Target(GameData data,string exe,bool playing){
        if(!data.Follow)return "";
        if(playing)return "game";
        var rule=data.Rules.FirstOrDefault(x=>String.Equals(Games.Normal(x.Exe.Trim()),exe,StringComparison.OrdinalIgnoreCase));
        return rule==null||rule.Page=="keep"?"":rule.Page;
    }
}
// Context commands are configured on Windows. The client can request one slot, never a key sequence.
public sealed class QuickAction {
    public string Name {get;set;}
    public string Code {get;set;}
    public string Link {get;set;}
    internal static readonly string[] Presets={"Обычные плитки","Браузер","VS Code","Плеер","1С · пример","Свои кнопки"};
    internal static readonly string[] Codes={"keys","url","prev","play","next","calc","calendar","downloads","files","tasks","mute","down","up"};
    internal static readonly string[] Labels={"Клавиши","Сайт","Пред. трек","Пуск / пауза","След. трек","Калькулятор","Календарь","Загрузки","Проводник","Диспетчер задач","Без звука","Тише","Громче"};
    public string Kind {get;set;}
    internal static QuickAction[] Preset(int n){
        if(n==0)return null;
        string[] names=n==1?new[]{"Назад","Вернуть вкладку","Найти"}:
            n==2?new[]{"Файлы","Поиск по проекту","Терминал"}:
            n==3?new[]{"Назад","Пуск / пауза","Далее"}:
            n==4?new[]{"Найти","Печать","Обновить"}:new[]{"Действие 1","Действие 2","Действие 3"};
        string[] keys=n==1?new[]{"Alt+Left","Ctrl+Shift+T","Ctrl+F"}:
            n==2?new[]{"Ctrl+Shift+E","Ctrl+Shift+F","Ctrl+`"}:
            n==3?new[]{"prev","play","next"}:
            n==4?new[]{"Ctrl+F","Ctrl+P","F5"}:new[]{"F1","F2","F3"};
        return Enumerable.Range(0,3).Select(i=>new QuickAction{Name=names[i],Kind=n==3?keys[i]:"keys",Code=n==3?"":keys[i],Link=""}).ToArray();
    }
    internal static byte[] Chord(string s){
        if(String.IsNullOrWhiteSpace(s)||s.Length>36)return null;
        var parts=s.ToUpperInvariant().Split('+').Select(x=>x.Trim()).ToArray();
        if(parts.Length>4)return null;
        var outKeys=new List<byte>();
        foreach(var part in parts.Take(parts.Length-1)){
            byte m=(byte)(part=="CTRL"?17:part=="SHIFT"?16:part=="ALT"?18:0);
            if(m==0||outKeys.Contains(m))return null;
            outKeys.Add(m);
        }
        var k=parts.Last();
        string[] specials={"LEFT","UP","RIGHT","DOWN","ENTER","SPACE","ESC","TAB","HOME","END","`","BACKSPACE","PGUP","PGDN"};
        int j=Array.IndexOf(specials,k);
        if(j>=0)outKeys.Add(new byte[]{37,38,39,40,13,32,27,9,36,35,192,8,33,34}[j]);
        else if(Games.Keys.Contains(k))outKeys.Add(k.Length==1?(byte)k[0]:(byte)(111+Int32.Parse(k.Substring(1))));
        else return null;
        return outKeys.ToArray();
    }
    internal bool Valid(){
        return Codes.Contains(Kind)&&!String.IsNullOrWhiteSpace(Name)&&Name.Length<=22&&!Name.Any(Char.IsControl)&&
            (Kind!="keys"||Chord(Code)!=null)&&(Kind!="url"||DeckConfig.Problem(new Tile(Name,"url"){Target=Link},false)==null);
    }
    internal object Public(){return new{name=Name,kind=Kind,hint=Kind=="keys"?Code:Kind=="url"?new Uri(Link).Host:"Система"};}
}

// The phone sees only a page name and a change ticket. Never send titles, PID or paths.
internal sealed class FocusDelay {
    long since;
    string pending,accepted;
    internal string Target="",Ticket="";
    internal void Update(string key,string target,long ticks){
        string id=key+"|"+target;
        if(pending!=id||ticks<since){since=ticks;pending=id;}
        if(accepted==id||ticks-since<TimeSpan.TicksPerSecond*3)return;
        accepted=id;Target=target;Ticket=Guid.NewGuid().ToString("N");
    }
}
