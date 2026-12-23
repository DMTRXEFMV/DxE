using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class StudioWindow {
    int displayTab,screenChoice;
    static readonly int[] Percent={0,10,15,20,25,30,40,50,60,70,80,90,100};
    string PlanKey(){
        var x=d.AwayPlan;
        return DisplayPlan.PreferenceKey(x.Items[0],String.Join("|",AwayDesktop.Ordered(x).Select(AwayDesktop.MonitorId)));
    }
    void TestDisplays(){
        try{AwayDesktop.Preview(d);Say("Просмотр на 5 секунд. Движение мыши вернёт рабочий стол.");}
        catch(Exception e){Say(e.Message);}
    }
    void ChangeFilm(DisplayScene scene,int kind,bool preserve=false){
        var x=d.AwayPlan;
        if(kind==6){
            var file=ChooseFile("Фото и видео|*.png;*.jpg;*.jpeg;*.bmp;*.jfif;*.tif;*.tiff;*.gif;*.mp4;*.mov;*.m4v;*.wmv;*.webm");
            if(file==null){Draw();return;}
            if(!DisplayScene.Accept(file,false)){Say("Выберите локальный файл.");Draw();return;}
            scene.File=file;
        }
        if(kind==7)using(var chooser=new FolderBrowserDialog{Description="Папка фотографий",ShowNewFolderButton=false}){
            if(chooser.ShowDialog(this)!=DialogResult.OK){Draw();return;}
            if(!DisplayScene.Accept(chooser.SelectedPath,true)){Say("Выберите локальную папку.");Draw();return;}
            scene.Folder=chooser.SelectedPath;
        }
        scene.Kind=kind;
        int previous;
        if(!preserve&&scene==x.Items[0]&&x.Mode!=2&&x.Preferences.TryGetValue(PlanKey(),out previous)&&previous!=4)x.Mode=previous;
        ReadyFilm();Draw();
    }
    void ReadyFilm(){
        var p=d.AwayPlan;var displays=AwayDesktop.Ordered(p);
        if(displays.Length>1)p.Second=AwayDesktop.MonitorId(displays[1]);
        for(int i=0;i<displays.Length;i++)if(p.Active(i,displays.Length)){
            var x=p.Items[p.Index(i)];
            if(x.Kind==5)HorizonFilm.Prepare(p.Mode==1&&displays.Length>1);
            if(x.Kind>=1&&x.Kind<=4){
                var rate=p.Rate==1?"wide":"wide60";int id=Scenes.Ids[x.Kind-1];
                System.Threading.ThreadPool.QueueUserWorkItem(_=>Scenes.Request(id,rate));
            }
        }
    }
    string DisplayInfo(){
        if(AwayDesktop.Visible||displayTab==0)return AwayDesktop.Status;
        if(d.AwayPlan.Items[d.AwayPlan.Index(screenChoice)].Kind==5){
            var state=HorizonFilm.State(d.AwayPlan.Mode==1&&Screen.AllScreens.Length>1);
            if(!String.IsNullOrEmpty(state))return state;
        }
        return "Изменения вступят в силу после сохранения.";
    }
    void DisplaysPage(){
        var m=d.AwayPlan;
        if(m.Mode!=2)screenChoice=m.Mode==4?1:0;
        var opt=m.Items[m.Index(screenChoice)];
        B(page,"‹  Отошёл",5,0,140,38,()=>{displayTab=0;Draw();});
        string[] labels={"Экраны","Кадр","Часы"};
        for(int i=0;i<3;i++){int j=i+1;B(page,labels[i],163+124*i,0,117,38,()=>{displayTab=j;Draw();},displayTab==j);}
        B(page,"Показать 5 с",544,0,157,38,TestDisplays);
        if(displayTab==1){
            MiniMonitors();
            L(page,"Режим показа",5,199,335,27,9,true);
            L(page,m.Mode>=3?"Свободный монитор":"Шов между экранами",359,199,335,27,9,true);
            Select(DisplayPlan.Modes,m.Mode,5,229,333,j=>{m.Mode=j;screenChoice=j==4?1:0;m.Preferences[PlanKey()]=j;ReadyFilm();Draw();});
            if(m.Mode>=3)Select(new[]{"Затемнить","Часы и дата","Оставить рабочий стол"},m.Idle,359,229,342,j=>{m.Idle=j;Draw();});
            else{
                var gaps=new[]{0,10,20,30,40,60,80,100,140,200};
                Select(gaps.Select(z=>z==0?"Без компенсации":z+" пикс.").ToArray(),Array.IndexOf(gaps,m.Gap),359,229,342,j=>{m.Gap=gaps[j];Draw();}).Enabled=m.Mode==1;
            }
            L(page,m.Mode==2?"Источник · экран "+(screenChoice+1):"Источник заставки",5,276,370,27,9,true);
            Select(DisplayScene.Names,opt.Kind,5,306,414,j=>ChangeFilm(opt,j));
            if(opt.Kind==6||opt.Kind==7)B(page,opt.Kind==6?"Выбрать другой файл":"Выбрать другую папку",431,304,270,37,()=>ChangeFilm(opt,opt.Kind));
            else if(m.Mode==2)B(page,"Экран "+(screenChoice==1?"1":"2")+"  →",431,304,270,37,()=>{screenChoice=1-screenChoice;Draw();});
            else B(page,"Настроить кадр",431,304,270,37,()=>{displayTab=2;Draw();});
            string hint=opt.Kind==6?Path.GetFileName(opt.File):opt.Kind==7?opt.Folder:opt.Kind==5?"24 с · 60 кадров/с · без звука. Один раз загружается версия для выбранных экранов.":
                m.Mode==2?"Нажмите монитор, чтобы выбрать его фон.":m.Mode==1?"Общая сцена повторяет расположение дисплеев Windows.":"Выбор монитора не меняет параметры дисплеев Windows.";
            L(page,hint,5,352,695,47,9,true);
        }else if(displayTab==2){
            L(page,"Кадр  /  "+DisplayScene.Names[opt.Kind],5,52,466,33,12);
            if(m.Mode==2)B(page,"Экран "+(screenChoice+1)+"  ⇄",484,50,216,36,()=>{screenChoice=1-screenChoice;Draw();});
            FieldPair(94,"Размещение","Положение кадра");
            Select(new[]{"Заполнить","Вписать целиком","Размыть края"},opt.Fit,5,124,332,j=>{opt.Fit=j;Draw();});
            Select(Percent.Select(z=>z+"%").ToArray(),Array.IndexOf(Percent,opt.Crop),359,124,342,j=>opt.Crop=Percent[j]).Enabled=opt.Fit==0;
            FieldPair(170,"Затемнение","Ночью · с 20 до 7 часов");
            Select(Percent.Select(z=>z+"%").ToArray(),Array.IndexOf(Percent,opt.Dim),5,200,332,j=>opt.Dim=Percent[j]);
            Select(Percent.Select(z=>z+"%").ToArray(),Array.IndexOf(Percent,opt.Night),359,200,342,j=>opt.Night=Percent[j]).Enabled=m.ByTime;
            SmallSwitch("Отдельное затемнение ночью",5,248,m.ByTime,b=>m.ByTime=b);
            if(opt.Kind==7)SmallSwitch("Случайный порядок",359,248,opt.Shuffle,b=>opt.Shuffle=b);
            FieldPair(300,"Частота штатных сцен",opt.Kind==7?"Смена фото":"Эффект поверх фона");
            Select(new[]{"Авто","30 кадров/с","60 кадров/с"},m.Rate,5,330,332,j=>{m.Rate=j;ReadyFilm();}).Enabled=opt.Kind>=1&&opt.Kind<=4||opt.Effect>0;
            if(opt.Kind==7){
                int[] seconds={5,10,15,30,60,120,300};
                Select(seconds.Select(z=>z+" с").ToArray(),Array.IndexOf(seconds,opt.Interval),359,330,342,j=>opt.Interval=seconds[j]);
            }else Select(new[]{"Выключен","Дождь","Снег","Звёзды","Искры"},opt.Effect,359,330,342,j=>opt.Effect=j);
            L(page,"Затемнение меняет только заставку. Видео воспроизводятся без звука.",5,370,690,30,9,true);
        }else{
            FieldPair(64,"Показывать на экранах","Положение");
            Select(new[]{"Скрыть","На основном","На втором","На обоих"},m.Clock,5,94,332,j=>m.Clock=j);
            Select(new[]{"Сверху","По центру","Снизу"},m.Position,359,94,342,j=>m.Position=j);
            FieldPair(151,"Шрифт","Размер");
            Select(DisplayPlan.Fonts,m.Font,5,181,332,j=>m.Font=j);
            Select(new[]{"Компактный","Обычный","Крупный"},m.ClockSize,359,181,342,j=>m.ClockSize=j);
            L(page,"Цвет",5,238,335,26,9,true);
            Select(new[]{"Белый","Лайм","Ледяной","Янтарный"},m.Tint,5,268,332,j=>m.Tint=j);
            SmallSwitch("Медленно смещать часы",359,268,m.Drift,b=>m.Drift=b);
            L(page,"Вместе со временем показываем день недели и дату. Настройки часов телефона остаются прежними.",5,322,695,60,10,true);
        }
        videoStatus=L(page,"",5,409,695,39,10,true);
    }
    void FieldPair(int y,string left,string right){
        L(page,left,5,y,332,26,9,true);L(page,right,359,y,342,26,9,true);
    }
    void MiniMonitors(){
        var x=d.AwayPlan;
        var screens=AwayDesktop.Ordered(x);
        var bounds=screens.Select(v=>v.Bounds).Aggregate(Rectangle.Union);
        var preview=new SurfacePanel{Bounds=R(5,48,696,145),BackColor=nav};
        page.Controls.Add(preview);
        var pictures=new System.Collections.Generic.Dictionary<int,Image>();
        var tiles=new RectangleF[screens.Length];
        for(int i=0;i<screens.Length;i++){
            int kind=x.Items[x.Index(i)].Kind;
            string res=kind==5?(x.Mode==1&&screens.Length>1?"horizon-wide.png":"horizon.png"):
                kind>=1&&kind<=4?"scene"+Scenes.Ids[kind-1]+".png":null;
            if(res!=null&&!pictures.ContainsKey(kind))using(var stream=new MemoryStream(Looks.Resource(res)))using(var image=Image.FromStream(stream))pictures[kind]=new Bitmap(image);
        }
        preview.Disposed+=(s,e)=>{foreach(var p in pictures.Values)p.Dispose();};
        preview.Paint+=(s,e)=>{
            var g=e.Graphics;Quality(g);
            float k=Math.Min((preview.Width-zoom*18)/bounds.Width,(preview.Height-zoom*12)/bounds.Height);
            float dx=(preview.Width-bounds.Width*k)/2,dy=(preview.Height-bounds.Height*k)/2;
            for(int i=0;i<screens.Length;i++){
                var b=screens[i].Bounds;
                var r=tiles[i]=new RectangleF(dx+(b.X-bounds.X)*k+2,dy+(b.Y-bounds.Y)*k+2,b.Width*k-4,b.Height*k-4);
                if(r.Width<4||r.Height<4)continue;
                int kind=x.Items[x.Index(i)].Kind;bool active=x.Active(i,screens.Length);
                var state=g.Save();
                g.SetClip(r);
                g.FillRectangle(Brushes.Black,r);
                if(active&&pictures.ContainsKey(kind)){
                    var region=x.Mode==1?new RectangleF(dx,dy,k*bounds.Width,k*bounds.Height):r;
                    var img=pictures[kind];
                    var opt=x.Items[x.Index(i)];
                    var place=AwayDesktop.Frame(new System.Windows.Rect(region.Left,region.Top,region.Width,region.Height),img.Width,img.Height,opt.Fit==0,opt.Crop);
                    g.DrawImage(img,new RectangleF((float)place.Left,(float)place.Top,(float)place.Width,(float)place.Height));
                }
                var strip=new RectangleF(r.X,r.Bottom-28*zoom,r.Width,28*zoom);
                using(var fade=new SolidBrush(Color.FromArgb(202,11,15,21)))g.FillRectangle(fade,strip);
                using(var text=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
                    g.DrawString((i+1)+"   "+(active?DisplayScene.Names[kind]:new[]{"Тёмный фон","Часы","Рабочий стол"}[x.Idle]),FontAt(9),Brushes.White,strip,text);
                g.Restore(state);
                using(var pen=new Pen(active&&(x.Mode!=2||screenChoice==i)?accent:edge,Math.Max(1,2*zoom)))g.DrawRectangle(pen,r.X,r.Y,r.Width,r.Height);
            }
        };
        if(x.Mode==2){
            preview.Cursor=Cursors.Hand;
            preview.MouseClick+=(s,e)=>{for(int j=0;j<tiles.Length;j++)if(tiles[j].Contains(e.Location)){screenChoice=Math.Min(j,1);Draw();return;}};
        }
    }
}
