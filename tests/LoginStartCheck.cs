using System;
using System.IO;
using System.Text;
using LocalQuota;

// Offline only. No registry or disk access, no invocation of Starts or Toggle.
internal static class LoginStartCheck {
    const string App=@"X:\Portable Box\CodexMeter.exe", Old=@"Y:\Meter\CodexMeter.exe";
    const string Legacy="80E40A41D24BE0245D25AFC27D8161076C3E3FD39BF77BF6375889832A252F8E";
    const string Portable="E343AAD878F7207E77E41666AD3804FA87CE763B460F4D4AF2BCD0F858002FF0";
    static int checks;
    static string Quote(string s){return "\""+s+"\"";}
    static void Assert(bool ok,string why){
        if(!ok)throw new Exception("LoginStartCheck: "+why);checks++;
    }
    static bool NoProbe(string a,string b){throw new Exception("unexpected file check");}
    static bool Match(string a,string b){return a==Old&&b==App;}
    static string Decode(string raw,int kind){
        byte[] value=Encoding.Unicode.GetBytes(raw+"\0");
        return LoginStart.Decode(0,kind,value,value.Length);
    }
    static int Main(){
        string cmd;
        Assert(LoginStart.Plan(null,App,NoProbe,out cmd)&&cmd==Quote(App),"install");
        Assert(LoginStart.Plan(Quote(App),App,NoProbe,out cmd)&&cmd==null,"disable");
        Assert(LoginStart.Plan(Quote(App.ToLowerInvariant()),App,NoProbe,out cmd)&&cmd==null,"case");
        Assert(LoginStart.Plan(Quote(Old),App,Match,out cmd)&&cmd==Quote(App),"relocate");
        Assert(LoginStart.Plan(Old,App,Match,out cmd)&&cmd==Quote(App),"unquoted absolute path");
        Assert(!LoginStart.Plan(Quote(Old),App,(a,b)=>false,out cmd),"different executable");
        Assert(!LoginStart.Plan(Quote(Old),@"\\server\share\Meter.exe",NoProbe,out cmd),"untrusted target");
        Assert(!LoginStart.Plan(Quote(Old),null,NoProbe,out cmd),"missing target");
        Assert(LoginStart.Recognized(Legacy,null)&&LoginStart.Recognized(Portable,null),"known builds");
        var same=new string('F',64);
        Assert(LoginStart.Recognized("B60B7E7D9CC4964C2A8CD0AB0DDCE1DA8839BC498856DAFC998E49E4EC165DE8",null),"2.3.1 portable");
        Assert(LoginStart.Recognized("2AEB922A7A09485B6A5AE61F3607D1072546CBB780A69F8519ACE3C1D16FE72C",null),"2.3.2 portable");
        Assert(LoginStart.Recognized("FBD22EB1845A5564E628CD6AC1D128FE6C5BE7586CA093BCB496C9E39A551D70",null),"2.3.3 portable");
        Assert(LoginStart.Recognized(same,same),"local identical hashes");
        Assert(!LoginStart.Recognized(same,Legacy),"unknown hash");
        Assert(!LoginStart.Recognized(null,null)&&!LoginStart.Recognized("",""),"read error");
        Assert(!LoginStart.Recognized(new string('Z',64),new string('Z',64)),"invalid hash");
        Assert(LoginStart.Decode(2,0,null,0)==null,"missing value");
        Assert(LoginStart.Decode(234,1,null,0)=="","oversized entry");
        Assert(Decode(Quote(App),1)==Quote(App),"normal string");
        Assert(Decode(Quote(App),2)==""&&Decode(Quote(App),7)=="","non-string kind");
        Assert(Decode(Quote(App)+"\0x",1)=="","embedded NUL");
        Assert(LoginStart.Decode(0,1,new byte[]{65,0,66,0},4)=="","no terminator");
        Assert(LoginStart.Decode(0,1,new byte[5],5)=="","odd bytes");
        bool denied=false;
        try{LoginStart.Decode(5,0,null,0);}catch(IOException){denied=true;}
        Assert(denied,"access denied");
        foreach(var raw in new[]{
            "", " ", Quote(""), Quote(Old)+" --flag", Quote(Old)+" /start", Quote(Old)+" "+Quote(Old),
            Quote(Old)+" ", Old+" /x", App, "  "+Old, Old+"\0", Old+"|"+Old, Old+".cmd",
            "cmd /c "+Old, @"%USERPROFILE%\app.exe", @"\\server\share\app.exe", @"\\?\X:\app.exe",
            @"\\.\pipe\app.exe", @"\X:\app.exe", @"X:app.exe", @"X:\..\app.exe", @"X:\.\app.exe",
            @"X:\x\..\app.exe", @"X:\foo.\app.exe", @"X:\NUL.exe", @"X:\con\meter.exe",
            @"X:\COM1.exe", @"X:\lpt2.a.exe", @"X:\file.txt:app.exe", @"X:\\app.exe", @"X:/dir/app.exe",
            @"X:\*.exe", @"X:\?.exe", @".\Meter.exe", "file:///X:/app.exe", Quote(App)+"\"",
            Quote(Old).Substring(1), "\""+Old, @"X:\"+new string('a',252)+".exe"
        }){
            Assert(!LoginStart.Plan(raw,App,NoProbe,out cmd),"reject case "+checks);
        }
        Console.WriteLine("Login startup checks: "+checks+" passed");return 0;
    }
}
