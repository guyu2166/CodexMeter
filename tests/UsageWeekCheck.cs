using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using LocalQuota;

// Synthetic local sessions only. Never open the user's session directory.
internal static class UsageWeekCheck {
    static readonly DateTime Now=new DateTime(2024,1,15,17,35,0,DateTimeKind.Local);
    static readonly DateTime First=Now.Date.AddDays(-6);
    static readonly Encoding Utf8=new UTF8Encoding(false);
    static int checks;
    static void Check(bool ok,string name){
        if(!ok)throw new InvalidOperationException(name);
        checks++;
    }
    static string Event(DateTime when,string text,bool ordinal=true){
        string stamp=when.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'",CultureInfo.InvariantCulture);
        return "{\"timestamp\":\""+stamp+"\","+(ordinal?"\"ordinal\":132,":"")+
            "\"type\":\"event_msg\",\"payload\":{\"type\":\""+text+"}}\n";
    }
    static string TaskAt(DateTime when,bool ordinal=true){return Event(when,"task_started\",\"turn_id\":\"sample\"",ordinal);}
    static string Total(DateTime when,long value,bool ordinal=true){
        return Event(when,"token_count\",\"info\":{\"total_token_usage\":{\"input_tokens\":12,"+
            "\"cached_input_tokens\":1,\"output_tokens\":4,\"reasoning_output_tokens\":0,\"total_tokens\":"+
            value.ToString(CultureInfo.InvariantCulture)+"},\"last_token_usage\":{\"total_tokens\":999}}",ordinal);
    }
    static void Run(string folder){
        var reader=new UsageReader();
        Check(reader.Read(folder,Now).Partial,"missing folder");
        string old=Directory.CreateDirectory(Path.Combine(folder,"2019","12","20")).FullName;
        string day=Directory.CreateDirectory(Path.Combine(folder,"2024","01","15")).FullName;
        string a=Path.Combine(old,"rollout-a.jsonl"),b=Path.Combine(day,"rollout-b.jsonl");
        var empty=reader.Read(folder,Now);
        Check(empty.FirstDay==First&&!empty.Partial,"local first day");
        Check(empty.Tokens.GetLength(0)==7&&empty.Tokens.GetLength(1)==24&&empty.Tasks.Length==168,"seven by twenty-four");
        var before=First.AddSeconds(-1);
        var start=First.AddMinutes(1);
        var today=Now.Date.AddHours(9);
        string body=TaskAt(before)+Total(before,100,false)+TaskAt(start,false)+Total(start,112)+
            Total(start,112)+Event(start,"token_count\",\"info\":null")+
            Event(start,"token_count\",\"info\":{\"total_token_usage\":null}")+
            Event(start,"token_count\",\"info\":{\"total_token_usage\":{\"total_tokens\":null}}")+Total(start,115,false)+
            Total(start.AddHours(1),116)+Total(start.AddHours(1),2)+Total(start.AddHours(1),7)+
            TaskAt(today)+Total(today,12)+Event(today,"task_complete\"");
        File.WriteAllText(a,body,new UTF8Encoding(true));
        string shifted=new DateTimeOffset(today).ToOffset(TimeSpan.FromHours(-7))
            .ToString("yyyy-MM-dd'T'HH:mm:sszzz",CultureInfo.InvariantCulture);
        string offsetEvent=TaskAt(today,false).Replace(today.ToUniversalTime().ToString(
            "yyyy-MM-dd'T'HH:mm:ss.fff'Z'",CultureInfo.InvariantCulture),shifted);
        File.WriteAllText(b,Total(today,10,false)+offsetEvent+TaskAt(today).Replace("event_msg","response_item")+
            Event(today,"user_message\",\"message\":\"task_started token_count total_tokens\"")+
            Event(today,"token_count\",\"info\":null"),Utf8);
        File.WriteAllText(Path.Combine(day,"ignored.jsonl"),Total(today,777),Utf8);
        string stale=Path.Combine(old,"rollout-stale.jsonl");
        File.WriteAllText(stale,Total(today,888),Utf8);
        File.SetLastWriteTimeUtc(stale,before.ToUniversalTime());
        var w=reader.Read(folder,Now);
        Check(!w.Partial,"normal samples");
        Check(w.Tasks[0,0]==1&&w.Tokens[0,0]==15,"old active folder, week boundary, duplicate and null");
        Check(w.Tokens[0,1]==6,"counter decrease establishes new baseline");
        Check(w.Tasks[6,9]==2&&w.Tokens[6,9]==15,"offset conversion and independent files");
        Check(w.Tasks[6,10]==0&&w.Tokens[6,10]==0,"unused cells");
        w.Tokens[6,9]=812;
        Check(reader.Read(folder,Now).Tokens[6,9]==15,"cached counters isolated from caller");
        File.AppendAllText(a,Total(today,15)+TaskAt(today),Utf8);
        w=reader.Read(folder,Now);
        Check(w.Tokens[6,9]==18&&w.Tasks[6,9]==3,"append delta in old directory");
        string incoming=Total(today,22);
        File.AppendAllText(a,incoming.Substring(0,incoming.Length-2),Utf8);
        w=reader.Read(folder,Now);
        Check(w.Partial&&w.Tokens[6,9]==18,"incomplete final line deferred");
        File.AppendAllText(a,incoming.Substring(incoming.Length-2),Utf8);
        w=reader.Read(folder,Now);
        Check(!w.Partial&&w.Tokens[6,9]==25,"complete final line applied once");
        File.WriteAllText(a,Total(today,3),Utf8);
        Check(reader.Read(folder,Now).Tokens[6,9]==13,"truncation");
        File.WriteAllText(a,Total(today,4),Utf8);
        File.SetLastWriteTimeUtc(a,Now.ToUniversalTime().AddMinutes(1));
        Check(reader.Read(folder,Now).Tokens[6,9]==14,"same-length rewrite");
        File.Delete(a);
        Check(reader.Read(folder,Now).Tokens[6,9]==10,"removed file no longer contributes");
        string huge=new string('x',128*1024-23)+"\n"+TaskAt(today)+new string('x',300000)+"\n";
        File.WriteAllText(a,huge+Total(today,11).Replace("\":","\" : ").Replace("\n","\r\n"),Utf8);
        w=reader.Read(folder,Now);
        Check(!w.Partial&&w.Tasks[6,9]==2&&w.Tokens[6,9]==21,"split prefix, long ignored line, spaces and CRLF");
        File.AppendAllText(a,Total(Now.AddHours(1),14),Utf8);
        w=reader.Read(folder,Now);
        Check(w.Tokens[6,18]==0,"future sample excluded");
        Check(reader.Read(folder,Now.AddHours(1)).Tokens[6,18]==3,"future sample valid later");
        Check(reader.Read(folder,Now.AddDays(1)).Tokens[5,9]==21,"local midnight rolls columns");
        Check(reader.Read(folder,Now).Tokens[6,18]==0,"clock reversal");
        using(var c=new CancellationTokenSource()){
            c.Cancel();
            bool stopped=false;
            try{reader.Read(folder,Now,c.Token);}catch(OperationCanceledException){stopped=true;}
            Check(stopped,"cancel read");
        }
        File.WriteAllText(a,Total(today,long.MaxValue),Utf8);
        w=reader.Read(folder,Now);
        Check(w.Partial&&w.Tokens[6,9]==long.MaxValue,"cross-file overflow saturates");
        File.WriteAllText(a,Total(today,-5),Utf8);
        w=reader.Read(folder,Now);
        Check(w.Partial&&w.Tokens[6,9]==10,"reject negative counter without losing other files");
    }
    static int Main(){
        string temp=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
        string name="UsageWeekCheck-"+Guid.NewGuid().ToString("N");
        string folder=Path.GetFullPath(Path.Combine(temp,name));
        if(Path.GetDirectoryName(folder)!=temp||Path.GetFileName(folder)!=name||Directory.Exists(folder))return 1;
        try{
            Run(folder);
            Console.WriteLine("Usage week checks: {0} passed",checks);
            return 0;
        }catch(Exception e){
            Console.Error.WriteLine("Usage week checks failed after {0}: {1}",checks,e.Message);
            return 1;
        }finally{
            if(Directory.Exists(folder))Directory.Delete(folder,true);
        }
    }
}
