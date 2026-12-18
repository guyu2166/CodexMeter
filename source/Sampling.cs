using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Diagnostics;

namespace LocalQuota {
// All intervals use elapsed time. Mouse movement, repaint, manual quota refresh and wall-clock changes
// cannot advance a website deadline. A missed period on resume schedules at most one request.
internal sealed class SamplingGate {
    internal const long WebInterval = 30*60*1000L, ActivityInterval = 60*1000L;
    readonly long interval;
    internal long Next {get;private set;}
    internal SamplingGate(long milliseconds){interval=milliseconds;}
    internal bool Due(long now){return now>=Next;}
    internal bool CanForce(long now){return Next==0||now>=Next-interval+15000L;}
    internal bool Take(long now,bool manual=false){
        if(manual?!CanForce(now):!Due(now))return false;
        Next=now+interval;
        return true;
    }
}
internal static class PublicWeb {
    // No URLs from configuration or website content, no redirects, login, cookies or account information.
    internal static RadarData Radar(CancellationToken cancel){return RadarData.Parse(Get(true,cancel));}
    internal static IpData Ip(CancellationToken cancel){return IpData.Parse(Get(false,cancel));}
    static string Get(bool radar,CancellationToken cancel){
        var req=(HttpWebRequest)WebRequest.Create(radar?"https://codexradar.com/":"https://my.ippure.com/v1/info");
        req.Method="GET"; req.Credentials=null; req.PreAuthenticate=false; req.AllowAutoRedirect=false;
        req.CookieContainer=null; req.KeepAlive=false; req.UserAgent="CodexMeter/2.3.1";
        req.Accept=radar?"text/html":"application/json";
        req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
        req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        req.Timeout=15000; req.ReadWriteTimeout=8000;
        cancel.ThrowIfCancellationRequested();
        using(cancel.Register(delegate{try{req.Abort();}catch{}}))
        using(var deadline=new System.Threading.Timer(delegate{try{req.Abort();}catch{}},null,22000,Timeout.Infinite))
        using(var response=(HttpWebResponse)req.GetResponse()){
            if(response.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException();
            using(var stream=response.GetResponseStream())return ReadBounded(stream,radar);
        }
    }
    internal static string ReadBounded(Stream stream,bool radar){
        // Limit decompressed bytes. Stop as soon as the public data script closes.
        const string key="home-overview-data", close="</script>";
        int max=radar?1048576:65536, marker=-1;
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
    readonly SamplingGate gate=new SamplingGate(SamplingGate.WebInterval);
    readonly Func<CancellationToken,T> fetch;
    CancellationTokenSource stop;
    readonly bool discardOnError;
    System.Threading.Tasks.Task<T> pending;
    bool ignore;
    internal bool Busy {get{return pending!=null && !ignore;}}
    internal bool Failed {get;private set;}
    internal T Data {get;private set;}
    internal DateTime At {get;private set;}
    internal WebSample(Func<T> request,bool forget=false):this(forget,t=>request()){}
    internal WebSample(bool forget,Func<CancellationToken,T> request){fetch=request;discardOnError=forget;}
    internal bool CanForce(long ms){return pending==null && gate.CanForce(ms);}
    internal bool Tick(bool enabled,long ms,bool manual=false){
        bool changed=false;
        if(!enabled){
            changed=Data!=null || Failed || Busy;
            if(!ignore&&stop!=null)stop.Cancel();
            ignore=true; Data=null; Failed=false; At=DateTime.MinValue;
        }
        if(pending!=null && pending.IsCompleted){
            var task=pending;
            pending=null; stop.Dispose();stop=null;
            if(!ignore){
                var value=task.Result;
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
            pending=System.Threading.Tasks.Task.Factory.StartNew<T>(
                delegate{ try{token.ThrowIfCancellationRequested();return fetch(token);}catch(Exception){return null;} },
                CancellationToken.None,System.Threading.Tasks.TaskCreationOptions.DenyChildAttach,
                System.Threading.Tasks.TaskScheduler.Default);
            changed=true;
        }
        return changed;
    }
    internal string Status(){
        if(Busy)return "正在采样";
        if(Failed)return Data==null?"采样失败，等待下次":"上次成功 "+At.ToLocalTime().ToString("HH:mm")+" · 旧值";
        return Data==null?"等待下次采样":At.ToLocalTime().ToString("HH:mm")+" 采样";
    }
}
internal sealed class MonitorFeeds {
    internal readonly WebSample<RadarData> Radar;
    internal readonly WebSample<IpData> Ip;
    internal MonitorFeeds(){
        Radar=new WebSample<RadarData>(false,PublicWeb.Radar);
        Ip=new WebSample<IpData>(true,PublicWeb.Ip);
    }
    internal MonitorFeeds(Func<RadarData> radar,Func<IpData> ip){
        Radar=new WebSample<RadarData>(radar); Ip=new WebSample<IpData>(ip,true);
    }
    internal bool CanForce(Appearance pref,long ms){
        return (!pref.Radar||Radar.CanForce(ms)) && (!pref.Ip||Ip.CanForce(ms));
    }
    internal bool Tick(Appearance pref,long ms,bool manual=false){
        return Radar.Tick(pref.Radar,ms,manual)|Ip.Tick(pref.Ip,ms,manual);
    }
    internal void Stop(){Radar.Tick(false,0);Ip.Tick(false,0);}
}
}
