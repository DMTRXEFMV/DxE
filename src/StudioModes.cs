using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed partial class StudioWindow {
    ModeRule editingRule;
    void QuickPage(){
        var r=editingRule;
        B(page,"‹  К правилам",5,0,158,37,()=>{editingRule=null;Draw();});
        L(page,Games.Normal(r.Exe)+".exe   /   Нижний ряд",179,0,520,37,11);
        L(page,"Готовый набор",5,52,180,35,10,true);
        Select(QuickAction.Presets,r.Row==null?0:5,186,52,269,i=>{r.Row=QuickAction.Preset(i);Draw();});
        B(page,"Вернуть 9 плиток",471,52,233,35,()=>{r.Row=null;Draw();});
        if(r.Row==null){
            L(page,"Сейчас пульт показывает все девять обычных кнопок. Выберите набор, чтобы заменить нижние три для этой программы.",5,110,696,80,10,true);return;
        }
        for(int i=0;i<3;i++){
            int y=110+i*87;var a=r.Row[i];
            L(page,"0"+(7+i),5,y,32,34,10,true);
            Input(a.Name,42,y,292,22,v=>a.Name=v);
            Select(QuickAction.Labels,Array.IndexOf(QuickAction.Codes,a.Kind),350,y,354,j=>{
                a.Kind=QuickAction.Codes[j];if(j>=2)a.Name=QuickAction.Labels[j];Draw();
            });
            if(a.Kind=="keys")Input(a.Code??"",42,y+39,662,36,v=>a.Code=v);
            else if(a.Kind=="url")Input(a.Link??"",42,y+39,662,2048,v=>a.Link=v);
            else L(page,"Встроенное действие Windows",42,y+39,662,33,9,true);
        }
        L(page,"Сочетания — Ctrl+F, Alt+Left, Ctrl+Shift+E, F1–F12. Для ссылки укажите https://. Нажатие отменяется при смене окна. Проверьте назначения в своей программе.",5,375,695,73,9,true);
    }
    int ruleStart;
    const int RuleCount=4;
    void AddRule(string exe){
        var items=games.Rules;
        string value=Games.Normal(exe.Trim());
        int n=items.FindIndex(r=>String.Equals(Games.Normal(r.Exe.Trim()),value,StringComparison.OrdinalIgnoreCase));
        if(n<0){
            if(items.Count>=32){Say("Можно назначить до 32 программ.");return;}
            n=items.Count;items.Add(new ModeRule{Exe=value,Page="deck"});
        }
        ruleStart=n/RuleCount*RuleCount;Draw();
        Say(value+".exe   ·   Выберите вкладку и сохраните настройки");
    }
    void ActivePrograms(){
        var menu=new ContextMenuStrip();
        var names=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        int self;using(var p=Process.GetCurrentProcess())self=p.Id;
        foreach(var p in Process.GetProcesses())using(p)try{
            if(p.Id!=self&&p.MainWindowHandle!=IntPtr.Zero&&!String.IsNullOrEmpty(p.MainWindowTitle))names.Add(p.ProcessName);
        }catch{}
        foreach(string name in names){
            string captured=name;
            menu.Items.Add(name.Replace("&","&&")+".exe",null,(s,e)=>AddRule(captured));
        }
        if(menu.Items.Count==0){Say("Нет доступных окон. Выберите EXE.");menu.Dispose();return;}
        menu.Closed+=(s,e)=>BeginInvoke(new Action(menu.Dispose));menu.Show(page,new Point(Px(362),Px(139)));
    }
    void ModePage(){
        if(editingRule!=null){QuickPage();return;}
        var list=games.Rules;
        ruleStart=Math.Min(ruleStart,Math.Max(0,list.Count-1)/RuleCount*RuleCount);
        Toggle("Переключать панель по активному окну через 3 секунды",4,games.Follow,v=>games.Follow=v);
        L(page,"Игры имеют приоритет. «Без смены» меняет только кнопки пульта. Булавка удерживает вкладку.",5,48,700,41,9,true);
        L(page,"Правила для программ",5,94,320,39,12);
        B(page,"Из запущенных",362,94,184,39,ActivePrograms);
        B(page,"+  EXE",560,94,144,39,()=>{
            var file=ChooseFile("Программа|*.exe");
            if(file!=null)AddRule(Path.GetFileNameWithoutExtension(file));
        });
        L(page,"Имя процесса",5,141,325,27,9,true);
        L(page,"Вкладка",242,141,160,27,9,true);
        if(list.Count==0)L(page,"Выберите открытое приложение или укажите его EXE.",5,181,696,44,10,true);
        for(int i=ruleStart;i<Math.Min(ruleStart+RuleCount,list.Count);i++){
            int y=173+(i-ruleStart)*45;
            var row=list[i];
            Input(Games.Normal(row.Exe)+".exe",5,y,222,128,v=>row.Exe=Games.Normal(v.Trim()));
            Select(ModeRule.Titles,Array.IndexOf(ModeRule.Codes,row.Page),242,y,166,j=>row.Page=ModeRule.Codes[j]);
            B(page,row.Row==null?"Задать кнопки":"Кнопки  6 + 3",422,y,162,34,()=>{editingRule=row;Draw();},row.Row!=null);
            B(page,"Убрать",599,y,105,34,()=>{list.Remove(row);Draw();});
        }
        L(page,"До 32 правил на этом ПК",5,358,330,35,9,true);
        if(ruleStart>0)B(page,"Назад",362,358,105,33,()=>{ruleStart-=RuleCount;Draw();});
        if(list.Count>RuleCount)L(page,(1+ruleStart/RuleCount)+" / "+((list.Count+RuleCount-1)/RuleCount),484,358,85,33,9,true);
        if(list.Count>ruleStart+RuleCount)B(page,"Далее",599,358,105,33,()=>{ruleStart+=RuleCount;Draw();});
        Toggle("Точка Codex в игре и на заставке · без названий и звука",416,d.Quiet,v=>d.Quiet=v);
    }
}
