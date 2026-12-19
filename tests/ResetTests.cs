using System;
using System.Globalization;
using LocalQuota;

// Synthetic fixtures only. No requests or account access.
internal static class ResetTests {
    static int count;
    static readonly DateTime Now=new DateTime(2026,1,20,12,0,0,DateTimeKind.Utc);
    static void Check(bool condition,string name) {
        if (!condition) throw new Exception("ResetTests failed: "+name);
        count++;
    }
    static string Json(params string[] items) { return "{\"events\":["+String.Join(",",items)+"]}"; }
    static ResetData Read(params string[] items) { return ResetData.Parse(Json(items),Now); }
    static string Event(string id,string stage,string fields="") {
        return "{\"id\":\""+id+"\",\"tool\":\"codex\",\"type\":\"usage_reset\",\"stage\":\""+stage+"\""+fields+"}";
    }
    static string Completed(string id,string time,string fields="") {
        return Event(id,"completed",",\"completedAt\":\""+time+"\""+fields);
    }
    static string Pending(string id,string announcement,string bound="before",string time="2026-01-21T08:00:00+08:00") {
        return Event(id,"scheduled",",\"announcedAt\":\""+announcement+"\",\"global\":false,\"scope\":\"所有付费用户\",\"forecast\":"+
            (time==null?"null":"{\"at\":\""+time+"\",\"bound\":\""+bound+"\"}"));
    }
    public static void Main() {
        string a=Completed("a","2026-01-19T00:00:00Z",",\"announcedAt\":\"2026-01-15T01:00:00Z\",\"occasion\":\"GPT-7 发布\",\"history\":false");
        string b=Completed("b","2026-01-17T15:30:00.123+08:00");
        string c=Completed("c","2026-01-16T02:20:00-05:00",",\"history\":true");
        string d=Completed("d","2026-01-11T01:00:00Z");
        string p=Pending("next","2026-01-20T11:00:00Z");
        string recent=Completed("other","2026-01-20T00:00:00Z");
        var before=System.Threading.Thread.CurrentThread.CurrentCulture;
        try {
            System.Threading.Thread.CurrentThread.CurrentCulture=new CultureInfo("fr-FR");
            var result=Read(p,b,"null",c,a,d,a,Completed("copy","2026-01-19T08:00:00+08:00"),
                recent.Replace("codex","claude-code"),recent.Replace("codex","antigravity"),
                recent.Replace("usage_reset","policy"),recent.Replace("usage_reset","reset_card"),
                recent.Replace("usage_reset","credit_grant"),recent.Replace("completedAt","announcedAt"),
                Completed("future","2026-01-20T12:00:01Z"),Completed("bad","2026-01-20T06:00:00"),
                Completed("bad-date","2026-02-31T06:00:00Z"));
            Check(result!=null && result.History.Length==3,"only three actual resets");
            Check(result.History[0].AtUtc==Now.Date.AddDays(-1) && result.History[0].Occasion=="GPT-7 发布","completion takes priority over announcement");
            Check(result.History[1].AtUtc==Now.Date.AddDays(-3).AddMinutes(450).AddMilliseconds(123),"offset and fraction");
            Check(result.History[2].AtUtc==Now.Date.AddDays(-4).AddMinutes(440),"archived completion");
            Check(!result.History[0].Current(Now) && !result.History[0].Awaiting(Now),"completed is final");
            var pending=result.Pending;
            Check(pending!=null && pending.AtUtc.Value.Kind==DateTimeKind.Utc && pending.AtUtc==Now.AddHours(12),"forecast UTC");
            Check(pending.AnnouncedUtc==Now.AddHours(-1) && pending.Bound=="before" && pending.Scope=="所有付费用户","forecast detail");
            Check(pending.Current(Now) && !pending.Awaiting(Now),"forecast active");
            Check(pending.Current(Now.AddHours(12).AddTicks(-1)) && !pending.Current(Now.AddHours(12)) &&
                !pending.Awaiting(Now.AddHours(12).AddSeconds(1)),"cached forecast expires at deadline");
            Check(!pending.Current(Now.AddDays(7)) && !pending.Awaiting(Now.AddDays(7)),"expire cached forecast");
        } finally { System.Threading.Thread.CurrentThread.CurrentCulture=before; }
        var updated=Read(d,d.Replace("01-11","01-13"),d.Replace("01-11","01-12"));
        Check(updated.History.Length==1 && updated.History[0].AtUtc==Now.Date.AddDays(-7).AddHours(1),"latest duplicate completion by id");
        Check(Read(p.Replace("2026-01-21T08:00:00+08:00","9999-12-31T23:59:59Z")).Pending.AtUtc==null,"reject display overflow");
        Check(Read(a,Completed("bad-year","0001-01-01T00:00:00Z")).History.Length==1,"reject implausible completion year");
        Check(Read(a.Replace("\"id\":\"a\",",""),p.Replace("\"id\":\"next\",","")).Pending!=null,"missing event ids");
        Check(Read(a,b).History.Length==2 && Read(a,b).Pending==null,"no synthesized next date");
        Check(Read(p).History.Length==0,"no invented history");
        Check(Read(p,p.Replace("next","other").Replace("11:00:00","10:00:00")).Pending.AnnouncedUtc==Now.AddHours(-1),"newest announcement");
        Check(Read(a,p.Replace("next","a")).Pending==null,"completed ID");
        Check(Read(a,p,Event("next","cancelled")).Pending==null,"withdrawn ID");
        Check(Read(a,p.Replace("usage_reset","reset_card")).Pending==null,"no credit announcements");
        Check(Read(a,p.Replace("codex","claude-code")).Pending==null,"no other tools");
        Check(Read(a,p.Replace("scheduled","unknown")).Pending==null,"unknown stage");
        Check(Read(a,Pending("new","2026-01-20T12:00:01Z")).Pending==null,"future post");
        Check(Read(a,Pending("old","2026-01-13T12:00:00Z")).Pending==null,"seven-day cutoff");
        Check(Read(a,Pending("old","2026-01-17T12:00:00Z","before","2026-01-18T20:00:00Z")).Pending==null,"superseded");
        // Some rounds finish early, under a separate ID from the announcement.
        var early=Completed("other-id","2026-01-20T11:15:00Z");
        var next=Pending("newer","2026-01-20T11:45:00Z");
        Check(Read(p,a,early).Pending==null && Read(early,p).History.Length==1,"newer completion even before forecast deadline");
        Check(Read(early,p,next).Pending.AnnouncedUtc==Now.AddMinutes(-15),"newer forecast survives completion");
        Check(Read(early,p,Pending("handoff","2026-01-20T11:15:00Z")).Pending!=null,"different round starts exactly at previous completion");
        Check(Read(p,early.Replace("other-id","next")).Pending==null,"same ID confirmed before deadline");
        Check(Read(p,early.Replace("codex","other")).Pending!=null,"unrelated completion cannot hide announcement");
        Check(Read(p,early.Replace("11:15","12:01")).Pending!=null,"future completion cannot hide announcement");
        foreach (string bound in new[]{"at","exact","before","after"}) {
            var due=Pending("due","2026-01-20T11:30:00Z",bound,"2026-01-20T12:00:00Z");
            var fresh=ResetData.Parse(Json(due),Now.AddTicks(-1));
            Check(fresh.Pending!=null && !fresh.Pending.Current(Now),"cached expiry "+bound);
            var expired=Read(due);
            Check(expired!=null && expired.Pending==null && expired.History.Length==0,"deadline is not a completed reset "+bound);
            Check(Read(due,p,a).Pending==null && Read(a,p,due).Pending==null,"do not revive superseded notice "+bound);
            var rolling=due.Replace("scheduled","rolling_out");
            Check(Read(rolling).Pending.Current(Now.AddMinutes(2)) && Read(rolling).History.Length==0,"ongoing after deadline "+bound);
            Check(Read(rolling,Completed("last","2026-01-20T11:50:00Z")).Pending==null,"confirmed reset ends rollout "+bound);
        }
        var noTime=Read(Pending("x","2026-01-19T12:00:00Z","",null).Replace("scheduled","rolling_out")).Pending;
        Check(noTime!=null && !noTime.AtUtc.HasValue && noTime.Stage=="rolling_out","no deadline");
        Check(noTime.Current(Now.AddDays(1)) && !noTime.Awaiting(Now.AddDays(1)),"explicit rollout has no countdown");
        var undated=Read(Pending("x","2026-01-19T12:00:00Z","",null)).Pending;
        Check(!undated.Awaiting(Now) && undated.Awaiting(Now.AddSeconds(1)),"one day without forecast");
        var estimate=Pending("y","2026-01-19T12:01:00Z","around","2026-01-20T11:00:00Z");
        var around=Read(estimate).Pending;
        Check(around.Bound=="around" && around.Current(Now) && !around.Current(Now.AddTicks(1)),"one hour tolerance");
        var afterGrace=ResetData.Parse(Json(a,estimate),Now.AddTicks(1));
        Check(afterGrace.Pending==null && afterGrace.History.Length==1,"after grace confirmed history only");
        Check(!Read(p.Replace("before","invalid")).Pending.AtUtc.HasValue,"ambiguous bound");
        Check(!Read(p.Replace("2026-01-21T08:00:00+08:00","invalid")).Pending.AtUtc.HasValue,"invalid forecast");
        Check(Read(p.Replace("所有付费用户","<script>")).Pending.Scope=="","markup");
        Check(Read(p.Replace("所有付费用户","\\u202Eabc")).Pending.Scope=="","bidirectional override");
        Check(Read(p.Replace("所有付费用户",new string('a',80))).Pending.Scope=="","oversized caption");
        string json=Json(a,b,p);
        Check(ResetData.Parse("\uFEFF"+json+"\n",Now)!=null,"BOM and whitespace");
        foreach (string bad in new[]{ null,"","  ","{}","[]","<html>",json+"{}",json+" trailing",
            json.Substring(0,json.Length-2),json.Substring(0,json.Length-1),"{\"events\":null}",
            "{\"events\":1}",Json("null"),Json(Event("x","completed")),Json(a.Replace("usage_reset","policy")),
            json+new string(' ',2097152),new string('{',32)+new string('}',32) })
            Check(ResetData.Parse(bad,Now)==null,"malformed or unavailable feed "+count);
        Console.WriteLine("Reset checks: "+count+" passed");
    }
}
