using System;
using System.IO;
using System.Text;
using System.Threading;
using LocalQuota;
internal static class LocalActivityCheck {
    static int checks;
    static void Test(bool pass,string message){if(!pass)throw new Exception(message);checks++;}
    static string Event(DateTime stamp,string total,bool ordinal){
        return "{\"timestamp\":\""+stamp.ToString("o")+"\""+(ordinal?",\"ordinal\":42":"")+
            ",\"type\":\"event_msg\",\"payload\":{\"type\":\"token_count\",\"info\":{\"total_token_usage\":{\"input_tokens\":20,\"total_tokens\":"+total+"}}}}\n";
    }
    static bool Count(string s,long n){
        var b=Encoding.UTF8.GetBytes(s);
        DateTime t;long total;
        return LocalActivity.Count(b,0,b.Length,out t,out total)&&total==n&&t.Kind==DateTimeKind.Utc;
    }
    static bool Poll(LocalActivity a,int steps){
        for(int i=0;i<steps;i++){Thread.Sleep(20);if(a.Tick(ms+=100))return true;}
        return false;
    }
    static long ms;
    static void Main(){
        string s=Event(DateTime.UtcNow,"385",true);
        Test(Count(s,385)&&Count(Event(DateTime.UtcNow,"385",false),385),"valid event");
        Test(!Count(s.Replace("event_msg","response_item"),385),"wrong envelope");
        Test(!Count(s.Replace("token_count","message"),385)&&!Count("other"+s,385),"wrong type");
        Test(!Count(s.Replace("385","3854"),385)&&!Count(s.Replace("385}","385x}"),385),"number");
        var p=new Appearance();
        Test(!p.LocalTokens&&p.Apply(75)&&Appearance.Decode(p.Encode()).LocalTokens,"opt-in");
        var start=DateTime.UtcNow;
        var meter=new ActivityMeter();
        meter.Signal(start);meter.Observe(start.AddSeconds(2),null);
        Test(meter.Active(start.AddSeconds(59))&&!meter.Active(start.AddSeconds(60)),"retention");
        meter.Reset();
        Test(!meter.Active(start.AddSeconds(10)),"off");
        string folder=Path.GetFullPath(Path.Combine("work",Guid.NewGuid().ToString("N")));
        string day=Path.Combine(folder,"2026","01","23"),file=Path.Combine(day,"rollout-test.jsonl");
        Directory.CreateDirectory(day);
        try{
            File.WriteAllText(file,Event(DateTime.UtcNow.AddHours(-1),"50",true));
            using(var watcher=new LocalActivity(folder)){
                Test(watcher.Ready,"watcher");
                File.AppendAllText(file,Event(DateTime.UtcNow,"50",true));
                Test(!Poll(watcher,18),"old and unchanged");
                File.AppendAllText(file,Event(DateTime.UtcNow,"51",true).TrimEnd());
                Test(!Poll(watcher,18),"partial");
                File.AppendAllText(file,"\n");
                Test(Poll(watcher,140),"completed");
                File.AppendAllText(file,Event(DateTime.UtcNow,"51",false));
                Test(!Poll(watcher,18),"duplicate");
                File.AppendAllText(file,Event(DateTime.UtcNow,"76",false));
                Test(Poll(watcher,140),"second increase");
                watcher.Dispose();Test(!watcher.Ready,"disposed");
            }
        }finally{
            File.Delete(file);Directory.Delete(day);Directory.Delete(Path.GetDirectoryName(day));
            Directory.Delete(Path.Combine(folder,"2026"));Directory.Delete(folder);
        }
        Console.WriteLine("Local activity checks: "+checks+" passed");
    }
}
