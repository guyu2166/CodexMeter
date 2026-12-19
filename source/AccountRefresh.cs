using System;
using System.Threading;
using System.Threading.Tasks;

namespace LocalQuota {
internal sealed class RefreshInfo {
    internal string Quota;
    internal bool Busy,Error;
    internal int Cooldown;
    internal bool Enabled {get{return !Busy&&Cooldown<=0;}}
}

// User-interface thread owns state. Workers publish only completed, bounded RPC results.
// When both reads are due they share a CLI process, but quota results don't wait for token history.
internal sealed class AccountRefresh {
    internal delegate CliSample Fetch(bool quota,bool usage,Action<Reading,string> publish);
    readonly Fetch fetch;
    readonly SamplingGate minute=new SamplingGate(SamplingGate.ActivityInterval);
    readonly ActivityMeter activity;
    Task<CliSample> limits;
    Task<CliSample> usage;
    DateTime usageStart;
    bool ignoreUsage,ignoreLimits;
    int failures;
    long manualDeadline, next, started;
    DateTime expires=DateTime.MaxValue;
    internal Reading Sample {get;private set;}
    internal string Error {get;private set;}
    internal bool Busy {get{return limits!=null;}}
    internal bool UsageBusy {get{return usage!=null;}}
    internal int Successes {get;private set;}
    internal AccountRefresh(ActivityMeter meter,Fetch worker){
        activity=meter;fetch=worker;
    }
    internal void ResetUsage(){
        ignoreUsage=true;activity.Reset();
    }
    internal void Wake(){
        ResetUsage();ignoreLimits=Busy;next=0;expires=DateTime.MaxValue;manualDeadline=0;
    }
    internal int Cooldown(long ms){
        return (int)Math.Max(0,(manualDeadline-ms+999)/1000);
    }
    internal RefreshInfo Info(long ms){return Info(ms,DateTime.UtcNow);}
    internal RefreshInfo Info(long ms,DateTime nowUtc){
        bool due=false;
        if(Sample!=null)foreach(var row in Sample.Rows){
            if(row.Reset<=nowUtc){due=true;break;}
        }
        string label=Busy?"额度 · 刷新中":Error!=null?
            (Sample==null?"额度查询失败 · 将重试":"额度旧值 · "+RelativeTime.Age(Sample.Sampled,nowUtc)+" · 将重试"):
            due?"重置中 · 等待新读数":Sample==null?"等待额度":"额度 · "+RelativeTime.Age(Sample.Sampled,nowUtc);
        return new RefreshInfo{Busy=Busy,Cooldown=Cooldown(ms),Quota=label,Error=!Busy&&(Error!=null||due)};
    }
    internal bool Step(long ms,DateTime now,bool enableUsage,bool manual=false,bool all=false){
        bool changed=false;
        if(limits!=null&&limits.IsCompleted){
            var result=limits.Result;limits=null;
            if(ignoreLimits){
                // A response from before suspend cannot satisfy the resume refresh.
                ignoreLimits=false;next=0;
            }else if(result.Limits!=null){
                Sample=result.Limits;Error=null;
                expires=DateTime.MaxValue;
                bool stale=false;
                foreach(var row in Sample.Rows)if(row.Reset.HasValue){
                    var t=row.Reset.Value.AddSeconds(3);
                    if(row.Reset.Value<=now)stale=true;
                    else if(t<expires)expires=t;
                }
                if(!stale){failures=0;next=started+300000;Successes++;}
                else ScheduleRetry(ms);
            }else{
                Error=result.Problem??"额度不可用";
                ScheduleRetry(ms);
            }
            changed=true;
        }
        if(usage!=null&&usage.IsCompleted){
            if(enableUsage&&!ignoreUsage){
                var sample=usage.Result;
                activity.Observe(usageStart,sample.Tokens,sample.Limits,now);
            }
            usage=null;changed=true;
        }
        bool quota=!Busy && (manual ? ms>=manualDeadline : ms>=next || now>=expires);
        bool tokens=enableUsage&&!UsageBusy && (!manual||all) && minute.Take(ms,manual&&all);
        if(!quota&&!tokens)return changed;
        TaskCompletionSource<CliSample> q=null;
        TaskCompletionSource<CliSample> u=null;
        if(quota){
            started=ms;expires=DateTime.MaxValue;
            if(manual)manualDeadline=ms+15000;
            q=new TaskCompletionSource<CliSample>();limits=q.Task;
        }
        if(tokens){
            ignoreUsage=false;usageStart=now;
            u=new TaskCompletionSource<CliSample>();usage=u.Task;
        }
        ThreadPool.QueueUserWorkItem(delegate{
            CliSample result=null,published=null;
            try{
                // A minute-only worker reads both signals with the same CLI. Only q can
                // update the displayed quota, its five-minute schedule or the refresh button.
                result=fetch(true,tokens,delegate(Reading data,string problem){
                    published=new CliSample{Limits=data,Problem=problem};
                    if(q!=null)q.TrySetResult(published);
                });
            }catch(Exception e){result=new CliSample{Problem=Cli.Reason(e)};}
            finally{
                if(q!=null)q.TrySetResult(result??new CliSample{Problem="刷新失败"});
                if(u!=null)u.TrySetResult(new CliSample{
                    Limits=published!=null?published.Limits:result==null?null:result.Limits,
                    Tokens=result==null?null:result.Tokens
                });
            }
        });
        return true;
    }
    void ScheduleRetry(long ms){
        failures=Math.Min(5,failures+1);
        // One quick recovery for a transient error, then back off without retrying the public sites.
        next=ms+(failures==1?15000L:75000L<<(failures-2));
    }
}
}
