using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace LocalQuota {
[DataContract] sealed class WindowQuota {
 [DataMember(Name="usedPercent")] public double? Used;
 [DataMember(Name="windowDurationMins")] public int? Duration;
 [DataMember(Name="resetsAt")] public long? Seconds;
 public bool Valid { get { return Used.HasValue && Used.Value>=0 && Used.Value<=100 && (!Seconds.HasValue || (Seconds.Value>=0 && Seconds.Value<32503680000L)); } }
 public int Left {get{return (int)Math.Floor(100-Used.Value+0.0000001);}}
 public string Label {get{
    if(Duration==10080)return "周";if(Duration==300)return "5h";
    if(!Duration.HasValue||Duration.Value<1)return "额度";
    int m=Duration.Value;return m%1440==0?m/1440+"d":m%60==0?m/60+"h":m+"m";
 }}
 public DateTime? Reset { get {return Seconds.HasValue?new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Seconds.Value):(DateTime?)null;} }
 public bool Due {get{return Reset.HasValue && Reset.Value<=DateTime.UtcNow;}}
 internal string Remaining(DateTime utcNow){
    DateTime? reset=Reset;
    if(!reset.HasValue||reset.Value<=utcNow)return "";
    TimeSpan t=reset.Value-utcNow;
    if(t.Days>=1)return t.Days+"d";
    if(t.Hours>=1)return t.Hours+"h";
    if(t.Minutes>=1)return t.Minutes+"m";
    return "<1m";
 }
 internal string ResetLabel(DateTime utcNow){
    if(!Reset.HasValue)return "";
    string left=Remaining(utcNow);
    return left.Length==0?"待查":left+"后重置";
 }
 public string Time {get{return Reset.HasValue?Reset.Value.ToLocalTime().ToString("MM/dd HH:mm",System.Globalization.CultureInfo.InvariantCulture):"时间未返回";}}
 public string Percent {get{return Left==0&&Used.Value<100?"<1%":Left+"%";}}
}
[DataContract] sealed class Bucket {
 [DataMember(Name="limitId")] public string Id;
 [DataMember(Name="primary")] public WindowQuota A;
 [DataMember(Name="secondary")] public WindowQuota B;
}
[DataContract] sealed class Buckets { [DataMember(Name="codex")] public Bucket Codex; }
[DataContract] sealed class UsageSummary {
 [DataMember(Name="lifetimeTokens")] public long? Total;
}
[DataContract] sealed class Limits {
 [DataMember(Name="summary")] public UsageSummary Summary;
 [DataMember(Name="rateLimits")] public Bucket Default;
 [DataMember(Name="rateLimitsByLimitId")] public Buckets Map;
}
[DataContract] sealed class Reply {
 [DataMember(Name="id")] public int? Id;
 [DataMember(Name="result")] public Limits Result;
 [DataMember(Name="error")] public ResponseError Error;
}
[DataContract] sealed class ResponseError { [DataMember(Name="code")] public int Code; }

sealed class Reading {
 public WindowQuota[] Rows;
 public DateTime Sampled;
 public Reading(params WindowQuota[] rows){Rows=rows; Sampled=DateTime.UtcNow;}
 public bool Due{get{foreach(var r in Rows)if(r.Due)return true;return false;}}
 public string Summary {
  get {
    var lines=new List<string>();
    var now=DateTime.UtcNow;
    foreach(var r in Rows)lines.Add(r.Label+"余 "+(r.Due?"待刷新":r.Percent)+" | "+r.Time+" "+r.ResetLabel(now));
    return "Codex "+string.Join(" / ",lines.ToArray())+" | "+Sampled.ToLocalTime().ToString("HH:mm:ss")+" 更新";
  }
 }
 public static Reading From(Reply envelope){
    var a=envelope.Result;
    if(a==null||envelope.Error!=null)throw new InvalidDataException();
    var b=(a.Map==null?null:a.Map.Codex)??a.Default;
    if(b==null||(!string.IsNullOrEmpty(b.Id)&&!string.Equals(b.Id,"codex",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException();
    var rows=new List<WindowQuota>();
    foreach(var q in new[]{b.A,b.B}){
       if(q==null)continue;
       if(!q.Valid)continue;
       rows.Add(q);
    }
    if(rows.Count==0)throw new InvalidDataException();
    if(rows.Count==2&&(rows[1].Duration==10080||rows[0].Duration==300))rows.Reverse();
    return new Reading(rows.ToArray());
 }
}

// Only accept the signed OpenAI CLI under the desktop application's own version directories.
static class Cli {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct FileData {
   public uint size;
   [MarshalAs(UnmanagedType.LPWStr)] public string path;
   public IntPtr file,subject;
 }
 [StructLayout(LayoutKind.Sequential)]
 struct TrustData {
   public uint size; public IntPtr policy,sip;
   public uint ui,revocation,choice; public IntPtr data;
   public uint action; public IntPtr state,url; public uint flags,context;public IntPtr sig;
 }
 [DllImport("wintrust.dll",ExactSpelling=true)]
 static extern int WinVerifyTrust(IntPtr hwnd,ref Guid action,ref TrustData trust);
 static bool Trusted(string path,FileStream keepOpen){
   var f=new FileData{size=(uint)Marshal.SizeOf(typeof(FileData)),path=path,file=keepOpen.SafeFileHandle.DangerousGetHandle()};
   IntPtr p=Marshal.AllocHGlobal((int)f.size);
   try{
    Marshal.StructureToPtr(f,p,false);
    var t=new TrustData{size=(uint)Marshal.SizeOf(typeof(TrustData)),ui=2,choice=1,data=p,flags=0x1000|0x10};
    var id=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
    if(WinVerifyTrust(new IntPtr(-1),ref id,ref t)!=0)return false;
    using(var raw=X509Certificate.CreateFromSignedFile(path))
    using(var cert=new X509Certificate2(raw)){
     return string.Equals(cert.GetNameInfo(X509NameType.SimpleName,false),"OpenAI OpCo, LLC",StringComparison.OrdinalIgnoreCase);
    }
   } finally {Marshal.DestroyStructure(p,typeof(FileData));Marshal.FreeHGlobal(p);}
 }
 static string Locate() {
    var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAI","Codex","bin");
    if(!Directory.Exists(dir))throw new FileNotFoundException();
    DateTime date=DateTime.MinValue;string pick=null;
    foreach(var d in new DirectoryInfo(dir).GetDirectories()){
       if((d.Attributes&FileAttributes.ReparsePoint)!=0)continue;
       var f=new FileInfo(Path.Combine(d.FullName,"codex.exe"));
       if(f.Exists&&(f.Attributes&FileAttributes.ReparsePoint)==0&&f.LastWriteTimeUtc>date){
          pick=f.FullName;date=f.LastWriteTimeUtc;
       }
    }
    if(pick==null)throw new FileNotFoundException();
    return pick;
 }

 public static Reply Parse(string s){
   if(string.IsNullOrEmpty(s)||s.Length>1048576)throw new InvalidDataException();
   using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(s)))
     return (Reply)new DataContractJsonSerializer(typeof(Reply)).ReadObject(stream);
 }
 // Bound the incoming line before deserialization. Keep unread bytes across RPC messages.
 sealed class Lines {
   readonly StreamReader source;
   readonly char[] buffer=new char[4096];
   int pos,end;
   internal Lines(StreamReader input){source=input;}
   public string Next(Stopwatch sw){
     var b=new StringBuilder(512);
     for(;;){
        int remaining=30000-(int)sw.ElapsedMilliseconds;
        if(remaining<=0)throw new TimeoutException();
        if(pos==end){
          var task=source.ReadAsync(buffer,0,buffer.Length);
          if(!task.Wait(remaining))throw new TimeoutException();
          pos=0;end=task.Result;if(end<=0)throw new EndOfStreamException();
        }
        int start=pos;
        while(pos<end&&buffer[pos]!='\n')pos++;
        if(b.Length+pos-start>1048576)throw new InvalidDataException();
        b.Append(buffer,start,pos-start);
        if(pos<end){pos++;return b.ToString().TrimEnd('\r');}
     }
   }
 }
 static Reply Receive(Lines lines,int id,Stopwatch sw){
    for(int i=0;i<100;i++){
      string raw=lines.Next(sw);
      if(raw.Length==0)continue;
      var r=Parse(raw);
      if(r.Id==id)return r;
    }
    throw new InvalidDataException();
 }
 // Merge coincident timers into a single verified, short-lived app-server.
 public static CliSample Read(bool limits,bool activity,Action<Reading,string> publish){
    var result=new CliSample();
    string exe=Locate();
    // Framework uses Console.InputEncoding to construct redirected stdin; a UTF-8 BOM breaks the first JSON line.
    try{ if(Console.InputEncoding.GetPreamble().Length!=0) Console.InputEncoding=new UTF8Encoding(false); }catch(IOException){}
    var info=new ProcessStartInfo(exe,"app-server --stdio"){
       CreateNoWindow=true,UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe),
       RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
       StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
    };
    // Do not run shell startup scripts or inherit a debug trace configuration.
    info.EnvironmentVariables.Remove("RUST_LOG");
    info.EnvironmentVariables.Remove("RUST_BACKTRACE");
    var sw=Stopwatch.StartNew();
    using(var p=new Process{StartInfo=info}){
      using(var hold=new FileStream(exe,FileMode.Open,FileAccess.Read,FileShare.Read)){
        if(!Trusted(exe,hold))throw new System.Security.SecurityException();
        if(!p.Start())throw new IOException();
      }
      try{
        var lines=new Lines(p.StandardOutput);
        // Drain stderr without storing it or accumulating unbounded strings.
        var drain=p.StandardError.BaseStream.CopyToAsync(Stream.Null,4096);
        drain.ContinueWith(t=>{GC.KeepAlive(t.Exception);},System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
        p.StandardInput.AutoFlush=true;
        if(p.StandardInput.Encoding.GetPreamble().Length!=0)p.StandardInput.WriteLine();
        p.StandardInput.WriteLine(@"{""id"":1,""method"":""initialize"",""params"":{""clientInfo"":{""name"":""local_codex_meter"",""title"":""Codex Meter"",""version"":""2.3.1""}}}");
        if(Receive(lines,1,sw).Error!=null)throw new IOException();
        p.StandardInput.WriteLine(@"{""method"":""initialized"",""params"":{}}");
        if(limits)try{
          p.StandardInput.WriteLine(@"{""id"":2,""method"":""account/rateLimits/read"",""params"":{""excludeResetCreditDetails"":true}}");
          var reply=Receive(lines,2,sw);
          if(reply.Error!=null&&reply.Error.Code==-32602){
             p.StandardInput.WriteLine(@"{""id"":3,""method"":""account/rateLimits/read"",""params"":{}}");
             reply=Receive(lines,3,sw);
          }
          result.Limits=Reading.From(reply);
        }catch(Exception e){ result.Problem=Reason(e); }
        if(limits)publish(result.Limits,result.Problem);
        if(activity && sw.ElapsedMilliseconds<28000)try{
          p.StandardInput.WriteLine(@"{""id"":7,""method"":""account/usage/read""}");
          var u=Receive(lines,7,sw);
          if(u.Error==null && u.Result!=null && u.Result.Summary!=null)
              result.Tokens=u.Result.Summary.Total;
        }catch(Exception){ result.Tokens=null; }
        return result;
      }finally{
        try{p.StandardInput.Close();}catch{}
        try{if(!p.WaitForExit(3000))p.Kill();}catch{}
      }
    }
 }
 public static string Reason(Exception e){
    if(e is System.Security.SecurityException)return "CLI 签名未通过";
    if(e is FileNotFoundException)return "未找到 CLI";
    if(e is TimeoutException)return "查询超时";
    if(e is InvalidDataException || e is SerializationException)return "额度不可用";
    return "刷新失败";
 }
}
}
