using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace LocalQuota {
internal sealed class UsageWeek {
    internal DateTime FirstDay;
    internal long[,] Tokens=new long[7,24];
    internal int[,] Tasks=new int[7,24];
    internal bool Partial;
}

// One reader per monitor. No persisted index, transcript deserialization or network I/O.
internal sealed class UsageReader {
    const int Prefix=1024;
    struct Hour { internal long Tokens; internal int Tasks; }
    sealed class Cursor {
        internal DateTime Created,Written,Retry=DateTime.MaxValue;
        internal long Position,Length,Previous=-1;
        internal bool Partial;
        internal Dictionary<DateTime,Hour> Hours=new Dictionary<DateTime,Hour>();
        internal Cursor Copy(){
            var copy=(Cursor)MemberwiseClone();
            copy.Hours=new Dictionary<DateTime,Hour>(Hours);
            return copy;
        }
    }
    readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
    readonly Dictionary<string,Cursor> cache=new Dictionary<string,Cursor>(StringComparer.OrdinalIgnoreCase);
    readonly byte[] buffer=new byte[128*1024],head=new byte[Prefix];
    DateTime last;
    TimeZoneInfo zone;
    DateTime now,first;
    internal UsageWeek Read(string folder,DateTime localNow){
        return Read(folder,localNow,CancellationToken.None);
    }
    internal UsageWeek Read(string folder,DateTime localNow,CancellationToken cancel){
        gate.Wait(cancel);
        try{
            var local=TimeZoneInfo.Local;
            if(localNow.Kind==DateTimeKind.Utc)localNow=localNow.ToLocalTime();
            now=localNow.ToUniversalTime();
            DateTime priorFirst=first;
            first=localNow.Date.AddDays(-6);
            var week=new UsageWeek{FirstDay=first};
            if(zone==null||zone.Id!=local.Id||!zone.HasSameRules(local)||now<last)cache.Clear();
            if(first>priorFirst)foreach(var cursor in cache.Values){
                cancel.ThrowIfCancellationRequested();
                foreach(var hour in new List<DateTime>(cursor.Hours.Keys))
                    if(hour<first)cursor.Hours.Remove(hour);
            }
            zone=local;last=now;
            var present=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try{
                if(String.IsNullOrWhiteSpace(folder))throw new IOException();
                var root=new DirectoryInfo(folder);
                string drive=root.Root.FullName;
                if(drive.Length!=3||drive[1]!=':'||new DriveInfo(drive).DriveType!=DriveType.Fixed)
                    throw new IOException();
                for(var d=root;d!=null;d=d.Parent)
                    if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException();
                Visit(root,0,first.ToUniversalTime(),week,present,cancel);
            }catch(Exception e){
                if(!FileError(e))throw;
                week.Partial=true;
            }
            foreach(string path in new List<string>(cache.Keys))if(!present.Contains(path))cache.Remove(path);
            return week;
        }finally{
            Array.Clear(buffer,0,buffer.Length);Array.Clear(head,0,head.Length);
            gate.Release();
        }
    }
    static bool FileError(Exception e){
        return e is IOException||e is UnauthorizedAccessException||e is ArgumentException||
               e is System.Security.SecurityException||e is NotSupportedException;
    }
    static bool Digits(string s,int n){
        if(s.Length!=n)return false;
        foreach(char c in s)if(c<'0'||c>'9')return false;
        return true;
    }
    // A long-lived session may still be appending to an old YYYY/MM/DD directory.
    void Visit(DirectoryInfo dir,int depth,DateTime from,UsageWeek week,HashSet<string> present,CancellationToken cancel){
        try{
            cancel.ThrowIfCancellationRequested();
            if(depth<3){
                foreach(var child in dir.EnumerateDirectories()){
                    cancel.ThrowIfCancellationRequested();
                    if(!Digits(child.Name,depth==0?4:2))continue;
                    if((child.Attributes&FileAttributes.ReparsePoint)!=0){week.Partial=true;continue;}
                    Visit(child,depth+1,from,week,present,cancel);
                }
                return;
            }
            foreach(var file in dir.EnumerateFiles("rollout-*.jsonl")){
                cancel.ThrowIfCancellationRequested();
                try{
                    if(!file.Name.EndsWith(".jsonl",StringComparison.OrdinalIgnoreCase)||file.LastWriteTimeUtc<from)continue;
                    if((file.Attributes&FileAttributes.ReparsePoint)!=0){week.Partial=true;continue;}
                    if(!present.Add(file.FullName))continue;
                    ReadFile(file,week,cancel);
                }catch(Exception e){
                    if(!FileError(e))throw;
                    week.Partial=true;
                }
            }
        }catch(Exception e){
            if(!FileError(e))throw;
            week.Partial=true;
        }
    }
    void ReadFile(FileInfo file,UsageWeek week,CancellationToken cancel){
        Cursor state;
        long length=file.Length;
        if(!cache.TryGetValue(file.FullName,out state)||state.Created!=file.CreationTimeUtc||
           length<state.Length||(length==state.Length&&file.LastWriteTimeUtc!=state.Written)||now>=state.Retry)
            state=new Cursor{Created=file.CreationTimeUtc};
        if(length>state.Length){
            // Commit a cursor only after the snapshot has been read successfully.
            state=state.Copy();
            using(var f=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,
                  FileShare.ReadWrite|FileShare.Delete,4096,FileOptions.SequentialScan)){
                f.Position=state.Position;
                int carry=0;
                while(f.Position<length){
                    cancel.ThrowIfCancellationRequested();
                    int count=f.Read(buffer,0,(int)Math.Min(buffer.Length,length-f.Position));
                    if(count==0)throw new EndOfStreamException();
                    int p=0;
                    while(p<count){
                        int e=Array.IndexOf(buffer,(byte)10,p,count-p);
                        if(carry>0||e<0){
                            int n=Math.Min(Prefix-carry,(e<0?count:e)-p);
                            if(n>0)Buffer.BlockCopy(buffer,p,head,carry,n);
                            carry+=n;
                            if(e<0)break;
                            Event(head,0,carry,state);
                            carry=0;
                        }else Event(buffer,p,Math.Min(e,p+Prefix),state);
                        p=e+1;
                        state.Position=f.Position-count+p;
                    }
                }
            }
            state.Length=length;state.Written=file.LastWriteTimeUtc;
            cache[file.FullName]=state;
        }else if(length==0)cache.Remove(file.FullName);
        week.Partial|=state.Partial||state.Position<length;
        foreach(var item in state.Hours){
            int day=(item.Key.Date-first).Days,hour=item.Key.Hour;
            if(day<0||day>6)continue;
            week.Tokens[day,hour]=Add(week.Tokens[day,hour],item.Value.Tokens,long.MaxValue,ref week.Partial);
            week.Tasks[day,hour]=(int)Add(week.Tasks[day,hour],item.Value.Tasks,int.MaxValue,ref week.Partial);
        }
    }
    static long Add(long a,long b,long max,ref bool partial){
        if(a<=max-b)return a+b;
        partial=true;return max;
    }
    // Match only the envelope and approved numeric fields, directly on a bounded line prefix.
    // All other payload bytes pass through the read buffer without decoding.
    static void Space(byte[] b,ref int p,int end){
        while(p<end&&(b[p]==32||b[p]==9||b[p]==13))p++;
    }
    static bool Take(byte[] b,ref int p,int end,string text){
        int q=p;bool quoted=false;
        foreach(char c in text){
            if(!quoted)Space(b,ref q,end);
            if(q>=end||b[q++]!=c)return false;
            if(c=='"')quoted=!quoted;
        }
        p=q;return true;
    }
    static bool Number(byte[] b,ref int p,int end,out long value){
        Space(b,ref p,end);int start=p;value=0;
        while(p<end&&b[p]>='0'&&b[p]<='9'){
            int digit=b[p++]-48;
            if(value>(long.MaxValue-digit)/10)return false;
            value=value*10+digit;
        }
        if(p==start)return false;
        Space(b,ref p,end);
        return p<end&&(b[p]==','||b[p]=='}');
    }
    static bool Total(byte[] b,ref int p,int end,out long total){
        total=0;
        if(!Take(b,ref p,end,"{\"total_token_usage\":"))return false;
        if(Take(b,ref p,end,"null")){total=-1;return true;}
        if(!Take(b,ref p,end,"{"))return false;
        while(p<end){
            if(Take(b,ref p,end,"\"total_tokens\":")){
                if(Take(b,ref p,end,"null")){total=-1;return true;}
                return Number(b,ref p,end,out total);
            }
            // Skip other integer counters in this object only.
            if(!Take(b,ref p,end,"\""))return false;
            while(p<end&&(b[p]>='a'&&b[p]<='z'||b[p]=='_'))p++;
            long unused;
            if(!Take(b,ref p,end,"\"")||!Take(b,ref p,end,":")||
               !Number(b,ref p,end,out unused)||!Take(b,ref p,end,","))return false;
        }
        return false;
    }
    void Event(byte[] b,int p,int end,Cursor state){
        if(end-p>=3&&b[p]==239&&b[p+1]==187&&b[p+2]==191)p+=3;
        if(!Take(b,ref p,end,"{\"timestamp\":\""))return;
        int time=p;
        while(p<end&&p-time<35&&b[p]!='"')p++;
        int n=p-time;
        if(n<20||p>=end||b[p++]!='"'||!Take(b,ref p,end,","))return;
        long ordinal;
        if(Take(b,ref p,end,"\"ordinal\":")&&(!Number(b,ref p,end,out ordinal)||!Take(b,ref p,end,",")))return;
        if(!Take(b,ref p,end,"\"type\":\"event_msg\",\"payload\":{\"type\":"))return;
        bool task=Take(b,ref p,end,"\"task_started\"");
        long value=0;
        if(!task){
            if(!Take(b,ref p,end,"\"token_count\",\"info\":")||Take(b,ref p,end,"null"))return;
            if(!Total(b,ref p,end,out value)){state.Partial=true;return;}
            if(value<0)return;
        }else if(!Take(b,ref p,end,",")&&!Take(b,ref p,end,"}"))return;
        DateTimeOffset stamp;
        if((b[time+n-1]!='Z'&&b[time+n-6]!='+'&&b[time+n-6]!='-')||
           !DateTimeOffset.TryParseExact(Encoding.ASCII.GetString(b,time,n),"yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
               CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal,out stamp)){
            state.Partial=true;return;
        }
        if(stamp.UtcDateTime>now){
            if(stamp.UtcDateTime<state.Retry)state.Retry=stamp.UtcDateTime;
            return;
        }
        long delta=0;
        if(!task){
            // Establish the pre-week baseline too. A drop starts a new counter, not a negative charge.
            delta=state.Previous<0?value:Math.Max(0,value-state.Previous);
            state.Previous=value;
            if(delta==0)return;
        }
        DateTime local=TimeZoneInfo.ConvertTime(stamp,zone).DateTime;
        if(local<first)return;
        var key=local.Date.AddHours(local.Hour);
        Hour bucket;
        state.Hours.TryGetValue(key,out bucket);
        if(task)bucket.Tasks=(int)Add(bucket.Tasks,1,int.MaxValue,ref state.Partial);
        else bucket.Tokens=Add(bucket.Tokens,delta,long.MaxValue,ref state.Partial);
        state.Hours[key]=bucket;
    }
}
}
