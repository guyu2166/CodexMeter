using System;

namespace LocalQuota {
// A fresh local token event is independent of delayed account totals.
internal sealed class ActivityMeter {
    long? previous;
    Reading previousLimits;
    DateTime sampled,local=DateTime.MinValue;
    internal void Signal(DateTime nowUtc){local=nowUtc;}
    internal bool Local(DateTime nowUtc){
        return local!=DateTime.MinValue && nowUtc>=local && (nowUtc-local).TotalSeconds<60;
    }
    DateTime growthUntil,windowUntil;
    internal bool Comparable {get;private set;}
    public void Reset(){local=DateTime.MinValue;ResetAccount();}
    void ResetAccount(){
        previous=null;previousLimits=null;Comparable=false;
        sampled=growthUntil=windowUntil=DateTime.MinValue;
    }
    // Match by duration and reset time, never by display order. Ignore ambiguous duplicates.
    static WindowQuota Match(Reading reading,WindowQuota key){
        WindowQuota match=null;
        foreach(var row in reading.Rows){
            if(row.Duration!=key.Duration || row.Seconds!=key.Seconds)continue;
            if(match!=null)return null;
            match=row;
        }
        return match;
    }
    // Evaluate both signals once per request. A delayed or missing counter cannot undo the other.
    public void Observe(DateTime started, long? total, Reading limits=null, DateTime? received=null){
        DateTime now=received??started;
        double gap=(started-sampled).TotalSeconds;
        bool adjacent=gap>0 && gap<=90 && now>=started && (now-started).TotalSeconds<=90;
        if(total<0)total=null;
        Comparable=adjacent && previous.HasValue && total>=previous;
        growthUntil=Comparable && total>previous?DateTime.MaxValue:DateTime.MinValue;
        windowUntil=DateTime.MinValue;
        if(limits!=null)foreach(var row in limits.Rows){
            if(!row.OpenAt(now) || Match(limits,row)==null)continue;
            DateTime reset=row.Reset.Value;
            if(reset>windowUntil)windowUntil=reset;
            if(!adjacent || previousLimits==null)continue;
            var prior=Match(previousLimits,row);
            if(prior==null || !prior.OpenAt(now) || row.Used<prior.Used)continue;
            Comparable=true;
            if(row.Used>prior.Used && reset>growthUntil)growthUntil=reset;
        }
        if(!total.HasValue && windowUntil==DateTime.MinValue){ResetAccount();return;}
        previous=total;
        previousLimits=windowUntil==DateTime.MinValue?null:limits;
        sampled=started;
    }
    public bool Active(DateTime nowUtc){
        return Local(nowUtc) || nowUtc<growthUntil && nowUtc>=sampled && (nowUtc-sampled).TotalSeconds<=90;
    }
    public bool Available(DateTime nowUtc){
        return (previous.HasValue || nowUtc<windowUntil) && nowUtc>=sampled && (nowUtc-sampled).TotalSeconds<=90;
    }
}
internal sealed class CliSample {
    internal Reading Limits;
    internal string Problem;
    internal long? Tokens;
}
}
