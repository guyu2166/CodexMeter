using System;
using System.Globalization;
using LocalQuota;

// Synthetic data only. This test never connects to the station.
internal static class RadarTests {
    static int checks;
    static void Check(bool condition,string name) {
        if (!condition) throw new Exception("RadarTests failed: "+name);
        checks++;
    }

    static string Entry(string model,string effort,string score,string extra="") {
        return "{\"model\":\""+model+"\",\"effort\":\""+effort+"\",\"score150\":"+score+extra+"}";
    }
    static string Json(string rows,string date="2026-01-05T12:34:56.009876+08:00") {
        return "{\"scores\":{\"rows\":["+rows+"],\"author_test_interval\":{\"completed_at\":\""+date+"\"}}}";
    }

    public static void Main() {
        string first=Entry("gpt-7-example","ultra","98.345",",\"score_display\":\"98.34\",\"cost_usd\":2.1,\"model_elapsed_seconds\":150");
        string last=Entry("gpt-7-example","LoW","0");
        string best=Entry("gpt-7.1-demo","persistent","150");
        string json=Json(first+","+last+","+best);
        string tag="<script type=\"application/json\" id=\"home-overview-data\">";
        string html="<!doctype html><script>ignored()</script>"+tag+json+"</script>";
        var before=System.Threading.Thread.CurrentThread.CurrentCulture;
        try {
            System.Threading.Thread.CurrentThread.CurrentCulture=new CultureInfo("fr-FR");
            var result=RadarData.Parse(html);
            Check(result!=null && result.Rows.Length==2,"read embedded scores");
            Check(result.AsOfUtc.Value.Kind==DateTimeKind.Utc &&
                result.AsOfUtc.Value.ToString("yyyy-MM-dd HH:mm:ss.ffffff",CultureInfo.InvariantCulture)=="2026-01-05 04:34:56.009876","timestamp conversion");
            Check(result.Rows[0].Name=="GPT-7.1 Demo" && result.Rows[0].Cells[0].Score==150,"model label, descending order, upper bound");
            var row=result.Rows[1];
            Check(Math.Abs(row.Average.Value-49.1725)<1e-9,"raw mean excludes missing levels and includes zero");
            Check(row.Cells[1].Score==98.34,"preserve station rounding independent of locale");
            Check(row.Cells[1].Cost==2.1 && row.Cells[1].Minutes==2.5,"USD and seconds to minutes");
            Check(row.Cells[6].Score==0 && !row.Cells[6].Cost.HasValue && !row.Cells[6].Minutes.HasValue,"zero score with absent fields");
            Check(row.Cells.Length==7 && row.Cells[0]==null && row.Cells[2]==null,"missing effort remains null");
        } finally { System.Threading.Thread.CurrentThread.CurrentCulture=before; }

        Check(RadarData.Parse("\uFEFF"+json)!=null,"standalone JSON with BOM");
        Check(RadarData.Parse(tag.Replace('"','\'')+json+"</script>")!=null,"single-quote attributes");
        Check(RadarData.Parse(tag+json)==null,"truncated HTML");
        Check(RadarData.Parse(html.Replace("home-overview-data","unrelated"))==null,"unrelated script");
        Check(RadarData.Parse(html.Replace("application/json","text/javascript"))==null,"script type");
        Check(RadarData.Parse(html.Replace("score150","score100"))==null,"unexpected scoring scale");
        Check(RadarData.Parse(Json(first+","+first))==null,"ambiguous duplicate effort");
        Check(RadarData.Parse(Json("null,"+best+",null")).Rows.Length==1,"missing entries");
        Check(RadarData.Parse(Json(Entry("gpt-x","high","100",",\"score_display\":\"0\",\"cost_usd\":-1,\"model_elapsed_seconds\":-1"))).Rows[0].Cells[4].Score==100,"reject inconsistent display");
        var missing=RadarData.Parse(Json(Entry("gpt-x","medIum","100",",\"cost_usd\":-1,\"model_elapsed_seconds\":-1"),"unavailable"));
        Check(!missing.AsOfUtc.HasValue && !missing.Rows[0].Cells[5].Cost.HasValue && !missing.Rows[0].Cells[5].Minutes.HasValue,"optional fields");
        Check(RadarData.Parse(Json(Entry("gpt-x","max","125",",\"cost_usd\":0,\"model_elapsed_seconds\":0"))).Rows[0].Cells[2].Cost==0,"free cost");
        var levels=new[]{"persistent","ultra","max","xhigh","high","medium","low"};
        var entries=new string[levels.Length];
        for (int i=0;i<entries.Length;i++) entries[i]=Entry("gpt-8",levels[i],(10+i).ToString(CultureInfo.InvariantCulture));
        var all=RadarData.Parse(Json(String.Join(",",entries))).Rows[0];
        for (int i=0;i<entries.Length;i++) Check(all.Cells[i].Score==10+i,"effort "+levels[i]);
        foreach (var value in new[]{null,""," \n","[]","{}","{\"scores\":", "<!doctype html>",Json(""),
            Json(Entry("gpt-x","other","100")),Json(Entry("<tag>","xhigh","100")),Json(Entry("gpt-x\\n","xhigh","100")),
            Json(Entry("gpt-x","low","-0.5")),Json(Entry("gpt-x","low","150.01")),Json(Entry("gpt-x","low","null")),
            Json(Entry("gpt-x","low","1e500")),Json(Entry("gpt-x","low","\"bad\"")),
            json.Substring(0,json.Length-1),json+"{}",json+" extra", Json(first)+new string(' ',524289),new string(' ',4194305)+html})
            Check(RadarData.Parse(value)==null,"reject unusable input "+checks);
        Console.WriteLine("Radar checks: "+checks+" passed");
    }
}

