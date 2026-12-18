using System;

namespace LocalQuota {
// Compare adjacent account totals only. Never infer usage from a process, network traffic or the clock.
internal sealed class ActivityMeter {
    long? previous;
    DateTime sampled;
    bool grew;
    internal bool Comparable {get;private set;}
    public void Reset(){previous=null; grew=false; Comparable=false; sampled=DateTime.MinValue;}
    public void Observe(DateTime nowUtc, long? total){
        if(!total.HasValue || total.Value<0){Reset();return;}
        double gap=(nowUtc-sampled).TotalSeconds;
        Comparable=previous.HasValue && gap>0 && gap<=90 && total.Value>=previous.Value;
        grew=Comparable && total.Value>previous.Value;
        previous=total;
        sampled=nowUtc;
    }
    public bool Active(DateTime nowUtc){
        return grew && nowUtc>=sampled && (nowUtc-sampled).TotalSeconds<=90;
    }
    public bool Available(DateTime nowUtc){
        return previous.HasValue && nowUtc>=sampled && (nowUtc-sampled).TotalSeconds<=90;
    }
}
internal sealed class CliSample {
    internal Reading Limits;
    internal string Problem;
    internal long? Tokens;
}
}
