using System;
using System.IO;
using System.Globalization;
using System.Net;
using System.Text;
using System.Threading;
using System.Diagnostics;

namespace LocalQuota {
// Only for display. Polling and retries use the monotonic clock in SamplingGate.
internal static class RelativeTime {
    internal static string Age(DateTime atUtc,DateTime nowUtc){
        if(atUtc==DateTime.MinValue)return "暂无数据";
        if(nowUtc<atUtc)return "时间异常";
        long minutes=(nowUtc-atUtc).Ticks/TimeSpan.TicksPerMinute;
        return minutes==0?"刚刚":minutes.ToString(CultureInfo.InvariantCulture)+" 分钟前";
    }
}

// All intervals use elapsed time. Mouse movement, repaint, manual quota refresh and wall-clock changes
// cannot advance a website deadline. A missed period on resume schedules at most one request.
internal sealed class SamplingGate {
    internal const long WebInterval = 30*60*1000L, IpInterval = 10*60*1000L, ActivityInterval = 60*1000L;
    readonly long interval;
    long manualAt;
    internal long Next {get;private set;}
    internal SamplingGate(long milliseconds){interval=milliseconds;}
    internal bool Due(long now){return now>=Next;}
    internal bool CanForce(long now){return now>=manualAt;}
    internal void Defer(long now,long delay){
        // A 429 cannot be bypassed by the refresh button or by toggling the source.
        manualAt=Next=Math.Max(Next,now+delay);
    }
    internal bool Take(long now,bool manual=false){
        if(manual?!CanForce(now):!Due(now))return false;
        Next=now+interval;
        manualAt=now+15000L;
        return true;
    }
}
internal sealed class IpRateLimit : IOException {
    internal readonly long DelayMs;
    internal IpRateLimit(string retryAfter,DateTimeOffset now){
        if(String.IsNullOrWhiteSpace(retryAfter))return;
        string value=retryAfter.Trim();
        uint seconds;
        DateTimeOffset until;
        if(UInt32.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out seconds))
            DelayMs=seconds*1000L;
        else if(DateTimeOffset.TryParseExact(value,"r",CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out until) && until>now)
            DelayMs=(long)Math.Ceiling((until-now).TotalMilliseconds);
    }
}
internal static class PublicWeb {
    // No URLs from configuration or website content, no redirects, login, cookies or account information.
    internal enum Source {Radar,Ip,Reset}
    internal static RadarData Radar(CancellationToken cancel){return RadarData.Parse(Get(Source.Radar,cancel));}
    internal static IpData Ip(CancellationToken cancel){
        try{return IpData.Parse(Get(Source.Ip,cancel));}
        catch(WebException error){
            using(var response=error.Response as HttpWebResponse){
                if(response!=null&&(int)response.StatusCode==429)
                    throw new IpRateLimit(response.Headers["Retry-After"],DateTimeOffset.UtcNow);
            }
            throw;
        }
    }
    internal static ResetData Reset(CancellationToken cancel){return ResetData.Parse(Get(Source.Reset,cancel));}
    static string Get(Source source,CancellationToken cancel){
        cancel.ThrowIfCancellationRequested();
        string url;
        switch(source){
            case Source.Radar:url="https://codexradar.com/";break;
            case Source.Ip:url="https://my.ippure.com/v1/info";break;
            case Source.Reset:url="https://airesetalert.com/api/events";break;
            default:throw new ArgumentOutOfRangeException("source");
        }
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.Method="GET"; req.Credentials=null; req.PreAuthenticate=false; req.AllowAutoRedirect=false;
        req.CookieContainer=null; req.KeepAlive=false; req.UserAgent="CodexMeter/2.3.3";
        req.Accept=source==Source.Radar?"text/html":"application/json";
        req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
        req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        req.Timeout=15000; req.ReadWriteTimeout=8000;
        cancel.ThrowIfCancellationRequested();
        using(cancel.Register(delegate{try{req.Abort();}catch{}}))
        using(var deadline=new System.Threading.Timer(delegate{try{req.Abort();}catch{}},null,22000,Timeout.Infinite))
        using(var response=(HttpWebResponse)req.GetResponse()){
            if(response.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException();
            using(var stream=response.GetResponseStream())return ReadBounded(stream,source);
        }
    }
    internal static string ReadBounded(Stream stream,bool radar){
        return ReadBounded(stream,radar?Source.Radar:Source.Ip);
    }
    internal static string ReadBounded(Stream stream,Source source){
        // Limit decompressed bytes. Only CodexRadar uses an embedded data script.
        const string key="home-overview-data", close="</script>";
        bool radar=source==Source.Radar;
        int max=radar?1048576:source==Source.Reset?2097152:65536, marker=-1;
        byte[] bytes=new byte[8192];
        var decoder=new UTF8Encoding(false,true).GetDecoder();
        char[] chars=new char[bytes.Length+2];
        var text=new StringBuilder(8192);
        int count=0;
        for(;;){
            int n=stream.Read(bytes,0,Math.Min(bytes.Length,max-count+1));
            if(n==0)break;
            count+=n;
            if(count>max)throw new InvalidDataException();
            int before=text.Length;
            text.Append(chars,0,decoder.GetChars(bytes,0,n,chars,0));
            if(!radar)continue;
            int from=Math.Max(0,before-key.Length);
            string region=text.ToString(from,text.Length-from);
            if(marker<0){
                int p=region.IndexOf(key,StringComparison.Ordinal);
                if(p<0)continue;
                marker=from+p;
            }
            int end=region.IndexOf(close,Math.Max(0,marker-from),StringComparison.OrdinalIgnoreCase);
            if(end>=0)return text.ToString(0,from+end+close.Length);
        }
        text.Append(chars,0,decoder.GetChars(bytes,0,0,chars,0,true));
        return text.ToString();
    }
}
// Only the UI thread reads or writes presentation fields. Background tasks exchange a single
// immutable result with that thread. Disabling a source drops data and ignores an in-flight result.
internal sealed class WebSample<T> where T:class {
    readonly SamplingGate gate;
    sealed class Reply { internal T Value; internal long? RetryAfter; }
    readonly Func<CancellationToken,T> fetch;
    CancellationTokenSource stop;
    readonly bool discardOnError;
    System.Threading.Tasks.Task<Reply> pending;
    bool ignore;
    internal bool Busy {get{return pending!=null && !ignore;}}
    internal bool Failed {get;private set;}
    internal T Data {get;private set;}
    internal DateTime At {get;private set;}
    internal WebSample(Func<T> request,bool forget=false,long interval=SamplingGate.WebInterval):this(forget,t=>request(),interval){}
    internal WebSample(bool forget,Func<CancellationToken,T> request,long interval=SamplingGate.WebInterval){
        gate=new SamplingGate(interval);fetch=request;discardOnError=forget;
    }
    internal bool CanForce(long ms){return pending==null && gate.CanForce(ms);}
    internal bool Tick(bool enabled,long ms,bool manual=false){
        bool changed=false;
        if(!enabled){
            changed=Data!=null || Failed || Busy;
            if(!ignore&&stop!=null)stop.Cancel();
            ignore=true; Data=null; Failed=false; At=DateTime.MinValue;
        }
        if(pending!=null && pending.IsCompleted){
            var reply=pending.Result;
            pending=null; stop.Dispose();stop=null;
            if(reply.RetryAfter.HasValue)gate.Defer(ms,reply.RetryAfter.Value);
            if(!ignore){
                var value=reply.Value;
                Failed=value==null;
                if(!Failed){Data=value;At=DateTime.UtcNow;}
                else if(discardOnError){Data=null;At=DateTime.MinValue;}
                changed=true;
            }
        }
        if(enabled && pending==null && gate.Take(ms,manual)){
            ignore=false;
            stop=new CancellationTokenSource();
            CancellationToken token=stop.Token;
            pending=System.Threading.Tasks.Task.Factory.StartNew<Reply>(
                delegate{
                    try{token.ThrowIfCancellationRequested();return new Reply{Value=fetch(token)};}
                    catch(IpRateLimit limit){return new Reply{RetryAfter=limit.DelayMs};}
                    catch(Exception){return new Reply();}
                },
                CancellationToken.None,System.Threading.Tasks.TaskCreationOptions.DenyChildAttach,
                System.Threading.Tasks.TaskScheduler.Default);
            changed=true;
        }
        return changed;
    }
    // Elapsed time is independent of the timezone used to display source events.
    internal string Status(bool beijing=false){return Status(DateTime.UtcNow);}
    internal string Status(DateTime nowUtc){
        if(Busy)return "刷新中";
        if(Data==null)return Failed?"刷新失败":"暂无数据";
        return (Failed?"旧值 · ":"")+RelativeTime.Age(At,nowUtc);
    }
}
internal sealed class MonitorFeeds {
    internal readonly WebSample<RadarData> Radar;
    internal readonly WebSample<IpData> Ip;
    internal readonly WebSample<ResetData> Reset;
    readonly bool hasReset=true;
    internal MonitorFeeds(){
        Radar=new WebSample<RadarData>(false,PublicWeb.Radar);
        Ip=new WebSample<IpData>(true,PublicWeb.Ip,SamplingGate.IpInterval);
        Reset=new WebSample<ResetData>(false,PublicWeb.Reset);
    }
    // Two-source fixtures must never start a third worker or contact the network.
    internal MonitorFeeds(Func<RadarData> radar,Func<IpData> ip):this(radar,ip,delegate{return null;}){
        hasReset=false;
    }
    internal MonitorFeeds(Func<RadarData> radar,Func<IpData> ip,Func<ResetData> reset){
        Radar=new WebSample<RadarData>(radar); Ip=new WebSample<IpData>(ip,true,SamplingGate.IpInterval);
        Reset=new WebSample<ResetData>(reset);
    }
    internal bool CanForce(Appearance pref,long ms){
        return (!pref.Radar||Radar.CanForce(ms)) && (!pref.Ip||Ip.CanForce(ms)) &&
            (!hasReset||!pref.Reset||Reset.CanForce(ms));
    }
    internal bool Tick(Appearance pref,long ms,bool manual=false){
        return Radar.Tick(pref.Radar,ms,manual)|Ip.Tick(pref.Ip,ms,manual)|Reset.Tick(hasReset&&pref.Reset,ms,manual);
    }
    internal void Stop(){Radar.Tick(false,0);Ip.Tick(false,0);Reset.Tick(false,0);}
}
}
