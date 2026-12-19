using System;
using System.IO;
using System.Text;
using System.Threading;
using LocalQuota;

// Offline: mocked feeds, simulated timestamps, and in-memory response bodies.
internal static class ResetFeedCheck {
    static int checks;
    const long HalfHour=1800000L;
    static void Check(bool ok,string name){
        if(!ok)throw new InvalidOperationException("Reset feed: "+name);
        ++checks;
    }
    static void Finish(MonitorFeeds f,Appearance p,long ms){
        Check(SpinWait.SpinUntil(delegate{
            f.Tick(p,ms);
            return !f.Radar.Busy&&!f.Ip.Busy&&!f.Reset.Busy;
        },5000),"workers completed");
    }
    static void Scheduling(){
        int radar=0,ip=0,reset=0;
        var first=new ResetData();
        var later=new ResetData();
        var f=new MonitorFeeds(
            delegate{Interlocked.Increment(ref radar);return new RadarData();},
            delegate{Interlocked.Increment(ref ip);return new IpData();},
            delegate{
                int call=Interlocked.Increment(ref reset);
                if(call==2)throw new IOException();
                if(call==3)return null;
                return call==1?first:later;
            });
        var p=new Appearance{Radar=false,Ip=false,Reset=false};
        Check(!f.Tick(p,0,true)&&!f.Reset.Busy&&reset==0,"disabled at startup");
        p.Reset=true;
        Check(f.Tick(p,0)&&f.Reset.Busy,"reset only");
        Finish(f,p,0);
        DateTime at=f.Reset.At;
        Check(at!=DateTime.MinValue&&f.Reset.Data==first&&!f.Reset.Failed,"first success");
        Check(reset==1&&radar==0&&ip==0,"no other requests");
        Check(!f.Tick(p,14999,true)&&!f.CanForce(p,14999),"manual cooldown");
        Check(f.CanForce(p,15000)&&f.Tick(p,15000,true),"manual boundary");
        Finish(f,p,15000);
        Check(f.Reset.Failed&&f.Reset.At==at&&f.Reset.Data==first&&f.Reset.Status().Contains("旧值"),"offline stale status");
        Check(!f.Tick(p,HalfHour+14999)&&reset==2,"manual resets timer");
        Check(f.Tick(p,HalfHour+15000),"automatic boundary");
        Finish(f,p,HalfHour+15000);
        Check(reset==3&&f.Reset.Failed&&f.Reset.Data==first&&f.Reset.At==at,"malformed response retains valid data");
        long resumed=7*HalfHour;
        Check(f.Tick(p,resumed),"resume");
        Finish(f,p,resumed);
        Check(f.Reset.Data==later&&!f.Reset.Failed&&reset==4,"one recovery after resume");
        p.Radar=p.Ip=true;
        Check(f.Tick(p,resumed+1,true),"other sources bypass reset cooldown");
        Finish(f,p,resumed+1);
        Check(reset==4&&radar==1&&ip==1,"independent cooldowns");
        Check(f.Tick(p,resumed+15000,true),"reset bypasses other cooldowns");
        Finish(f,p,resumed+15000);
        Check(reset==5&&radar==1&&ip==1,"only reset eligible");
        p.Reset=false;
        Check(f.Tick(p,resumed+15001)&&f.Reset.Data==null&&f.Reset.At==DateTime.MinValue,"disable clears state");
        p.Reset=true;
        Check(!f.Tick(p,resumed+15002)&&reset==5,"toggle does not force request");
        f.Stop();
    }
    static void MixedIntervals(){
        const long ten=600000;
        int radar=0,ip=0,reset=0;
        var p=new Appearance{Ip=true,Radar=true,Reset=true};
        var f=new MonitorFeeds(
            delegate{Interlocked.Increment(ref radar);return new RadarData();},
            delegate{
                if(Interlocked.Increment(ref ip)==4)throw new IpRateLimit("2400",DateTimeOffset.UtcNow);
                return new IpData();
            },
            delegate{Interlocked.Increment(ref reset);return new ResetData();});
        for(int i=0;i<=3;i++){
            long ms=i*ten;
            if(i>0)Check(!f.Tick(p,ms-1),"no early samples");
            Check(f.Tick(p,ms),"ten minute tick");
            Finish(f,p,ms);
            Check(ip==i+1&&radar==1+i/3&&reset==radar,"IP every ten minutes and both others every thirty");
        }
        Check(f.Ip.Failed&&f.Ip.Data==null,"rate limit clears previous IP");
        Check(f.Tick(p,HalfHour+15000,true),"other feeds manual refresh while IP limited");
        Finish(f,p,HalfHour+15000);
        Check(ip==4&&radar==3&&reset==3,"only IP manually blocked");
        Check(f.Tick(p,2*HalfHour+15000),"other feeds automatic refresh while IP limited");
        Finish(f,p,2*HalfHour+15000);
        Check(ip==4&&radar==4&&reset==4,"only IP automatically blocked");
        Check(!f.Tick(p,7*ten-1)&&f.Tick(p,7*ten),"IP recovers at Retry-After");
        Finish(f,p,7*ten);
        Check(ip==5&&!f.Ip.Failed&&radar==4&&reset==4,"only IP resumes");
        f.Stop();
    }
    static void InFlight(){
        int count=0;
        using(var started=new ManualResetEventSlim())
        using(var release=new ManualResetEventSlim()){
            var f=new MonitorFeeds(delegate{return new RadarData();},delegate{return new IpData();},delegate{
                Interlocked.Increment(ref count);
                started.Set();
                release.Wait(5000);
                return new ResetData();
            });
            var p=new Appearance{Radar=false,Ip=false,Reset=true};
            try{
                Check(f.Tick(p,0)&&started.Wait(5000),"held reset");
                Check(!f.Tick(p,HalfHour,true)&&f.Reset.Busy&&count==1,"no overlap");
                p.Radar=p.Ip=true;
                Check(f.Tick(p,HalfHour,true),"busy reset does not block others");
                Check(SpinWait.SpinUntil(delegate{
                    f.Tick(p,HalfHour);
                    return f.Ip.Data!=null&&f.Radar.Data!=null;
                },5000),"others publish independently");
                f.Stop();
                Check(!f.Reset.Busy&&f.Reset.Data==null,"stop discards active request");
            }finally{release.Set();}
            Check(SpinWait.SpinUntil(delegate{
                f.Reset.Tick(false,HalfHour);
                return f.Reset.CanForce(HalfHour);
            },5000)&&f.Reset.Data==null&&!f.Reset.Failed&&count==1,"late result ignored");
        }
        bool cancelled=false;
        try{PublicWeb.Reset(new CancellationToken(true));}
        catch(OperationCanceledException){cancelled=true;}
        Check(cancelled,"pre-cancel before creating request");
    }
    static string Read(byte[] body){
        using(var stream=new MemoryStream(body))return PublicWeb.ReadBounded(stream,PublicWeb.Source.Reset);
    }
    static void Limits(){
        const int limit=2*1024*1024;
        string prefix="home-overview-data</script>";
        string full=prefix+new string('a',limit-prefix.Length-3)+"中";
        Check(Read(Encoding.UTF8.GetBytes(full))==full,"reads full JSON body at limit");
        bool rejected=false;
        try{Read(Encoding.UTF8.GetBytes(full+"!"));}
        catch(InvalidDataException){rejected=true;}
        Check(rejected,"reject expanded response one byte over 2 MiB");
        rejected=false;
        try{Read(new byte[]{0xe4,0xb8});}
        catch(DecoderFallbackException){rejected=true;}
        Check(rejected,"reject invalid UTF-8");
    }
    static int Main(){
        Scheduling();
        MixedIntervals();
        InFlight();
        Limits();
        Console.WriteLine("Reset feed checks: {0} passed",checks);
        return 0;
    }
}
