using System;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

// A navigation request is not evidence that the conversation is now open.
// Test only the active editor and the visible chat heading, never read message bodies.
partial class DeckHost {
    [DllImport("user32.dll",EntryPoint="GetForegroundWindow")]static extern IntPtr DraftForeground();
    internal static bool DraftWindow(bool locked,int windows,bool exact,bool editor,bool heading){
        return !locked&&windows==1&&exact&&editor&&heading;
    }
    static bool Destination(DeckConfig cfg,string key){
        if(!cfg.ShowTitles||Transfers.Locked||Workday.Silent||AwayDesktop.Visible)return false;
        string thread=CodexStats.LocalThread(key,cfg);
        if(String.IsNullOrEmpty(thread))return false;
        var list=CodexStats.Choices(cfg);
        var choice=list.FirstOrDefault(c=>c.Thread==thread);
        if(choice==null||String.IsNullOrWhiteSpace(choice.Title)||list.Count(c=>c.Title==choice.Title)!=1)return false;
        var h=DraftForeground();
        var window=ExistingWindow.Describe(h);
        if(window==null||window.ProcessId!=ExistingWindow.Codex||CodexWindows()!=1)return false;
        var root=AutomationElement.FromHandle(h);
        var field=AutomationElement.FocusedElement;
        if(field==null||field.Current.ProcessId!=root.Current.ProcessId||field.Current.IsOffscreen||
           field.Current.ControlType!=ControlType.Edit||!field.Current.HasKeyboardFocus||field.Current.IsPassword)return false;
        var frame=root.Current.BoundingRectangle;
        if(field.Current.BoundingRectangle.Bottom<frame.Top+frame.Height*.50)return false;
        var matches=root.FindAll(TreeScope.Descendants,new AndCondition(
            new PropertyCondition(AutomationElement.NameProperty,choice.Title),
            new PropertyCondition(AutomationElement.IsOffscreenProperty,false)));
        bool header=false;
        foreach(AutomationElement item in matches){
            var box=item.Current.BoundingRectangle;
            if(box.Left>=field.Current.BoundingRectangle.Left-240&&box.Left>frame.Left+frame.Width*.14&&box.Top>=frame.Top&&
               box.Top<frame.Top+Math.Min(120,frame.Height*.18)&&box.Width>0&&box.Height>0){
                var p=item;
                for(int n=0;n<4&&p!=null;n++,p=TreeWalker.ControlViewWalker.GetParent(p)){
                    if(p.Current.ControlType==ControlType.Button){header=true;break;}
                    if(p.Current.ControlType==ControlType.ListItem||p.Current.ControlType==ControlType.Hyperlink)break;
                }
            }
        }
        var active=AutomationElement.FocusedElement;
        return DraftWindow(Transfers.Locked||Workday.Silent||cfg!=current,CodexWindows(),h==DraftForeground(),
            active!=null&&Automation.Compare(field,active),header);
    }
    static int inspecting;
    static string Draft(string rev,string[] fields){
        if(fields.Length!=4||!Regex.IsMatch(fields[1],@"\A[a-f0-9]{12}\z")||
           !Regex.IsMatch(fields[2],@"\A[a-f0-9]{32}\z")||!Regex.IsMatch(fields[3],@"\A[a-f0-9]{32}\z"))return "invalid";
        if(Interlocked.Exchange(ref inspecting,1)!=0)return "busy";
        try{
            var cfg=current;
            if(!cfg.Tools[cfg.Active].Shots||Workday.Silent||Transfers.Locked||rev!=revision)return "locked";
            if(CodexWindows()!=1)return "multiple";
            var start=System.Diagnostics.Stopwatch.StartNew();
            var hwnd=DraftForeground();
            if(!Destination(cfg,fields[1])||start.ElapsedMilliseconds>1800)return "unverified";
            string result="stale";
            settingsContext.Send(_=>{
                if(!paused&&rev==revision&&cfg==current&&!Workday.Silent&&!Transfers.Locked&&
                   start.ElapsedMilliseconds<2000&&DraftForeground()==hwnd&&CodexWindows()==1)
                    result=Transfers.Run("shots/"+fields[2]+"/draft/"+fields[3],cfg.Tools[cfg.Active]);
            },null);
            return result;
        }catch{return "unverified";}finally{Interlocked.Exchange(ref inspecting,0);}
    }
}
