using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// Read-only thread metadata. No chat messages or database paths are used as actions.
internal static class CodexCatalog {
    internal class Entry {public string Name,Section,Filename;public bool Unread;public long Updated;}
    static readonly Regex IdPattern=new Regex(@"^rollout-\d{4}-\d\d-\d\dT\d\d-\d\d-\d\d-([a-f0-9-]{36})(?:_|$)",RegexOptions.IgnoreCase);
    internal static string FileId(string path){
        var m=IdPattern.Match(Path.GetFileNameWithoutExtension(path));
        return m.Success?m.Groups[1].Value:"";
    }
    internal static string Clean(string s){
        string v=new string((s??"").Where(c=>!Char.IsControl(c)).Take(100).ToArray()).Trim();
        return v.Length>0&&Char.IsHighSurrogate(v[v.Length-1])?v.Substring(0,v.Length-1):v;
    }
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr db);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int bytes,out IntPtr stmt,IntPtr tail);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr stmt);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_text16(IntPtr stmt,int col);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr stmt);
    static string Value(IntPtr st,int col){return Clean(Marshal.PtrToStringUni(sqlite3_column_text16(st,col)));}
    internal static Dictionary<string,Entry> Load(string folder){
        var result=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
        IntPtr db=IntPtr.Zero,st=IntPtr.Zero;
        try{
            var file=new DirectoryInfo(folder).GetFiles("state_*.sqlite").Where(f=>(f.Attributes&FileAttributes.ReparsePoint)==0).OrderByDescending(f=>f.LastWriteTimeUtc).FirstOrDefault();
            if(file==null||sqlite3_open_v2(Encoding.UTF8.GetBytes(file.FullName+"\0"),out db,1,IntPtr.Zero)!=0)return result;
            const string query="SELECT t.id,t.name,COALESCE(s.name,p.name,''),t.rollout_path FROM threads t "+
              "LEFT JOIN thread_sections s ON t.thread_section_id=s.id LEFT JOIN projects p ON t.project_id=p.id "+
              "WHERE t.archived=0 AND instr(coalesce(t.source,''),'subagent')=0";
            if(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(query+"\0"),-1,out st,IntPtr.Zero)!=0)return result;
            while(sqlite3_step(st)==100){
                string id=Value(st,0),name=Value(st,1);
                if(id.Length==36)result[id]=new Entry{Name=name.Length==0?null:name,Section=Value(st,2),Filename=Path.GetFileName(Marshal.PtrToStringUni(sqlite3_column_text16(st,3))??"")};
            }
            sqlite3_finalize(st);st=IntPtr.Zero;
            // Prefer actual activity to the filesystem timestamp of compressed journals.
            foreach(var expr in new[]{"coalesce(recency_at_ms,updated_at_ms,updated_at*1000)","updated_at_ms","updated_at*1000"}){
                if(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes("SELECT id,"+expr+" FROM threads WHERE archived=0\0"),-1,out st,IntPtr.Zero)!=0)continue;
                while(sqlite3_step(st)==100){
                    Entry entry;long ms;
                    if(result.TryGetValue(Value(st,0),out entry)&&long.TryParse(Value(st,1),out ms))entry.Updated=ms;
                }
                sqlite3_finalize(st);st=IntPtr.Zero;break;
            }
            // Keep older Codex builds working when read receipts are unavailable.
            const string unread="SELECT thread_id FROM thread_read_receipts WHERE length(first_unread_turn)>0";
            if(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(unread+"\0"),-1,out st,IntPtr.Zero)==0)
                while(sqlite3_step(st)==100){
                    Entry entry;
                    if(result.TryGetValue(Value(st,0),out entry))entry.Unread=true;
                }
        }catch(Exception){/* Optional index. Older versions can use session_index.jsonl. */}
        finally{if(st!=IntPtr.Zero)sqlite3_finalize(st);if(db!=IntPtr.Zero)sqlite3_close(db);}
        return result;
    }
}
