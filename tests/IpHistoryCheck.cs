using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using LocalQuota;

// Offline fixtures only. Never touch the real settings or region history.
internal static class IpHistoryCheck {
    static readonly DateTime Start=new DateTime(2026,12,31,15,58,0,DateTimeKind.Utc);
    static int checks;
    static void Check(bool ok,string test){
        if(!ok)throw new InvalidOperationException("IP region check failed: "+test);
        checks++;
    }
    static IpData Parse(string field){
        return IpData.Parse("{\"ip\":\"192.0.2.10\",\"fraudScore\":16"+field+"}");
    }
    static void ParseChecks(){
        Check(Parse(",\"countryCode\":\"jp\"").CountryCode=="JP","case normalization");
        Check(IpData.Parse("{\"ip\":\"2001:db8::10\",\"countryCode\":\"TW\"}").CountryCode=="TW","IPv6");
        foreach(string suffix in new[]{"",",\"country\":\"Japan\"",",\"extra\":{\"countryCode\":\"JP\"}",
            ",\"countryCode\":null",",\"countryCode\":\"XX\"",",\"countryCode\":\"ZZ\"",
            ",\"countryCode\":123",",\"countryCode\":{}",",\"countryCode\":[\"JP\"]",
            ",\"countryCode\":\"JPN\"",",\"countryCode\":\"ＣＮ\"",",\"countryCode\":\"J\\n\""}){
            var data=Parse(suffix);
            Check(data.CountryCode==null&&data.Risk==16&&data.Purity==84&&data.Address=="192.0.2.10","invalid or absent region");
        }
        Check(IpRegionHistory.Name("JP")=="日本"&&IpRegionHistory.Name("TW")=="台湾"&&
            IpRegionHistory.Name("US")=="美国"&&IpRegionHistory.Name("HK")=="香港"&&
            IpRegionHistory.Name("SG")=="新加坡"&&IpRegionHistory.Name("KR")=="韩国","region names");
        Check(IpRegionHistory.Name("is")=="IS"&&IpRegionHistory.Name(null)=="未知","fallback names");
    }
    static void Hours(){
        var h=new IpRegionHistory(null);
        Check(!h.Alert(Start,"JP")&&h.Summary(Start)=="等待地区样本","empty baseline");
        foreach(string code in new[]{null,"","USA","XX","台北"," u","J\n","?!"})h.Observe(Start,code);
        Check(h.Summary(Start)=="等待地区样本","invalid codes never consume the hour");
        h.Observe(Start,"jp");
        h.Observe(Start.AddMinutes(1),"TW");
        Check(h.Summary(Start)=="常用 日本 · 1/1"&&h.Alert(Start,"TW")&&!h.Alert(Start,"JP"),"first observation remains, live alert can recover");
        Check(!h.Alert(Start,null)&&!h.Alert(Start,"ZZ"),"unknown current code suppresses alert");
        DateTime next=Start.AddMinutes(2);
        h.Observe(next,"US");
        Check(h.Summary(next)=="常用 美国 · 1/2"&&h.Alert(next,"JP"),"new hour across Beijing New Year");
        for(int i=1;i<60;i++)h.Observe(next.AddMinutes(i),"TW");
        Check(h.Summary(next.AddMinutes(59))=="常用 美国 · 1/2","manual and scheduled repeats have no extra weight");
        h.Observe(next.AddHours(1),"US");
        h.Observe(next.AddHours(2),"JP");
        Check(h.Summary(next.AddHours(2))=="常用 日本 · 2/4","latest occurrence among tied modes");
        Check(h.Summary(next.AddHours(22))=="常用 日本 · 2/4","oldest hour still included");
        Check(h.Summary(next.AddHours(23))=="常用 美国 · 2/3","expire oldest at natural hour boundary");
        Check(!h.Alert(next.AddHours(26),"TW")&&h.Summary(next.AddHours(26))=="等待地区样本","all hours expired");
        h.Observe(next.AddHours(26),"TW");
        Check(h.Summary(next.AddHours(26))=="常用 台湾 · 1/1","new baseline");
    }
    static void Persist(string file){
        var h=new IpRegionHistory(file);
        for(int i=0;i<24;i++)h.Observe(Start.AddHours(i),i<10?"JP":i<18?"TW":"US");
        var t=Start.AddHours(23);
        Check(h.Summary(t)=="常用 日本 · 10/24"&&h.Alert(t,"US")&&!h.Alert(t,"JP"),"plurality, not absolute majority");
        string[] rows=File.ReadAllLines(file);
        Check(rows.Length==25&&rows[0]=="CodexMeter.IPRegions.1"&&rows[1]=="2026123123 JP"&&rows[2]=="2027010100 JP",
            "Beijing hours on disk");
        foreach(string row in new ArraySegment<string>(rows,1,24))
            Check(System.Text.RegularExpressions.Regex.IsMatch(row,@"^[0-9]{10} [A-Z]{2}$"),"no raw IP or minute");
        string original=File.ReadAllText(file);
        h=new IpRegionHistory(file);
        h.Observe(t.AddMinutes(1),"TW");
        Check(h.Summary(t)=="常用 日本 · 10/24"&&File.ReadAllText(file)==original,"restart and no duplicates");
        h.Observe(t.AddHours(1),"TW");
        Check(h.Summary(t.AddHours(1))=="常用 台湾 · 9/24"&&File.ReadAllLines(file).Length==25,"rolling bound and tied winner");
        h=new IpRegionHistory(file);
        Check(h.Summary(Start.AddHours(2))=="常用 日本 · 2/2","discard future records after clock rollback");
        Check(new IpRegionHistory(file).Summary(t)=="常用 日本 · 2/2","future records pruned from disk");
        Check(new IpRegionHistory(file).Summary(t.AddHours(3))=="等待地区样本","expired disk records pruned");
        Check(h.Clear()&&!File.Exists(file)&&h.Summary(t)=="等待地区样本","user clear");
        Check(h.Clear()&&!File.Exists(file),"clearing an absent file is idempotent");
        File.WriteAllText(file,"CodexMeter.IPRegions.1\r\n2026123123 JP\r\n2026123123 TW\r\n"+
            "2026123124 SG\r\n2027010100 ZZ\r\n2027010101 HK\r\n",Encoding.ASCII);
        h=new IpRegionHistory(file);
        Check(h.Summary(Start.AddHours(1))=="常用 日本 · 1/1","skip duplicates, invalid hours, unknown codes and future samples");
        Check(h.Clear(),"clear after pruning");
    }
    static void ClearFailures(string file){
        var h=new IpRegionHistory(file);
        h.Observe(Start,"JP");
        string original=File.ReadAllText(file);
        using(var locked=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.None))
            Check(!h.Clear()&&h.Summary(Start)=="等待地区样本","exclusive lock reported, memory cleared");
        Check(File.ReadAllText(file)==original,"locked file intact");
        var attributes=File.GetAttributes(file);
        try{
            File.SetAttributes(file,attributes|FileAttributes.ReadOnly);
            Check(!h.Clear()&&File.ReadAllText(file)==original,"read-only file preserved and reported");
        }finally{if(File.Exists(file))File.SetAttributes(file,attributes);}
        Check(h.Clear()&&!File.Exists(file),"retry after unlocking");
        Check(!new IpRegionHistory(@"\\invalid.example\share\ip-regions.txt").Clear(),"non-local path refused");
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern bool CreateHardLinkW(string name,string target,IntPtr attributes);
    static void Protected(string file,string link){
        var h=new IpRegionHistory(file);
        h.Observe(Start,"TW");
        foreach(string original in new[]{"","unrelated data\r\n","2026123123 JP\r\n",
            "CodexMeter.IPRegions.1\r\nnot a history\r\n",new string('Z',4096)}){
            File.WriteAllText(file,original,Encoding.ASCII);
            h.Observe(Start.AddHours(1),"JP");
            Check(!h.Clear()&&File.Exists(file)&&File.ReadAllText(file)==original,"do not alter unfamiliar files");
            h=new IpRegionHistory(file);
            h.Observe(Start,"US");
            Check(h.Summary(Start)=="常用 美国 · 1/1","memory fallback");
            Check(!h.Clear()&&File.Exists(file)&&File.ReadAllText(file)==original,"protect on fresh start");
        }
        File.Delete(file);
        h=new IpRegionHistory(file);h.Observe(Start,"JP");
        if(CreateHardLinkW(link,file,IntPtr.Zero)){
            string original=File.ReadAllText(file);
            h=new IpRegionHistory(link);
            Check(h.Summary(Start)=="等待地区样本","skip multiply linked file");
            h.Observe(Start.AddHours(1),"US");
            Check(!h.Clear()&&File.Exists(link)&&File.ReadAllText(file)==original,"no write through hardlink");
            File.Delete(link);
        }
        new IpRegionHistory(file).Clear();
    }
    static int Main(){
        string dir=Path.Combine(Path.GetTempPath(),"test-regions-"+Guid.NewGuid().ToString("N"));
        string file=Path.Combine(dir,"ip-regions.txt"),link=Path.Combine(dir,"link.txt");
        Directory.CreateDirectory(dir);
        try{
            ParseChecks();
            Hours();
            Persist(file);
            ClearFailures(file);
            Protected(file,link);
            Console.WriteLine("IP region history checks: {0} passed",checks);
            return 0;
        }catch(Exception ex){
            Console.Error.WriteLine(ex.ToString());
            return 1;
        }finally{
            if(File.Exists(link))File.Delete(link);
            if(File.Exists(file))File.Delete(file);
            Directory.Delete(dir);
        }
    }
}
