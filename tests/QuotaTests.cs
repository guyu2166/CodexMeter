using System;
using System.IO;
using System.Runtime.Serialization;
using System.Globalization;
using LocalQuota;

// Offline inputs only. No process startup, credentials or network calls.
internal static class QuotaTests {
  static int passed,failed;
  static long Unix(DateTime value) {
    return (long)(value-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;
  }
  static string Row(string used,string duration,string reset) {
    return "{\"usedPercent\":"+used+",\"windowDurationMins\":"+duration+",\"resetsAt\":"+reset+"}";
  }
  static string Bucket(string id,string primary,string secondary) {
    return "{\"limitId\":\""+id+"\",\"primary\":"+primary+",\"secondary\":"+secondary+"}";
  }
  static string Env(string fields) {
    return "{\"id\":2,\"result\":{"+fields+"}}";
  }
  static string Single(string primary,string secondary="null") {
    return Env("\"rateLimits\":"+Bucket("codex", primary, secondary));
  }
  static Reading Decode(string raw) {
    return Reading.From(Cli.Parse(raw));
  }
  static WindowQuota Only(string raw) {
    var x=Decode(raw);
    if(x.Rows.Length!=1) throw new Exception("Expected one row.");
    return x.Rows[0];
  }
  static bool Reject(string raw) {
    try { Decode(raw); return false; }
    catch(InvalidDataException) { return true; }
    catch(SerializationException) { return true; }
  }
  static void Check(string title,Func<bool> test) {
    try {
      if(!test()) throw new Exception("unexpected result");
      Console.WriteLine("PASS "+title); passed++;
    } catch(Exception e) {
      Console.WriteLine("FAIL "+title+" "+e.GetType().Name+" "+e.Message); failed++;
    }
  }
  static int Main() {
    DateTime f=new DateTime(2035,6,10,12,34,56,DateTimeKind.Utc);
    string reset=Unix(f).ToString(CultureInfo.InvariantCulture);
    string week=Row("27","10080",reset), five=Row("66","300",reset);
    string bad=Row("-1","300",reset);
    string valid=Bucket("codex",week,"null");
    string other=Bucket("codex_other",Row("2","10080",reset),"null");
    Check("primary weekly alone",()=>{var q=Only(Single(week));return q.Label=="周" && q.Left==73 && q.Percent=="73%";});
    Check("secondary weekly alone",()=>Only(Single("null",week)).Label=="周");
    Check("five hour alone",()=>{var q=Only(Single(five));return q.Label=="5h" && q.Left==34;});
    Check("weekly primary and five secondary",()=>{var x=Decode(Single(week,five));return x.Rows.Length==2 && x.Rows[0].Left==73 && x.Rows[1].Left==34;});
    Check("five primary and weekly secondary",()=>{var x=Decode(Single(five,week));return x.Rows.Length==2 && x.Rows[0].Left==73 && x.Rows[1].Left==34;});
    Check("map wins over other default",()=>Only(Env("\"rateLimits\":"+other+",\"rateLimitsByLimitId\":{\"codex_other\":"+other+",\"codex\":"+valid+"}")).Left==73);
    Check("map wins over conflicting legacy value",()=>Only(Env("\"rateLimits\":"+Bucket("codex",five,"null")+",\"rateLimitsByLimitId\":{\"codex\":"+valid+"}")).Left==73);
    Check("map only",()=>Only(Env("\"rateLimitsByLimitId\":{\"codex\":"+valid+"}")).Left==73);
    Check("legacy no limitId",()=>Only(Env("\"rateLimits\":{\"primary\":"+week+"}")).Left==73);
    Check("legacy null map",()=>Only(Env("\"rateLimits\":"+valid+",\"rateLimitsByLimitId\":null")).Left==73);
    Check("other bucket excluded",()=>Reject(Env("\"rateLimits\":"+other+",\"rateLimitsByLimitId\":{\"codex_other\":"+other+"}")));
    Check("inconsistent bucket excluded",()=>Reject(Env("\"rateLimitsByLimitId\":{\"codex\":"+other+"}")));
    Check("no result",()=>Reject("{\"id\":2}"));
    Check("JSON-RPC error",()=>Reject("{\"id\":2,\"error\":{\"code\":-32602}}"));
    Check("both windows absent",()=>Reject(Single("null")));
    Check("missing usage",()=>Reject(Single("{\"windowDurationMins\":300}")));
    Check("null usage",()=>Reject(Single(Row("null","300",reset))));
    Check("negative usage",()=>Reject(Single(bad)));
    Check("usage above 100",()=>Reject(Single(Row("101","300",reset))));
    Check("negative epoch",()=>Reject(Single(Row("2","300","-25"))));
    Check("millisecond epoch rejected",()=>Reject(Single(Row("2","300","1730947200000"))));
    Check("malformed JSON",()=>Reject("{\"id\":2,\"result\":"));
    Check("empty",()=>Reject(""));
    Check("oversized parser input",()=>Reject(new string(' ',1048577)));
    Check("UTC seconds",()=>{var q=Only(Single(week));return q.Reset==f && q.Reset.Value.Kind==DateTimeKind.Utc;});
    Check("local time display",()=>Only(Single(week)).Time==f.ToLocalTime().ToString("MM/dd HH:mm",CultureInfo.InvariantCulture));
    Check("future not due",()=>!Decode(Single(week,five)).Due);
    Check("one expired row due",()=>Decode(Single(week,Row("8","300","1700000000"))).Due);
    Check("expired does not fabricate recovery",()=>Only(Single(Row("100","300","1700000000"))).Left==0);
    Check("null reset keeps percent",()=>{var q=Only(Single(Row("50","300","null")));return !q.Reset.HasValue && !q.Due && q.Percent=="50%" && q.Time=="时间未返回";});
    Check("unknown duration not forced weekly",()=>Only(Single(Row("26","15",reset))).Label=="15m");
    Check("missing duration not forced weekly",()=>Only(Single(Row("26","null",reset))).Label=="额度");
    Check("hour duration",()=>Only(Single(Row("15","60",reset))).Label=="1h");
    Check("day duration",()=>Only(Single(Row("15","1440",reset))).Label=="1d");
    Check("zero used",()=>Only(Single(Row("0","300",reset))).Percent=="100%");
    Check("full usage",()=>Only(Single(Row("100","300",reset))).Percent=="0%");
    Check("one percent left",()=>Only(Single(Row("99","300",reset))).Percent=="1%");
    Check("fraction below 1 percent",()=>Only(Single(Row("99.5","300",reset))).Percent=="<1%");
    Check("round down",()=>Only(Single(Row("23.6","300",reset))).Percent=="76%");
    Check("summary percentage and time",()=>{var x=Decode(Single(week));return x.Summary.Contains("73%") && x.Summary.Contains(x.Rows[0].Time);});
    Check("retain valid row if companion invalid",()=>Only(Single(bad,week)).Left==73);
    Console.WriteLine("TOTAL="+(passed+failed)+" PASSED="+passed+" FAILED="+failed);
    return failed==0?0:1;
  }
}