using System;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class StudioWindow {
    bool actionSettings;
    int actionProfile=-1;
    bool showHandLog;
    int handLogPage,gestureContext;
    void HandLog(){
        var rows=PanelActions.History();
        int max=Math.Max(0,(rows.Length-1)/10);
        handLogPage=Math.Min(max,handLogPage);
        L(page,"Последние жесты   /   "+rows.Length+" из 30",5,0,355,36,12);
        B(page,"Обновить",405,0,128,34,Draw);
        B(page,"К настройкам",543,0,161,34,()=>{showHandLog=false;Draw();});
        int[] left={5,106,223,445,550,710};
        string[] labels={"Время","Жест","Действие","Отклик","Результат"};
        for(int i=0;i<5;i++)L(page,labels[i],left[i],43,left[i+1]-left[i]-5,28,9,true);
        int n=0;
        foreach(var row in rows.Skip(handLogPage*10).Take(10)){
            for(int i=0;i<5;i++)L(page,row[i],left[i],74+n*33,left[i+1]-left[i]-5,32,9);
            n++;
        }
        if(rows.Length==0)L(page,"Здесь появятся команды и отменённые жесты. Тренировка в журнал не попадает.",5,101,695,60,10,true);
        L(page,"Страница "+(handLogPage+1)+" из "+(max+1),5,416,276,34,10,true);
        if(handLogPage>0)B(page,"Новее",405,416,140,34,()=>{handLogPage--;Draw();});
        if(handLogPage<max)B(page,"Старее",555,416,149,34,()=>{handLogPage++;Draw();});
        feedback.Text=PanelActions.openedMs>0?"Команда ПК → область Lightshot   /   "+PanelActions.openedMs+" мс":"Журнал хранится в памяти до перезапуска. Отклик измеряется на телефоне.";
    }
    void ActionsPage(){
        if(showHandLog){HandLog();return;}
        int profile=actionProfile<0?d.Active:actionProfile;
        var map=d.Bindings[profile];
        var tiles=d.Profiles[profile];
        string[] ids=PanelBindings.Ids.Concat(tiles.Select((t,i)=>"tile"+i)).ToArray();
        string[] labels=PanelBindings.Titles.Concat(tiles.Select((t,i)=>(i+1).ToString("00")+"  ·  "+t.Name)).ToArray();
        Select(DeckConfig.Titles,profile,5,1,135,i=>{actionProfile=i;Draw();});
        Select(PanelBindings.ContextNames,gestureContext,149,1,152,i=>{gestureContext=i;Draw();});
        string status=PanelActions.Status(d.ShotKey);
        L(page,status.Length>21?"Проверить клавишу":status,310,0,174,36,8.5f,true);
        var layer=gestureContext==0?null:map.Layers[gestureContext-1];
        var hand=layer==null?map.Hand:layer.Hand;
        var filter=layer==null?map.OnlyIn:layer.OnlyIn;
        string[] special=gestureContext==2?PanelBindings.VideoKeys:gestureContext==3?PanelBindings.GameKeys:new string[0];
        var handIds=layer==null?ids:new[]{""}.Concat(special).Concat(ids).ToArray();
        var handLabels=layer==null?labels:new[]{"Как в Windows"}.Concat(special.Select(x=>PanelBindings.Title(x,tiles))).Concat(labels).ToArray();
        B(page,"Определить",490,1,119,34,()=>{
            int key=PanelActions.Hotkey();
            if(key==0){Say("Включите захват области в Lightshot.");return;}
            d.ShotKey=key;Draw();Say("Проверьте сочетание и сохраните настройки.");
        });
        B(page,"Проба",617,1,87,34,()=>{
            string r=PanelActions.Capture(d.ShotKey);
            Say(r=="shot"?"Выделение Lightshot. Esc для отмены.":r=="busy"?"Закройте выделение и отпустите клавиши.":PanelActions.Status(d.ShotKey));
        },true);
        L(page,"Кнопки в шапке  /  для всех приложений",5,40,481,28,10);
        B(page,"Журнал жестов",521,39,183,28,()=>{showHandLog=true;handLogPage=0;Draw();});
        for(int i=0;i<2;i++){
            int index=i;
            Select(labels,Array.IndexOf(ids,map.Quick[i]),5+i*355,71,344,n=>{map.Quick[index]=ids[n];});
        }
        L(page,"Жест",5,112,150,29,9,true);
        L(page,"Действие · "+PanelBindings.ContextNames[gestureContext],162,112,229,29,9,true);
        L(page,"Только в приложении · EXE",408,112,230,29,9,true);
        string[] gestures={"Два пальца V","Кулак","Указательный","Большой вверх"};
        for(int i=0;i<4;i++){
            int index=i,y=145+42*i;
            L(page,gestures[i],5,y,148,34,10);
            Select(handLabels,Array.IndexOf(handIds,hand[i]),162,y,235,n=>{hand[index]=handIds[n];if(layer!=null)Draw();});
            if(hand[i]=="")L(page,"Фильтр Windows",408,y,203,34,9,true);
            else Input(filter[i],408,y,203,100,val=>filter[index]=val);
            B(page,"Тест",620,y,84,34,()=>{
                Say(gestures[index]+" → "+PanelBindings.Title(map.Action(gestureContext,index),tiles)+(map.Filter(gestureContext,index)==""?"":" · "+map.Filter(gestureContext,index))+"   /   без запуска");
            });
        }
        var pins=d.Pins.Where(p=>p!=null&&CodexCatalog.FileId(p.File)!="").ToArray();
        L(page,"Мой чат",5,317,147,34,10);
        var names=pins.Select(p=>"Чат "+(Array.IndexOf(d.Pins,p)+1)+(String.IsNullOrEmpty(p.Label)?"":"   ·   "+p.Label)).ToList();
        string[] chats=pins.Select(p=>CodexCatalog.FileId(p.File)).ToArray();
        int chosen=Array.IndexOf(chats,map.Favorite);
        names.Insert(0,chosen<0&&!String.IsNullOrEmpty(map.Favorite)?"Чат, выбранный на панели":"Выберите закреплённый чат или удерживайте задачу");
        Select(names.ToArray(),chosen+1,162,317,542,n=>{
            if(n>0){map.Favorite=chats[n-1];hand[0]="favorite";Draw();Say("Чат назначен на жест V. Сохраните изменения.");}
            else if(chosen>=0)map.Favorite=null;
        });
        Toggle("Разрешить жесты в игровых профилях",363,map.InGames,x=>map.InGames=x);
        Toggle("Все четыре жеста без ладони · удерживайте позу до срабатывания",412,!map.RequirePalm,x=>map.RequirePalm=!x);
        feedback.Text="Набор выбирается сверху. Windows задаёт общие действия. Рамка и темп настраиваются на телефоне.";
    }
}
