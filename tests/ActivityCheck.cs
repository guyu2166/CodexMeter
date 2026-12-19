using System;
using System.IO;
using System.Runtime.Serialization;
using LocalQuota;

// Synthetic UTC timestamps and responses only. No CLI process, accounts or timers.
internal static class ActivityCheck {
    static readonly DateTime Start = new DateTime(2035, 12, 31, 23, 59, 30, DateTimeKind.Utc);
    static int checks;

    static void Check(bool ok, string name) {
        if (!ok) throw new InvalidOperationException(name);
        ++checks;
    }

    static void Sample(ActivityMeter meter, DateTime at, long? total, bool expected, string name) {
        meter.Observe(at, total);
        Check(meter.Active(at) == expected, name);
    }

    static void Usage() {
        var m = new ActivityMeter();
        Check(!m.Active(Start), "no samples");
        Sample(m, Start, 0, false, "zero baseline");
        Sample(m, Start.AddMinutes(1), 1, true, "one token across UTC midnight");
        Sample(m, Start.AddMinutes(2), 1, false, "unchanged counter dims the lamp");
        Sample(m, Start.AddMinutes(3), 9007199254740992L, true, "large increase");
        Sample(m, Start.AddMinutes(4), 9007199254740993L, true, "one token above double precision");
        Sample(m, Start.AddMinutes(5), long.MaxValue, true, "maximum counter");
        Sample(m, Start.AddMinutes(6), 7, false, "counter decreased");
        Sample(m, Start.AddMinutes(7), 8, true, "new baseline after decrease");
        m.Reset();
        Check(!m.Active(Start.AddMinutes(7)), "reset clears previous activity");
        Sample(m, Start.AddMinutes(8), 999, false, "first sample after reset");
        Sample(m, Start.AddMinutes(9), 1000, true, "second sample after reset");
    }

    static void Timing() {
        var m = new ActivityMeter();
        Sample(m, Start, 20, false, "initial nonzero total");
        Sample(m, Start, 21, false, "two samples at identical instant");
        Sample(m, Start.AddTicks(1), 22, true, "positive subsecond interval");
        DateTime t = Start.AddTicks(1).AddSeconds(90);
        Sample(m, t, 23, true, "90 second sample boundary");
        Check(m.Active(t.AddSeconds(90)), "still active at age 90 seconds");
        Check(!m.Active(t.AddSeconds(90).AddTicks(1)), "stale one tick after boundary");
        t = t.AddSeconds(90).AddTicks(1);
        Sample(m, t, 24, false, "sample gap over 90 seconds");
        Sample(m, t.AddSeconds(60), 25, true, "short gap after long gap");
        t = t.AddHours(2);
        Sample(m, t, 600, false, "resume after sleep");
        Sample(m, t.AddMinutes(1), 610, true, "normal interval after sleep");
        Check(!m.Active(t), "clock earlier than latest sample");
        Sample(m, t, 620, false, "backward clock despite increasing total");
    }

    static void Missing(long? invalid, string name) {
        var m = new ActivityMeter();
        Sample(m, Start, 10, false, name + " baseline");
        Sample(m, Start.AddMinutes(1), 15, true, name + " active before error");
        Sample(m, Start.AddMinutes(2), invalid, false, name + " clears activity");
        // Keep the valid samples closer than 90 seconds so a retained baseline would be caught.
        Sample(m, Start.AddSeconds(135), 50, false, name + " requires fresh baseline");
        Sample(m, Start.AddSeconds(195), 51, true, name + " second valid reading");
    }

    static WindowQuota Window(double used, int? duration=300, int? resetMinutes=60) {
        var epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
        return new WindowQuota{Used=used, Duration=duration,
            Seconds=resetMinutes.HasValue?(long?)(Start.AddMinutes(resetMinutes.Value)-epoch).TotalSeconds:null};
    }

    static void Windows() {
        var m=new ActivityMeter();
        m.Observe(Start,10,new Reading(Window(12),Window(30,10080,1500)));
        Check(!m.Active(Start)&&!m.Comparable,"first dual signal is a baseline");
        var t=Start.AddMinutes(1);
        m.Observe(t,10,new Reading(Window(30,10080,1500),Window(12.01)));
        Check(m.Active(t)&&m.Comparable,"fractional quota increase, unchanged total, reversed rows");
        t=t.AddMinutes(1);
        m.Observe(t,11,new Reading(Window(12.01),Window(30,10080,1500)));
        Check(m.Active(t),"flat quota cannot hide token rise");
        t=t.AddMinutes(1);
        m.Observe(t,null,new Reading(Window(31,10080,1500)));
        Check(m.Active(t)&&m.Available(t),"weekly growth without token reply");
        t=t.AddMinutes(1);
        m.Observe(t,null,new Reading(Window(31,10080,1500)));
        Check(!m.Active(t)&&m.Comparable,"flat weekly quota dims the lamp");
        t=t.AddMinutes(1);
        m.Observe(t,99,new Reading(Window(33,10080,1600)));
        Check(!m.Active(t)&&!m.Comparable,"different reset and missing prior total");
        t=t.AddMinutes(1);
        m.Observe(t,100,new Reading(Window(34,10080,1600)));
        Check(m.Active(t),"simultaneous growth");
        m.Reset();
        Check(!m.Available(t)&&!m.Active(t),"clear both sources");

        foreach(var pair in new[]{
            new[]{Window(1),Window(2,10080)},
            new[]{Window(1),Window(2,300,120)},
            new[]{Window(1,null),Window(2,null)},
            new[]{Window(1,0),Window(2,0)},
            new[]{Window(1,300,null),Window(2,300,null)},
            new[]{Window(1,300,1),Window(2,300,1)},
            new[]{Window(1),Window(101)},
            new[]{Window(1),Window(double.NaN)},
            new[]{Window(2),Window(1)}
        }){
            m.Reset();
            m.Observe(Start,null,new Reading(pair[0]));
            m.Observe(Start.AddMinutes(1),null,new Reading(pair[1]));
            Check(!m.Active(Start.AddMinutes(1))&&!m.Comparable,"invalid or mismatched windows");
        }
        m.Reset();
        m.Observe(Start,null,new Reading(Window(1),Window(2)));
        m.Observe(Start.AddMinutes(1),null,new Reading(Window(2)));
        Check(!m.Active(Start.AddMinutes(1)),"ambiguous duplicate cannot create a rise");
        m.Observe(Start.AddSeconds(151),null,new Reading(Window(3)));
        Check(!m.Active(Start.AddSeconds(151)),"long gap invalidates quota baseline");
        m.Reset();
        m.Observe(Start,null,new Reading(Window(1,300,2)));
        m.Observe(Start.AddMinutes(1),null,new Reading(Window(2,300,2)));
        Check(m.Active(Start.AddSeconds(119))&&!m.Active(Start.AddSeconds(120)),
              "quota-only activity stops at reset");
        m.Reset();
        m.Observe(Start,null,new Reading(Window(1,300,1)));
        m.Observe(Start.AddSeconds(59),null,new Reading(Window(2,300,1)),Start.AddSeconds(60));
        Check(!m.Active(Start.AddSeconds(60))&&!m.Available(Start.AddSeconds(60)),
              "quota expired while awaiting usage reply");
        m.Signal(Start.AddSeconds(61));
        m.Observe(Start.AddSeconds(62),null,null);
        Check(m.Active(Start.AddSeconds(120))&&!m.Active(Start.AddSeconds(121)),
              "account failure leaves independent local event intact");
    }

    static long? Total(string response) {
        var reply = Cli.Parse(response);
        if (reply == null || reply.Error != null || reply.Result == null || reply.Result.Summary == null)
            return null;
        return reply.Result.Summary.Total;
    }

    static string UsageReply(string value) {
        return "{\"id\":4,\"result\":{\"summary\":{\"lifetimeTokens\":" + value +
            ",\"peakDailyTokens\":500},\"dailyUsageBuckets\":[{\"tokens\":123,\"startDate\":\"2035-12-31\"}]}}";
    }

    static bool Rejected(string raw) {
        try { return !Total(raw).HasValue; }
        catch (InvalidDataException) { return true; }
        catch (SerializationException) { return true; }
        catch (FormatException) { return true; }
        catch (OverflowException) { return true; }
    }

    static void Parsing() {
        Check(Total(UsageReply("0")) == 0, "valid zero counter");
        Check(Total(UsageReply("9007199254740993")) == 9007199254740993L, "exact Int64 JSON");
        Check(Total(UsageReply("9223372036854775807")) == long.MaxValue, "maximum Int64 JSON");
        Check(!Total(UsageReply("null")).HasValue, "null counter despite daily tokens");
        Check(!Total("{\"result\":{\"summary\":{\"peakDailyTokens\":7}}}").HasValue, "no lifetime metric");
        Check(!Total("{\"result\":{\"summary\":null}}").HasValue, "null summary");
        Check(!Total("{\"result\":{\"rateLimits\":{\"primary\":{\"usedPercent\":8}}}}").HasValue, "quota only response");
        Check(!Total("{\"id\":4,\"error\":{\"code\":-32601}}").HasValue, "unsupported usage RPC");
        Check(Rejected(UsageReply("9223372036854775808")), "Int64 overflow");
        Check(Rejected(UsageReply("\"invalid\"")), "non-numeric counter");
        Check(Rejected("{\"id\":4,\"result\":"), "incomplete response");
        var m = new ActivityMeter();
        Sample(m, Start, Total(UsageReply("100")), false, "decoded baseline");
        Sample(m, Start.AddMinutes(1), Total(UsageReply("101")), true, "decoded increase");
        Sample(m, Start.AddMinutes(2), Total(UsageReply("null")), false, "missing decoded counter");
    }

    // Exercise the same state transition used by the taskbar, tray and open hover panel.
    static void Indicators() {
        var p=new Appearance();
        var history=new IpRegionHistory(null);
        var usage=new ActivityMeter();
        DateTime t=Start.AddMinutes(10);
        history.ObserveAddress(Start,"192.0.2.1");
        Check(!Manager.SetIndicators(p,usage,history,Start),"first address stays dark");
        usage.Signal(t.AddSeconds(-1));
        Check(Manager.SetIndicators(p,usage,history,t.AddSeconds(-1))&&p.Consuming&&!p.IpAlert,
              "usage alone");
        history.ObserveAddress(t,"192.0.2.2");
        Check(Manager.SetIndicators(p,usage,history,t)&&p.Consuming&&p.IpAlert,
              "both lamps light, no region needed");
        for(int i=1;i<59*4;i++)
            Check(!Manager.SetIndicators(p,usage,history,t.AddMilliseconds(250*i))&&p.Consuming&&p.IpAlert,
                  "no periodic brightness change or redraw");
        Check(Manager.SetIndicators(p,usage,history,t.AddSeconds(59))&&!p.Consuming&&p.IpAlert,
              "local activity ends independently");
        p.IpLamp=false;
        Check(Manager.SetIndicators(p,usage,history,t.AddMinutes(1))&&!p.IpAlert,"IP lamp disabled");
        p.IpLamp=true;
        Check(Manager.SetIndicators(p,usage,history,t.AddMinutes(2))&&p.IpAlert,"remaining IP interval restored");
        var deadline=t.AddHours(8);
        Check(!Manager.SetIndicators(p,usage,history,deadline.AddTicks(-1))&&p.IpAlert,"no extra IP polling");
        Check(Manager.SetIndicators(p,usage,history,deadline)&&!p.IpAlert&&!p.Consuming,
              "expire without new IP sample");
        usage.Signal(deadline);
        p.Dot=false;
        Check(!Manager.SetIndicators(p,usage,history,deadline)&&!p.Consuming,"usage disabled");
    }

    static int Main() {
        try {
            Usage();
            Timing();
            Indicators();
            Windows();
            Missing(null, "null");
            Missing(-1, "negative");
            Missing(long.MinValue, "minimum Int64");
            Parsing();
            Console.WriteLine("Activity checks: {0} passed", checks);
            return 0;
        } catch (Exception ex) {
            Console.Error.WriteLine("ActivityCheck failed after {0} checks: {1}", checks, ex.Message);
            return 1;
        }
    }
}
