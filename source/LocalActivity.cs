using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace LocalQuota {
// Optional, local-only signal. No directory enumeration or transcript parsing.
// File change notifications are hints. Only a fresh, positive token_count can signal activity.
internal sealed class LocalActivity : IDisposable {
    const int Limit=256*1024, MaxFiles=32;
    static readonly byte[] Marker=Encoding.ASCII.GetBytes(",\"type\":\"event_msg\",\"payload\":{\"type\":\"token_count\",\"info\":{\"total_token_usage\":{");
    static readonly byte[] Start=Encoding.ASCII.GetBytes("{\"timestamp\":\"");
    static readonly byte[] Ordinal=Encoding.ASCII.GetBytes(",\"ordinal\":");
    static readonly byte[] Total=Encoding.ASCII.GetBytes("\"total_tokens\":");
    readonly object sync=new object();
    readonly HashSet<string> pending=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,Cursor> seen=new Dictionary<string,Cursor>(StringComparer.OrdinalIgnoreCase);
    readonly DateTime since;
    readonly string root;
    FileSystemWatcher watcher;
    volatile bool stopped,broken;
    Task<bool> work;
    long next;
    internal bool Ready { get{return !stopped&&!broken&&watcher!=null;} }
    sealed class Cursor { internal long Position,Count=-1; }
    internal static string Folder(){
        string home=Environment.GetEnvironmentVariable("CODEX_HOME");
        if(String.IsNullOrEmpty(home))home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
        return Path.Combine(home,"sessions");
    }
    internal LocalActivity(string folder){
        since=DateTime.UtcNow;
        try{
            root=Path.GetFullPath(folder).TrimEnd('\\')+"\\";
            if(!Regex.IsMatch(root,@"^[A-Za-z]:\\")||new DriveInfo(root.Substring(0,3)).DriveType!=DriveType.Fixed||
                !Directory.Exists(root)||!PlainDirectory(root))return;
            watcher=new FileSystemWatcher(root,"rollout-*.jsonl"){
                IncludeSubdirectories=true,NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.Size|NotifyFilters.FileName
            };
            watcher.Created+=Queue;watcher.Changed+=Queue;watcher.Renamed+=Queue;
            watcher.Error+=delegate(object sender,ErrorEventArgs e){if(!(e.GetException() is InternalBufferOverflowException))broken=true;};
            watcher.EnableRaisingEvents=true;
        }catch(Exception){Dispose();}
    }
    static bool PlainDirectory(string path){
        for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)
            if((d.Attributes&FileAttributes.ReparsePoint)!=0)return false;
        return true;
    }
    void Queue(object sender,FileSystemEventArgs args){
        string path=args.FullPath;
        if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase)||path.Length>512)return;
        string tail=path.Substring(root.Length);
        if(!Regex.IsMatch(tail,@"\A[0-9]{4}\\[0-9]{2}\\[0-9]{2}\\rollout-[a-zA-Z0-9_.-]+\.jsonl\z"))return;
        lock(sync)if(!stopped&&pending.Count<MaxFiles)pending.Add(path);
    }
    // Do file I/O off the UI thread. Bound work on very busy machines.
    internal bool Tick(long ms){
        if(!Ready)return false;
        bool signal=false;
        if(work!=null){
            if(!work.IsCompleted)return false;
            signal=work.Result;work=null;
        }
        if(ms<next)return signal;
        next=ms+500;
        string[] files;
        lock(sync){
            if(pending.Count==0)return signal;
            files=new string[pending.Count];pending.CopyTo(files);pending.Clear();
        }
        work=Task.Factory.StartNew(delegate{
            bool changed=false;
            foreach(string path in files){
                if(stopped)break;
                try{changed|=Read(path);}catch(IOException){}catch(UnauthorizedAccessException){}
                catch(ArgumentException){}catch(System.Security.SecurityException){}catch(NotSupportedException){}
            }
            return changed;
        },System.Threading.CancellationToken.None,TaskCreationOptions.DenyChildAttach,TaskScheduler.Default);
        return signal;
    }
    bool Read(string path){
        if(!PlainDirectory(Path.GetDirectoryName(path))||
            (File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)return false;
        Cursor c;
        if(!seen.TryGetValue(path,out c)){
            if(seen.Count>=MaxFiles)seen.Clear();
            c=new Cursor();seen.Add(path,c);
        }
        using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            long end=f.Length;
            if(end<c.Position){c.Position=0;c.Count=-1;}
            if(c.Position==end)return false;
            long start=Math.Max(c.Position,end-Limit);
            f.Position=start;
            byte[] bytes=new byte[(int)(end-start)];
            try{
                int n=0;
                while(n<bytes.Length&&!stopped){
                    int k=f.Read(bytes,n,bytes.Length-n);if(k==0)break;
                    n+=k;
                }
                bool active=false;
                int pos=0;
                if(start!=c.Position){
                    int split=Array.IndexOf(bytes,(byte)10,0,n);
                    if(split<0)return false;
                    pos=split+1;
                }
                var now=DateTime.UtcNow;
                while(pos<n&&!stopped){
                    int eol=Array.IndexOf(bytes,(byte)10,pos,n-pos);
                    if(eol<0)break; // leave a partial record for the next append
                    DateTime stamp;long total;
                    if(Count(bytes,pos,eol,out stamp,out total)&&stamp<=now.AddSeconds(1)){
                        if(stamp>=since&&stamp>=now.AddSeconds(-60)&&total>0&&total>c.Count)active=true;
                        c.Count=total;
                    }
                    pos=eol+1;
                }
                c.Position=start+pos;
                return active;
            }finally{Array.Clear(bytes,0,bytes.Length);}
        }
    }
    static bool Match(byte[] b,int p,int end,byte[] pattern){
        if(p<0||end-p<pattern.Length)return false;
        for(int i=0;i<pattern.Length;i++)if(b[p+i]!=pattern[i])return false;
        return true;
    }
    // Match the signed CLI's compact JSON envelope before decoding even the timestamp.
    // Skip all other lines as bytes. Only the timestamp and numeric counter are materialized.
    internal static bool Count(byte[] b,int pos,int end,out DateTime stamp,out long total){
        stamp=DateTime.MinValue;total=0;
        if(!Match(b,pos,end,Start))return false;
        int p=pos+Start.Length,q=p;
        while(q<end&&q-p<34&&b[q]!='"')q++;
        if(q-p<20||q>=end||b[q]!='"')return false;
        int marker=q+1;
        if(Match(b,marker,end,Ordinal)){
            int first=marker+Ordinal.Length;marker=first;
            while(marker<end&&marker-first<20&&b[marker]>='0'&&b[marker]<='9')marker++;
            if(marker==first)return false;
        }
        if(!Match(b,marker,end,Marker))return false;
        DateTimeOffset parsed;
        if(!DateTimeOffset.TryParseExact(Encoding.ASCII.GetString(b,p,q-p),"yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
            CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal,out parsed))return false;
        stamp=parsed.UtcDateTime;
        p=marker+Marker.Length;
        int max=Math.Min(end,p+512);
        for(int i=p;i<max&&b[i]!='}';i++){
            if((i==p||b[i-1]==',')&&Match(b,i,max,Total)){
                int j=i+Total.Length,first=j;
                while(j<max&&b[j]>='0'&&b[j]<='9'){
                    int digit=b[j++]-48;
                    if(total>(long.MaxValue-digit)/10)return false;
                    total=total*10+digit;
                }
                return j>first&&j<max&&(b[j]==','||b[j]=='}');
            }
        }
        return false;
    }
    public void Dispose(){
        stopped=true;
        if(watcher!=null){watcher.Dispose();watcher=null;}
        lock(sync)pending.Clear();
    }
}
}
