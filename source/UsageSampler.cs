using System;
using System.Threading;
using System.Threading.Tasks;

namespace LocalQuota {
// UI-thread coordinator. Only the enabled reader is allowed to enumerate local files.
internal sealed class UsageSampler : IDisposable {
    readonly Func<UsageReader,DateTime,CancellationToken,UsageWeek> read;
    UsageReader reader;
    CancellationTokenSource stop;
    Task<UsageWeek> pending;
    DateTime day;
    long next;
    internal bool Busy {get{return pending!=null;}}
    internal UsageSampler(Func<UsageReader,DateTime,CancellationToken,UsageWeek> read=null){
        this.read=read??((r,t,c)=>r.Read(LocalActivity.Folder(),t,c));
    }
    internal bool Step(Appearance p,long ms,DateTime localNow,bool force=false){
        if(!p.Week){
            bool clear=p.WeekData!=null||p.WeekStatus!=null;
            if(stop!=null)Dispose();
            p.WeekData=null;p.WeekStatus=null;
            return clear;
        }
        bool changed=false;
        if(day!=localNow.Date){
            day=localNow.Date;next=0;
            p.WeekData=null;p.WeekStatus="正在统计本机用量";changed=true;
        }
        if(pending!=null&&pending.IsCompleted){
            var data=pending.Result;pending=null;
            if(data!=null&&data.FirstDay.Date==day.AddDays(-6)){
                p.WeekData=data;
                p.WeekStatus=data.Partial?"部分记录不可用":"";
            }else if(data==null){
                p.WeekStatus=p.WeekData==null?"暂时无法读取本机用量":"上次统计结果";
            }
            changed=true;
        }
        if(pending!=null||(!force&&ms<next))return changed;
        if(reader==null){reader=new UsageReader();stop=new CancellationTokenSource();}
        var current=reader;
        var token=stop.Token;
        next=ms+60000;
        pending=Task.Factory.StartNew(delegate{
            try{return read(current,localNow,token);}
            catch(Exception){return null;}
        },CancellationToken.None,TaskCreationOptions.DenyChildAttach,TaskScheduler.Default);
        return true;
    }
    public void Dispose(){
        if(stop!=null){stop.Cancel();stop.Dispose();stop=null;}
        reader=null;pending=null;next=0;day=DateTime.MinValue;
    }
}
}
