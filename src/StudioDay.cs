using System;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class StudioWindow {
    int ruleProfile=-1;
    bool dayOptions;
    void DayPage(){
        if(ruleProfile<0)ruleProfile=d.Active;
        var day=d.Days[ruleProfile];
        Select(DeckConfig.Titles,ruleProfile,5,0,222,i=>{ruleProfile=i;Draw();});
        B(page,dayOptions?"Правила":"Условия и данные",482,0,222,36,()=>{dayOptions=!dayOptions;Draw();});
        if(dayOptions){
            L(page,"Порог недельного остатка",5,56,334,36,10);
            int[] levels={1,5,10,15,20,25,30,40,50};
            Select(levels.Select(x=>x+" %").ToArray(),Array.IndexOf(levels,day.Low),369,56,335,i=>day.Low=levels[i]);
            L(page,"Начало ночной яркости",5,105,334,36,10);
            Select(Enumerable.Range(18,6).Select(x=>x+":00").ToArray(),day.Night-18,369,105,335,i=>day.Night=i+18);
            L(page,"Яркость задаётся в «Устройстве» для режима «Монитор». Утренний переход в 07:00. Задержку и фон «Отошёл» настройте на телефоне.",5,148,699,63,9.5f,true);
            Toggle("Собирать статистику на этом ПК за 30 дней",227,d.Collect,x=>d.Collect=x);
            L(page,"Счётчики хранятся на ПК без имён чатов, текста, кадров и путей. Переключатель действует для обоих профилей. Журнал задач доступен только до выхода из TaktDex.",5,279,699,70,9.5f,true);
            B(page,"Очистить статистику",5,367,270,39,()=>{
                if(MessageBox.Show(this,"Удалить сводки за 30 дней и журнал событий TaktDex на этом ПК? Сами чаты и напоминания сохранятся.","TaktDex",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                try{DailyStats.Clear();Workday.Reset();Say("Сводки и события очищены.");}
                catch{Say("Не удалось удалить файл статистики.");}
            });
            L(page,"Сбор можно выключить и сохранить настройки.",292,364,412,45,9,true);
            return;
        }
        L(page,"Событие",5,47,181,28,9,true);L(page,"Действие",191,47,200,28,9,true);
        L(page,"Задержка",410,47,105,28,9,true);L(page,"Условие",528,47,176,28,9,true);
        string[] labels={"Выключено","Задачи","Codex","Пульт","Игры","Фон","Аналитика","Ждут меня","Подсветка","Сигнал","Мини-плеер","Сводка"};
        for(int i=0;i<DayRules.Names.Length;i++){
            int n=i,y=78+45*i;
            L(page,DayRules.Names[i],5,y,180,35,10);
            var ids=Enumerable.Range(0,labels.Length).Where(x=>x<10||x==10&&n==4||x==11&&n==5).ToArray();
            Select(ids.Select(x=>labels[x]).ToArray(),Array.IndexOf(ids,Array.IndexOf(DayRules.Actions,day.Do[i])),191,y,205,j=>day.Do[n]=DayRules.Actions[ids[j]]);
            Select(new[]{"Сразу","3 с","10 с","30 с","1 мин"},Array.IndexOf(DayRules.Wait,day.Delay[i]),410,y,104,j=>day.Delay[n]=DayRules.Wait[j]);
            Select(new[]{"Всегда","Вне игры","Рабочий день"},day.If[i],528,y,176,j=>day.If[n]=j);
        }
        L(page,"Закреплённая вкладка остаётся на экране. Касание отменяет отложенный переход. Правила по имени программы настраиваются в «Режимах».",5,401,696,53,9,true);
    }
}
