using System;
using System.IO;
using System.Text;
using System.Threading;
using LocalQuota;

// Offline only. All times are simulated milliseconds. Synchronization waits only
// for the mock worker to run, never for a real sampling interval.
internal static class SamplingCheck {
    const long HalfHour = 1800000L, Minute = 60000L;
    static int passed;
    static void Check(bool ok, string name) {
        if (!ok) throw new Exception("Sampling check failed: " + name);
        ++passed;
    }

    static void Clock() {
        Check(SamplingGate.WebInterval == HalfHour, "website interval");
        Check(SamplingGate.ActivityInterval == Minute, "activity interval");
        foreach (long interval in new[] {Minute, HalfHour}) {
            var gate = new SamplingGate(interval);
            long now = 417;
            Check(gate.Due(now) && gate.Take(now) && gate.Next == now+interval, "first sample");
            for (long i=0; i<interval; i+=137)
                if (gate.Take(now+i)) throw new Exception("early sample");
            Check(!gate.Due(now+interval-1) && !gate.Take(now+interval-1), "one ms early");
            Check(gate.Due(now+interval) && gate.Take(now+interval), "exact deadline");
            Check(!gate.Take(now+interval), "same tick");
            long resumed = now+100*interval+31;
            Check(gate.Take(resumed) && !gate.Take(resumed) && gate.Next==resumed+interval, "no resume burst");
            Check(!gate.Take(now) && !gate.Take(resumed+interval-1), "backwards tick");
        }
    }

    static void Finish(WebSample<string> sample, long ms) {
        Check(SpinWait.SpinUntil(delegate {
            sample.Tick(true,ms);
            return !sample.Busy;
        },5000), "mock worker completed");
    }

    static void SwitchesAndFailures() {
        int scores=0, addresses=0;
        var radar = new WebSample<string>(delegate {
            int n=Interlocked.Increment(ref scores);
            if (n==2) throw new IOException();
            return n==1 ? "first table" : "new table";
        });
        var ip = new WebSample<string>(delegate {
            int n=Interlocked.Increment(ref addresses);
            return n==2 ? null : "address";
        },true);
        Check(!ip.Tick(false,0) && !radar.Tick(false,0), "disabled startup");
        Check(radar.Tick(true,0) && radar.Busy && !ip.Tick(false,0), "radar only");
        Finish(radar,0);
        DateTime stamp=radar.At;
        Check(scores==1 && addresses==0 && radar.Data=="first table" && !radar.Failed && stamp!=DateTime.MinValue, "first table");
        Check(ip.Tick(true,Minute), "independent IP start");
        Finish(ip,Minute);
        Check(ip.Data=="address" && addresses==1, "first address");
        for (long ms=Minute; ms<HalfHour; ms+=125)
            if (radar.Tick(true,ms) || ip.Tick(true,ms)) throw new Exception("repaint fetched data");
        Check(radar.Tick(true,HalfHour) && !ip.Tick(true,HalfHour), "independent deadlines");
        Finish(radar,HalfHour);
        Check(radar.Failed && radar.Data=="first table" && radar.At==stamp, "table stale on exception");
        Check(ip.Tick(true,HalfHour+Minute), "IP due");
        Finish(ip,HalfHour+Minute);
        Check(ip.Failed && ip.Data==null && ip.At==DateTime.MinValue, "address discarded on failure");
        Check(!radar.Tick(true,2*HalfHour-1) && !ip.Tick(true,2*HalfHour+Minute-1)
            && scores==2 && addresses==2, "failures do not advance retry");
        Check(radar.Tick(true,2*HalfHour) && ip.Tick(true,2*HalfHour+Minute), "next scheduled attempt");
        Finish(radar,2*HalfHour);
        Finish(ip,2*HalfHour+Minute);
        Check(!radar.Failed && !ip.Failed && radar.Data=="new table" && ip.Data=="address", "recovery");
        Check(ip.Tick(false,2*HalfHour+Minute+1) && ip.Data==null && ip.At==DateTime.MinValue
            && !ip.Busy && !ip.Failed && radar.Data=="new table", "IP disabled and cleared");
        Check(!ip.Tick(true,2*HalfHour+Minute+2) && !ip.Busy && addresses==3, "toggle cannot trigger early query");
        Check(!radar.Tick(true,3*HalfHour-1) && radar.Tick(false,3*HalfHour) && radar.Data==null, "disable radar independently");
        Check(ip.Tick(true,3*HalfHour+Minute), "IP active while radar disabled");
        Finish(ip,3*HalfHour+Minute);
        Check(scores==3 && addresses==4, "independent fetch counts");
    }

    static void InFlight() {
        int calls=0;
        using (var started = new ManualResetEventSlim())
        using (var release = new ManualResetEventSlim()) {
            var ip = new WebSample<string>(delegate {
                if (Interlocked.Increment(ref calls)==1) {
                    started.Set();
                    release.Wait(5000);
                    return "discard";
                }
                return "fresh";
            },true);
            try {
                Check(ip.Tick(true,0) && started.Wait(5000) && ip.Busy, "mock held open");
                Check(!ip.Tick(true,HalfHour) && ip.Busy, "no overlap at deadline");
                Check(ip.Tick(false,HalfHour) && !ip.Busy && ip.Data==null, "disable while pending");
                Check(!ip.Tick(true,HalfHour+1) && !ip.Busy && calls==1, "re-enable while still pending");
            } finally { release.Set(); }
            Check(SpinWait.SpinUntil(delegate { return ip.Tick(true,HalfHour+2); },5000), "new worker after ignored result");
            Check(ip.Busy && ip.Data==null && !ip.Failed && ip.At==DateTime.MinValue, "discard old reply");
            Finish(ip,HalfHour+2);
            Check(ip.Data=="fresh" && calls==2, "only fresh data visible");
        }
    }

    sealed class Chunks : MemoryStream {
        readonly int chunk;
        readonly bool failPastEnd;
        public Chunks(byte[] bytes,int size,bool fail=false) : base(bytes) {
            chunk=size;
            failPastEnd=fail;
        }
        public override int Read(byte[] buffer,int offset,int count) {
            if (failPastEnd && Position==Length) throw new IOException("read beyond overview");
            return base.Read(buffer,offset,Math.Min(count,chunk));
        }
    }

    static void Reader() {
        string text="中文\uD83D\uDE80/测评";
        string page="<script>other</script><script id=\"home-overview-data\" type=\"application/json\">"
            + text + "</ScRiPt>";
        foreach (int part in new [] {1, 2, 3, 7, 15, 8192}) {
            using (var stream=new Chunks(Encoding.UTF8.GetBytes(page),part,true))
                Check(PublicWeb.ReadBounded(stream,true)==page, "split UTF-8 and script tags");
        }
        using (var stream=new Chunks(Encoding.UTF8.GetBytes(page+new string('X',100000)),9)) {
            Check(PublicWeb.ReadBounded(stream,true)==page && stream.Position < stream.Length, "skip page remainder");
        }
        using (var stream=new Chunks(Encoding.UTF8.GetBytes(page+text),1))
            Check(PublicWeb.ReadBounded(stream,false)==page+text, "IP response read to EOF");
        foreach (bool radar in new[] {false,true}) {
            int limit=radar ? 1048576 : 65536;
            string full=new string('a',limit-3)+"中";
            using (var stream=new Chunks(Encoding.UTF8.GetBytes(full),8192))
                Check(PublicWeb.ReadBounded(stream,radar)==full, "exact byte limit");
            bool limited=false, invalid=false;
            using (var stream=new Chunks(Encoding.UTF8.GetBytes(full+"!"),8192)) {
                try { PublicWeb.ReadBounded(stream,radar); }
                catch (InvalidDataException) { limited=true; }
            }
            Check(limited, "reject one byte over");
            using (var stream=new Chunks(new byte[] {0xe4,0xb8},1)) {
                try { PublicWeb.ReadBounded(stream,radar); }
                catch (DecoderFallbackException) { invalid=true; }
            }
            Check(invalid, "truncated UTF-8");
        }
    }

    static void Manual(){
        var minute=new SamplingGate(Minute);
        Check(minute.Take(0)&&!minute.CanForce(14999)&&minute.CanForce(15000),"manual cooldown");
        Check(minute.Take(15000,true)&&!minute.Take(60000)&&minute.Take(75000),"phase restarts from manual activity read");
        int r=0,i=0;
        var pref=new Appearance();
        var feeds=new MonitorFeeds(delegate{Interlocked.Increment(ref r);return new RadarData();},
            delegate{Interlocked.Increment(ref i);return new IpData{Address="192.0.2.15"};});
        Check(feeds.Tick(pref,0)&&!feeds.CanForce(pref,20000),"no manual overlap");
        Check(SpinWait.SpinUntil(delegate{feeds.Tick(pref,0);return !feeds.Radar.Busy&&!feeds.Ip.Busy;},5000),"initial done");
        Check(!feeds.CanForce(pref,14999)&&!feeds.Tick(pref,1000,true)&&r==1&&i==1,"no rapid clicks");
        Check(feeds.CanForce(pref,15000)&&feeds.Tick(pref,15000,true),"one explicit manual refresh");
        Check(SpinWait.SpinUntil(delegate{feeds.Tick(pref,15000);return !feeds.Radar.Busy&&!feeds.Ip.Busy;},5000),"manual done");
        Check(!feeds.Tick(pref,HalfHour)&&r==2&&i==2,"manual moves both schedules");
        pref.Ip=false;feeds.Tick(pref,HalfHour+1);
        Check(feeds.Ip.Data==null,"clear address when disabled");
        Check(feeds.Tick(pref,HalfHour+15000),"next 30 minute marker");
        Check(SpinWait.SpinUntil(delegate{feeds.Tick(pref,HalfHour+15000);return !feeds.Radar.Busy;},5000),"next done");
        Check(r==3&&i==2,"disabled IP not contacted");
        feeds.Stop();
        using(var started=new ManualResetEventSlim())
        using(var cancelled=new ManualResetEventSlim()){
            var job=new WebSample<string>(true, token=>{
                started.Set();
                if(token.WaitHandle.WaitOne(3500))cancelled.Set();
                return "discarded";
            });
            job.Tick(true,0);
            Check(started.Wait(3500),"cancellable task starts");
            job.Tick(false,20);
            Check(cancelled.Wait(3500)&&!job.Busy && job.Data==null,"close cancels active worker");
        }
    }

    static int Main() {
        Manual();
        Clock();
        SwitchesAndFailures();
        InFlight();
        Reader();
        Console.WriteLine("Sampling checks: " + passed + " passed");
        return 0;
    }
}
