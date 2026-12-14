using System;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Linq;
class Checks {
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("OK "+name);}
    [STAThread]static void Main(string[] args){
        Application.EnableVisualStyles();
        string dir=Path.GetFullPath(args[0]);
        DeckConfig.Config=Path.Combine(dir,"test.json");
        var c=DeckConfig.Initial(0);
        c.Save();
        Check(DeckConfig.Load(1).Active==0,"work persisted");
        var t=new Tile("Тест","url"){Target="https://example.org/private"};
        Check(DeckConfig.Problem(t,true)==null,"https");
        c.Profiles[0][0]=t;
        Check(!c.PublicState("rev").Contains("private"),"paths stay on PC");
        Check(DeckConfig.Problem(new Tile("x","url"){Target="file:///C:/test"},true)!=null,"reject file scheme");
        Check(DeckConfig.Problem(new Tile("x","exe"){Target=@"C:\test.cmd"},false)!=null,"reject command scripts");
        Check(DeckConfig.Problem(new Tile("x","exe"){Target=Path.Combine(Environment.SystemDirectory,"notepad.exe")},true)==null,"installed program");
        Check(DeckConfig.Problem(new Tile("x","folder"){Target=dir},true)==null,"local folder");
        var flags=BindingFlags.Static|BindingFlags.NonPublic;
        var publish=typeof(DeckHost).GetMethod("Publish",flags);
        var rev=typeof(DeckHost).GetField("revision",flags);
        publish.Invoke(null,new object[]{c});
        string r=(string)rev.GetValue(null);
        Check(DeckHost.Resolve(r+"/0")==t&&DeckHost.Resolve(r+"/9")==null,"button references");
        c.Active=1;c.Save();publish.Invoke(null,new object[]{c});
        Check(DeckHost.Resolve(r+"/0")==null,"stale button rejected");
        Check(DeckConfig.Load(0).Active==1&&DeckConfig.Load(0).Profiles[0][0].Target==t.Target,"independent profiles");
        var game=new GameData();game.Maps.Add(new GameMap{Title="Demo",Exe="SampleGame"});
        game.Validate();Check(Games.Match(game,"samplegame")==0&&Games.Match(game,"other")==-1,"only the configured foreground name");
        Check(!Games.Press("bad/0/1"),"inactive game ignored");
        game.Maps[0].Codes[0]="F13";Check(!game.Maps[0].Valid(),"unknown key rejected");
        var f1=Path.Combine(dir,"metric1.jsonl");
        File.WriteAllText(f1,"{\"timestamp\":\"2026-12-01T10:00:00Z\",\"type\":\"event_msg\",\"payload\":{\"type\":\"token_count\",\"info\":{\"last_token_usage\":{\"total_tokens\":1000},\"model_context_window\":5000},\"rate_limits\":{\"primary\":{\"used_percent\":8,\"window_minutes\":10080}}}}\n");
        var result=CodexStats.Parse(new[]{f1});
        Check(result.Contains("\"used\":1000")&&result.Contains("\"capacity\":5000")&&result.Contains("\"second\":null"),"usage while secondary limit missing");
        Check(CodexStats.Parse(new string[0])=="null","absent data stays unknown");
        using(var ge=new GameEditor(new GameData(),g=>{})){
            ge.ShowInTaskbar=false;ge.Opacity=0;ge.Show();Application.DoEvents();
            var add=ge.Controls.OfType<Button>().Single(b=>b.Text=="Новая");add.PerformClick();
            var fields=ge.Controls.OfType<TextBox>().ToList();
            fields.Single(x=>x.MaxLength==24).Text="Демо · игра";
            fields.Single(x=>x.MaxLength==128).Text="DemoGame.exe";
            var slots=fields.Where(x=>x.MaxLength==20).OrderBy(x=>x.Top).ThenBy(x=>x.Left).ToList();
            var actions=new[]{"Карта","Инвентарь","Задания","Камера","Гараж","Меню"};
            for(int i=0;i<6;i++)slots[i].Text=actions[i];
            using(var bmp=new Bitmap(ge.Width,ge.Height)){ge.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dir,"game-editor.png"));}
        }
        var draft=DeckConfig.Initial(0);
        bool applied=false;
        using(var form=new Editor(draft,d=>{applied=true;d.Save();})){
            form.ShowInTaskbar=false;form.Opacity=0;form.Show();Application.DoEvents();
            var buttons=form.Controls.OfType<Button>().ToArray();
            var press=typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic);
            Action<Button> click=b=>press.Invoke(b,new object[]{EventArgs.Empty});
            using(var bmp=new Bitmap(form.Width,form.Height)){
                form.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dir,"editor.png"));
            }
            click(buttons.First(b=>b.Text==DeckConfig.Titles[1]));
            Check(draft.Active==1,"editor home");
            click(buttons.First(b=>b.Text.StartsWith("05")));
            form.Controls.OfType<ComboBox>().Single().SelectedIndex=2;
            var inputs=form.Controls.OfType<TextBox>().ToList();
            inputs.Single(x=>x.MaxLength==22).Text="Кино";
            inputs.Single(x=>x.MaxLength==2048).Text="https://example.org";
            click(buttons.First(b=>b.Text.StartsWith("Сохранить")));
            Check(applied&&DeckConfig.Load(0).Profiles[1][4].Name=="Кино"&&draft.Profiles[0][4].Kind=="tasks","editor save");
        }
    }
}
