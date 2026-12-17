using System;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class StudioWindow {
    bool actionSettings;
    int actionProfile=-1;
    void ActionsPage(){
        int profile=actionProfile<0?d.Active:actionProfile;
        var map=d.Bindings[profile];
        var tiles=d.Profiles[profile];
        string[] ids=PanelBindings.Ids.Concat(tiles.Select((t,i)=>"tile"+i)).ToArray();
        string[] labels=PanelBindings.Titles.Concat(tiles.Select((t,i)=>(i+1).ToString("00")+"  ·  "+t.Name)).ToArray();
        Select(DeckConfig.Titles,profile,5,1,145,i=>{actionProfile=i;Draw();});
        L(page,PanelActions.Status(d.ShotKey),161,0,320,36,9,true);
        B(page,"Определить",490,1,119,34,()=>{
            int key=PanelActions.Hotkey();
            if(key==0){Say("Включите захват области в Lightshot.");return;}
            d.ShotKey=key;Draw();Say("Проверьте сочетание и сохраните настройки.");
        });
        B(page,"Проба",617,1,87,34,()=>{
            string r=PanelActions.Capture(d.ShotKey);
            Say(r=="shot"?"Выделение Lightshot. Esc для отмены.":r=="busy"?"Закройте выделение и отпустите клавиши.":PanelActions.Status(d.ShotKey));
        },true);
        L(page,"Мои быстрые действия  /  две кнопки в шапке",5,40,698,28,10);
        for(int i=0;i<2;i++){
            int index=i;
            Select(labels,Array.IndexOf(ids,map.Quick[i]),5+i*355,71,344,n=>{map.Quick[index]=ids[n];});
        }
        L(page,"Жест",5,112,150,29,9,true);
        L(page,"Действие",162,112,229,29,9,true);
        L(page,"Только в приложении · EXE",408,112,230,29,9,true);
        string[] gestures={"Два пальца V","Кулак","Указательный","Большой вверх"};
        for(int i=0;i<4;i++){
            int index=i,y=145+42*i;
            L(page,gestures[i],5,y,148,34,10);
            Select(labels,Array.IndexOf(ids,map.Hand[i]),162,y,235,n=>{map.Hand[index]=ids[n];});
            Input(map.OnlyIn[i],408,y,203,100,val=>map.OnlyIn[index]=val);
            B(page,"Тест",620,y,84,34,()=>{
                Say(gestures[index]+" → "+PanelBindings.Title(map.Hand[index],tiles)+(map.OnlyIn[index]==""?"":" · "+map.OnlyIn[index])+"   /   без запуска");
            });
        }
        var pins=d.Pins.Where(p=>p!=null&&CodexCatalog.FileId(p.File)!="").ToArray();
        L(page,"Мой чат",5,317,147,34,10);
        var names=pins.Select(p=>"Чат "+(Array.IndexOf(d.Pins,p)+1)+(String.IsNullOrEmpty(p.Label)?"":"   ·   "+p.Label)).ToList();
        string[] chats=pins.Select(p=>CodexCatalog.FileId(p.File)).ToArray();
        int chosen=Array.IndexOf(chats,map.Favorite);
        names.Insert(0,chosen<0&&!String.IsNullOrEmpty(map.Favorite)?"Чат, выбранный на панели":"Выберите закреплённый чат или удерживайте задачу");
        Select(names.ToArray(),chosen+1,162,317,542,n=>{
            if(n>0){map.Favorite=chats[n-1];map.Hand[2]="favorite";Draw();Say("Чат назначен на указательный палец. Сохраните изменения.");}
            else if(chosen>=0)map.Favorite=null;
        });
        Toggle("Разрешить жесты в игровых профилях",363,map.InGames,x=>map.InGames=x);
        Toggle("Все четыре жеста без ладони · удерживайте позу до срабатывания",412,!map.RequirePalm,x=>map.RequirePalm=!x);
        feedback.Text="Камера и тренировка — по значку руки на панели. Пустое поле EXE разрешает жест в любом приложении.";
    }
}
