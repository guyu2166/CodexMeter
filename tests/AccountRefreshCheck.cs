using System;
using System.Threading;
using LocalQuota;

// Deterministic account scheduling tests. All responses are local fixtures.
// Real-time waits are used only to rendezvous with injected ThreadPool workers.
internal static class AccountRefreshCheck {
    static int checks;
    const int WaitMs=5000;
    static readonly DateTime Base=DateTime.UtcNow.Date.AddDays(1);
    static readonly DateTime Epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
    static DateTime At(long ms){return Base.AddMilliseconds(ms);}
    static Reading Read(double used,DateTime? reset=null){
        return new Reading(new WindowQuota{Duration=10080,Used=used,
            Seconds=reset.HasValue?(long?)(reset.Value-Epoch).TotalSeconds:null});
    }
    static void Check(bool ok,string what){
        if(!ok)throw new Exception(what);
        ++checks;
    }
    static void Pump(AccountRefresh account,long ms,bool enabled,bool includeTokens=true){
        Check(SpinWait.SpinUntil(delegate{
            account.Step(ms,At(ms),enabled);
            return !account.Busy && (!includeTokens||!account.UsageBusy);
        },WaitMs),"worker completion at "+ms);
    }

    // Hold a minute-only sample open and manually request the full panel in the meantime.
    static void BlockedUsage(){
        int requests=0,totals=0;
        var meter=new ActivityMeter();
        var initial=Read(9);
        var fresh=Read(12);
        using(var entered=new ManualResetEventSlim())
        using(var release=new ManualResetEventSlim()){
            var account=new AccountRefresh(meter,delegate(bool q,bool u,Action<Reading,string> publish){
                var result=new CliSample();
                if(q){
                    int n=Interlocked.Increment(ref requests);
                    result.Limits=n==1?initial:n==2?Read(10):fresh;
                    publish(result.Limits,null);
                }
                if(u){
                    result.Tokens=Interlocked.Increment(ref totals);
                    if(totals==2){entered.Set();release.Wait(WaitMs*3);}
                }
                return result;
            });
            account.Step(0,At(0),true);
            Pump(account,0,true);
            Check(account.Sample==initial && totals==1,"initial sample");
            try{
                account.Step(60000,At(60000),true);
                Check(entered.Wait(WaitMs)&&account.UsageBusy&&!account.Busy,"usage held open");
                Check(account.Info(60000).Enabled&&account.Sample==initial,"minute-only quota leaves refresh enabled");
                Check(account.Step(60001,At(60001),true,true,true),"dispatch while usage busy");
                Pump(account,60001,true,false);
                Check(account.Sample==fresh&&account.Successes==2&&account.UsageBusy,"manual quota arrives first");
                Check(requests==3&&totals==2,"no duplicate usage when held");
            }finally{release.Set();}
            Pump(account,60002,true);
            Check(account.Sample==fresh&&meter.Active(At(60002)),"late usage cannot overwrite quota");
        }
    }

    // Reproduces a stale lifetime counter despite an increase in a still-open quota window.
    static void QuotaGrowth(){
        var meter=new ActivityMeter();
        int calls=0;
        var account=new AccountRefresh(meter,delegate(bool q,bool u,Action<Reading,string> publish){
            int n=Interlocked.Increment(ref calls);
            if(!q||!u)throw new InvalidOperationException();
            var data=Read(n==1?20:n==2?21:22,Base.AddDays(1));
            if(n==4)throw new TimeoutException();
            publish(data,null);
            if(n==3)throw new TimeoutException();
            return new CliSample{Limits=data,Tokens=42};
        });
        Pump(account,0,true);
        var first=account.Sample;
        Check(first!=null&&!meter.Active(At(0)),"first usage and quota are a baseline");
        Pump(account,60000,true);
        Check(meter.Active(At(60000))&&meter.Comparable,"usage grows even when token total is flat");
        Pump(account,120000,true);
        Check(meter.Active(At(120000))&&meter.Comparable,"published growth survives usage timeout");
        meter.Signal(At(179999));
        Pump(account,180000,true);
        Check(!meter.Available(At(180000))&&meter.Local(At(180000))&&meter.Active(At(180000)),
            "complete account failure cannot cancel a local event");
        Check(account.Sample==first&&account.Successes==1&&account.Error==null&&calls==4,
            "activity-only reads do not alter visible quota, retry or status");
    }

    // Both reads share a worker. The first callback must win even if the worker fails later.
    static void EarlyPublish(){
        var fresh=Read(17);
        var meter=new ActivityMeter();
        using(var entered=new ManualResetEventSlim())
        using(var release=new ManualResetEventSlim()){
            var account=new AccountRefresh(meter,delegate(bool q,bool u,Action<Reading,string> publish){
                if(q&&u){
                    publish(fresh,null);
                    entered.Set();
                    release.Wait(WaitMs*3);
                    throw new TimeoutException();
                }
                throw new InvalidOperationException();
            });
            try{
                Check(account.Step(0,At(0),true),"start combined worker");
                Check(entered.Wait(WaitMs),"combined worker published quota");
                Pump(account,1,true,false);
                Check(account.Sample==fresh && account.UsageBusy,"early publish before usage completes");
                Check(account.Error==null&&account.Successes==1&&account.Info(1).Enabled,"quota ready despite usage");
            }finally{release.Set();}
            Pump(account,2,true);
            Check(account.Successes==1&&account.Sample==fresh&&account.Error==null,"usage timeout never discards published quota");
            Check(!meter.Available(At(2)),"usage timeout remains unavailable");
        }
    }

    static void Manual(){
        int calls=0,totals=0;
        using(var started=new ManualResetEventSlim())
        using(var release=new ManualResetEventSlim()){
            var account=new AccountRefresh(new ActivityMeter(),delegate(bool q,bool u,Action<Reading,string> publish){
                if(u)Interlocked.Increment(ref totals);
                int no=Interlocked.Increment(ref calls);
                if(no==1){started.Set();release.Wait(WaitMs*3);}
                return new CliSample{Limits=Read(no),Tokens=10+no};
            });
            try{
                Check(account.Step(0,At(0),false,true),"start manual quota only");
                Check(started.Wait(WaitMs)&&account.Busy&&!account.Info(0).Enabled,"pending in UI");
                Check(!account.Step(1,At(1),false,true,true),"merge repeated click");
                Check(!account.Step(15000,At(15000),false,true,true),"in flight after cooldown");
                Check(calls==1&&totals==0,"one request while busy");
            }finally{release.Set();}
            Pump(account,16000,false);
            Check(account.Step(16000,At(16000),false,true,true),"manual after pending finishes");
            Pump(account,16000,false);
            Check(account.Cooldown(16000)==15&&account.Cooldown(30999)==1,"round cooldown upward");
            Check(!account.Info(30999).Enabled&&!account.Step(30999,At(30999),false,true,true),"cooldown one millisecond before");
            Check(account.Info(31000).Enabled&&account.Step(31000,At(31000),false,true,true),"exact 15 seconds");
            Pump(account,31000,false);
            Check(calls==3&&totals==0,"manual all respects disabled dot");
            Check(!account.Step(330999,At(330999),false),"manual shifts automatic quota deadline");
            Check(account.Step(331000,At(331000),false),"five minutes after manual refresh");
            Pump(account,331000,false);
            Check(calls==4&&totals==0,"no usage while disabled");
        }
    }

    static void Recovery(){
        int calls=0,totals=0;
        var first=Read(21);
        first.Sampled=Base;
        var fresh=Read(22);
        var account=new AccountRefresh(new ActivityMeter(),delegate(bool q,bool u,Action<Reading,string> publish){
            if(u)Interlocked.Increment(ref totals);
            int n=q?Interlocked.Increment(ref calls):0;
            if(n==2||n==4)throw new TimeoutException();
            return new CliSample{Limits=n==1?first:fresh,Tokens=100};
        });
        Check(account.Info(0,Base).Quota=="等待额度","no quota timestamp before first success");
        account.Step(0,At(0),true);
        Check(account.Info(0,Base).Quota=="额度 · 刷新中","busy quota status");
        Pump(account,0,true);
        Check(account.Sample==first&&totals==1,"baseline before failure");
        Check(account.Info(0,Base.AddSeconds(59)).Quota=="额度 · 刚刚","first minute");
        Check(account.Info(0,Base.AddMinutes(3)).Quota=="额度 · 3 分钟前","elapsed quota minutes");
        account.Step(1000,At(1000),true,true);
        Pump(account,1000,true);
        Check(account.Sample==first&&account.Error!=null&&account.Successes==1,"old data retained on failed manual read");
        Check(account.Info(1000).Error&&account.Info(1000).Quota.Contains("旧值"),"visible stale data status");
        Check(account.Info(1000,Base.AddMinutes(3)).Quota=="额度旧值 · 3 分钟前 · 将重试","retained quota uses last success");
        Check(!account.Step(15999,At(15999),true),"no premature retry");
        Check(account.Step(16000,At(16000),true),"retry in 15 seconds");
        Pump(account,16000,true);
        Check(account.Sample==fresh&&account.Error==null&&account.Successes==2,"recovered new data");
        Check(!account.Info(16000).Error&&calls==3&&totals==1,"no extra usage fetch on quota recovery");
        account.Step(20000,At(20000),true,true);
        Pump(account,20000,true);
        Check(!account.Step(34999,At(34999),true)&&account.Step(35000,At(35000),true),"successful read resets backoff");
        Pump(account,35000,true);
        Check(account.Error==null&&calls==5&&totals==1,"recovered twice");
    }

    static void Backoff(){
        int calls=0;
        var account=new AccountRefresh(new ActivityMeter(),delegate(bool q,bool u,Action<Reading,string> publish){
            int n=Interlocked.Increment(ref calls);
            return n==1?null:new CliSample{Problem="timeout"};
        });
        long now=0;
        account.Step(now,At(now),false);
        Pump(account,now,false);
        Check(account.Sample==null && account.Info(now).Error,"first failure without stale data");
        Check(account.Info(now,At(now)).Quota=="额度查询失败 · 将重试","failure without age");
        foreach(long delay in new long[]{15000,75000,150000,300000,600000,600000}){
            now+=delay;
            Check(!account.Step(now-1,At(now-1),false),"before backoff "+delay);
            Check(account.Step(now,At(now),false),"backoff boundary "+delay);
            Pump(account,now,false);
        }
        Check(calls==7&&account.Successes==0,"failure backoff capped at ten minutes");
    }

    static void Expiry(){
        var expired=Read(100,Base.AddDays(-2));
        var fresh=Read(3,At(50000));
        int calls=0;
        var account=new AccountRefresh(new ActivityMeter(),delegate(bool q,bool u,Action<Reading,string> publish){
            return new CliSample{Limits=Interlocked.Increment(ref calls)==1?expired:fresh};
        });
        account.Step(0,At(0),false);
        Pump(account,0,false);
        Check(account.Info(0).Error&&account.Info(0).Quota.Contains("重置"),"expired status");
        Check(account.Successes==0&&account.Sample.Due,"no fabricated reset");
        Check(!account.Step(14999,At(14999),false)&&account.Step(15000,At(15000),false),"stale retry");
        Pump(account,15000,false);
        Check(account.Successes==1&&!account.Info(15000).Error&&account.Sample==fresh,"expiry cleared");
        Check(account.Info(50000,At(50000)).Quota.Contains("重置"),"display uses supplied UTC at expiry");
        Check(!account.Step(52999,At(52999),false)&&account.Step(53000,At(53000),false),"reset plus three seconds");
        Pump(account,53000,false);
        Check(calls==3&&account.Successes==1,"repeated stale expiry is not success");
    }

    static void Cadence(){
        int calls=0,quotas=0,totals=0;
        var meter=new ActivityMeter();
        var account=new AccountRefresh(meter,delegate(bool q,bool u,Action<Reading,string> publish){
            Interlocked.Increment(ref calls);
            var result=new CliSample();
            if(q)result.Limits=Read(Interlocked.Increment(ref quotas));
            if(u)result.Tokens=Interlocked.Increment(ref totals);
            return result;
        });
        for(int k=0;k<=5;k++){
            long ms=k*60000L;
            if(k>0)Check(!account.Step(ms-1,At(ms-1),true),"no early sample "+k);
            Check(account.Step(ms,At(ms),true),"minute boundary "+k);
            Pump(account,ms,true);
            Check(calls==k+1 && totals==k+1 && quotas==k+1,"minute signals share one fetch "+k);
            Check(account.Successes==(k==5?2:1)&&account.Sample.Rows[0].Used==(k==5?6:1),
                  "visible quota updates only every five minutes "+k);
        }
        Check(account.Successes==2&&meter.Active(At(300000)),"5-minute quota and one-minute activity");
        account.ResetUsage();
        Check(!meter.Available(At(300000))&&!account.Step(360000,At(360000),false),"dot disabled");
        account.Wake();
        Check(account.Step(360001,At(360001),false),"wake forces quota only");
        Pump(account,360001,false);
        Check(quotas==7&&totals==6,"wake respects disabled dot");
        Check(account.Step(360002,At(360002),true),"dot re-enabled");
        Pump(account,360002,true);
        Check(!meter.Comparable&&meter.Available(At(360002)),"fresh baseline after wake");
    }

    // Resume while both old RPCs are still waiting. Neither old result may satisfy the new baseline.
    static void WakeDuringQuery(){
        var before=Read(8);
        var after=Read(14);
        var meter=new ActivityMeter();
        int calls=0,totals=0;
        using(var entered=new ManualResetEventSlim())
        using(var release=new ManualResetEventSlim()){
            var account=new AccountRefresh(meter,delegate(bool q,bool u,Action<Reading,string> publish){
                int n=Interlocked.Increment(ref calls);
                if(u)Interlocked.Increment(ref totals);
                if(n==1){entered.Set();release.Wait(WaitMs*3);}
                return new CliSample{Limits=q?(n==1?before:after):null,Tokens=u?(long?)n:null};
            });
            try{
                account.Step(0,At(0),true,true,true);
                Check(entered.Wait(WaitMs)&&account.Busy&&account.UsageBusy,"pre-suspend request in flight");
                account.Wake();
                Check(account.Cooldown(1000)==0&&!meter.Available(At(1000)),"wake clears cooldown and baseline");
                Check(!account.Step(1000,At(1000),true)&&calls==1,"wake does not submit duplicate in-flight requests");
            }finally{release.Set();}
            Pump(account,1001,true);
            Check(calls==2&&account.Successes==1&&account.Sample==after,"old result ignored and exactly one fresh quota lookup");
            Check(totals==1&&!meter.Available(At(1001)),"ignore pre-sleep token response");
            Check(!account.Step(59999,At(59999),true),"preserve minute deadline after wake");
            account.Step(60000,At(60000),true);
            Pump(account,60000,true);
            Check(meter.Available(At(60000))&&!meter.Comparable&&totals==2,"post-wake usage starts fresh");
        }
    }

    // The three-second grace period schedules a lookup, but it never makes past readings valid.
    static void JustExpired(){
        DateTime reset=Base.AddDays(-2);
        foreach(int offset in new[]{0,1,1000,2999}){
            DateTime now=reset.AddMilliseconds(offset);
            var account=new AccountRefresh(new ActivityMeter(),delegate{
                return new CliSample{Limits=Read(100,reset)};
            });
            account.Step(0,now,false);
            Check(SpinWait.SpinUntil(delegate{
                account.Step(0,now,false);return !account.Busy;
            },WaitMs),"completed at reset + "+offset);
            Check(account.Successes==0&&account.Info(0).Error&&account.Info(0).Quota.Contains("重置"),
                  "just expired not counted as success + "+offset);
        }
    }

    static int Main(){
        try{
            BlockedUsage();EarlyPublish();QuotaGrowth();Manual();Recovery();Backoff();Expiry();Cadence();
            WakeDuringQuery();JustExpired();
            Console.WriteLine("Account refresh checks: {0} passed",checks);
            return 0;
        }catch(Exception ex){
            Console.Error.WriteLine("Account refresh check failed after {0}: {1}",checks,ex.Message);
            return 1;
        }
    }
}
