using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace LocalQuota {
// UI thread only. Buckets use Beijing civil hours, including the current partial hour.
internal sealed class IpRegionHistory {
    struct Sample { internal DateTime Hour; internal string Code; }
    readonly List<Sample> samples=new List<Sample>(24);
    readonly string path;
    DateTime lastHour;
    bool loaded;
    string common;
    int votes;
    IPAddress previousAddress;
    DateTime previousAt;
    DateTime? changedAt;
    bool changeLoaded;
    static readonly TimeSpan ChangeWindow=TimeSpan.FromHours(8);
    internal IpRegionHistory():this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ip-regions.txt")){}
    internal IpRegionHistory(string file){path=file;}

    internal static string Name(string code){
        string value=IpData.RegionCode(code);
        switch(value){
            case "JP":return "日本";case "TW":return "台湾";case "US":return "美国";
            case "HK":return "香港";case "SG":return "新加坡";case "KR":return "韩国";
            case "CN":return "中国大陆";case "MO":return "澳门";case "CA":return "加拿大";
            case "GB":return "英国";case "DE":return "德国";case "FR":return "法国";
            case "AU":return "澳大利亚";case "NL":return "荷兰";case "IN":return "印度";
            case "MY":return "马来西亚";case "TH":return "泰国";case "VN":return "越南";
            case "ID":return "印度尼西亚";case "PH":return "菲律宾";case "NZ":return "新西兰";
            default:return value??"未知";
        }
    }

    internal void Observe(DateTime nowUtc,string code){Update(nowUtc,IpData.RegionCode(code));}
    internal bool Alert(DateTime nowUtc,string current){
        Update(nowUtc,null);
        string code=IpData.RegionCode(current);
        return common!=null&&code!=null&&common!=code;
    }
    internal string Summary(DateTime nowUtc){
        Update(nowUtc,null);
        return common==null?"等待地区样本":"常用 "+Name(common)+" · "+votes+"/"+samples.Count;
    }
    // Every successful sample counts here, independently of the hourly region buckets.
    // The first sample after a restart or pause only establishes a baseline in memory.
    internal void ObserveAddress(DateTime nowUtc,string address){
        if(nowUtc==DateTime.MinValue||String.IsNullOrEmpty(address)||address.Length>45)return;
        foreach(char c in address)if(c!='.'&&c!=':'&&!Uri.IsHexDigit(c))return;
        IPAddress ip;
        if(!IPAddress.TryParse(address,out ip))return;
        if(ip.AddressFamily==AddressFamily.InterNetwork&&ip.ToString()!=address)return;
        if(ip.IsIPv4MappedToIPv6)ip=ip.MapToIPv4();
        if(nowUtc.Kind==DateTimeKind.Local)nowUtc=nowUtc.ToUniversalTime();
        if(previousAddress!=null&&nowUtc>=previousAt&&!previousAddress.Equals(ip)){
            changedAt=DateTime.SpecifyKind(nowUtc,DateTimeKind.Utc);
            changeLoaded=true;
            Access(Operation.Write,true);
        }
        previousAddress=ip;
        previousAt=nowUtc;
    }
    internal void ForgetAddress(){previousAddress=null;previousAt=DateTime.MinValue;}
    internal bool RecentlyChanged(DateTime nowUtc){
        if(nowUtc.Kind==DateTimeKind.Local)nowUtc=nowUtc.ToUniversalTime();
        if(!changeLoaded){changeLoaded=true;Access(Operation.Read,true);}
        if(nowUtc<previousAt)ForgetAddress();
        if(!changedAt.HasValue)return false;
        TimeSpan age=nowUtc-changedAt.Value;
        if(age>=TimeSpan.Zero&&age<ChangeWindow)return true;
        Access(Operation.Expire,true);
        changedAt=null;
        return false;
    }
    // Always forget the in-memory samples. Report disk cleanup separately to the caller.
    internal bool Clear(){
        samples.Clear();common=null;votes=0;loaded=true;
        ForgetAddress();changedAt=null;changeLoaded=true;
        // Attempt both independently, even if one file is locked.
        return Access(Operation.Clear)&Access(Operation.Clear,true);
    }
    void Update(DateTime nowUtc,string code){
        if(nowUtc.Kind==DateTimeKind.Local)nowUtc=nowUtc.ToUniversalTime();
        const long unit=TimeSpan.TicksPerHour;
        DateTime hour=new DateTime(Math.Min(nowUtc.Ticks/unit+8,DateTime.MaxValue.Ticks/unit)*unit);
        bool first=!loaded;
        if(first){loaded=true;Access(Operation.Read);}
        bool already=samples.Count>0&&samples[samples.Count-1].Hour==hour;
        if(!first&&lastHour==hour&&(code==null||already))return;
        lastHour=hour;
        bool changed=samples.RemoveAll(s=>s.Hour>hour||hour-s.Hour>=TimeSpan.FromDays(1))!=0;
        if(code!=null&&(samples.Count==0||samples[samples.Count-1].Hour!=hour)){
            samples.Add(new Sample{Hour=hour,Code=code});
            changed=true;
        }
        if(!first&&!changed)return;
        common=null;votes=0;
        var counts=new Dictionary<string,int>(StringComparer.Ordinal);
        // Oldest first. The latest occurrence wins on equal counts.
        foreach(var entry in samples){
            int n;
            counts.TryGetValue(entry.Code,out n);
            counts[entry.Code]=++n;
            if(n>=votes){votes=n;common=entry.Code;}
        }
        if(changed)Access(Operation.Write);
    }

    // A fixed marker distinguishes this app's file from unrelated files with the same name.
    // Each remaining line contains only a Beijing hour and an ISO 3166-1 alpha-2 code.
    const string Marker="CodexMeter.IPRegions.1\r\n", Pattern="yyyyMMddHH";
    const int LineBytes=15;
    const string ChangeMarker="CodexMeter.IPChange.1\r\n";
    enum Operation {Read,Write,Clear,Expire}
    bool DecodeChange(string text,Operation op){
        DateTime at;
        if(!text.StartsWith(ChangeMarker,StringComparison.Ordinal)||
           !DateTime.TryParseExact(text.Substring(ChangeMarker.Length),"o",CultureInfo.InvariantCulture,
                                   DateTimeStyles.RoundtripKind,out at)||at.Kind!=DateTimeKind.Utc)return false;
        if(op==Operation.Read)changedAt=at;
        // Expiration must not remove a more recent change saved by another instance.
        return op!=Operation.Expire||at==changedAt;
    }
    static bool Decode(string text,List<Sample> result){
        if(!text.StartsWith(Marker,StringComparison.Ordinal)||(text.Length-Marker.Length)%LineBytes!=0)return false;
        for(int i=Marker.Length;i<text.Length;i+=LineBytes){
            if(text[i+10]!=' '||text[i+13]!='\r'||text[i+14]!='\n')return false;
            for(int j=i;j<i+10;j++)if(text[j]<'0'||text[j]>'9')return false;
            for(int j=i+11;j<i+13;j++)if(text[j]<'A'||text[j]>'Z')return false;
            // An invalid hour/code in an otherwise well-formed record carries no vote.
            DateTime hour;
            string code=text.Substring(i+11,2);
            if(IpData.RegionCode(code)!=code||
               !DateTime.TryParseExact(text.Substring(i,10),Pattern,CultureInfo.InvariantCulture,DateTimeStyles.None,out hour))continue;
            if(result!=null&&!result.Exists(s=>s.Hour==hour))
                result.Add(new Sample{Hour=hour,Code=code});
        }
        return true;
    }
    static bool LocalPath(string file){
        if(String.IsNullOrEmpty(file)||file.Length<4||file[1]!=':'||file[2]!='\\'||
           file.IndexOf(':',2)>=0||file!=Path.GetFullPath(file))return false;
        var drive=new DriveInfo(file.Substring(0,3));
        if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)return false;
        for(int end=2;end>=0;end=file.IndexOf('\\',end+1)){
            string parent=file.Substring(0,end==2?3:end);
            if((File.GetAttributes(parent)&FileAttributes.ReparsePoint)!=0)return false;
        }
        return true;
    }

    // Open the final entry itself. Verify the link count and marker on the same exclusive
    // handle used to write or clear, so a replaced path cannot redirect either operation.
    [StructLayout(LayoutKind.Sequential)] struct FileInfo {
        internal uint Attributes,C1,C2,A1,A2,W1,W2,Volume,High,Low,Links,IndexHigh,IndexLow;
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string name,uint access,uint share,IntPtr security,
                                             uint mode,uint flags,IntPtr template);
    [DllImport("kernel32.dll")]static extern bool GetFileInformationByHandle(SafeFileHandle h,out FileInfo info);
    [DllImport("kernel32.dll")]static extern bool SetFileInformationByHandle(SafeFileHandle h,int kind,ref byte data,uint bytes);
    bool Access(Operation op,bool change=false){
        try{
            if(!LocalPath(path))return false;
            string file=change?Path.Combine(Path.GetDirectoryName(path),"ip-change.txt"):path;
            const uint Read=0x80000000,Write=0x40000000,Delete=0x10000,OpenAlways=4,OpenExisting=3,OpenReparsePoint=0x200000;
            bool save=op==Operation.Write,clear=op==Operation.Clear||op==Operation.Expire;
            uint access=Read|(save?Write:clear?Delete:0u);
            using(var h=CreateFileW(file,access,0,IntPtr.Zero,save?OpenAlways:OpenExisting,OpenReparsePoint,IntPtr.Zero)){
                int error=Marshal.GetLastWin32Error();
                // Only a confirmed missing file or path counts as an already-clean state.
                if(h.IsInvalid)return clear&&(error==2||error==3);
                bool created=save&&error==0;
                FileInfo info;
                if(!GetFileInformationByHandle(h,out info)||info.Links!=1||
                   (clear&&(info.Attributes&(uint)FileAttributes.ReadOnly)!=0)||
                   (info.Attributes&(uint)(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0||
                   info.High!=0||info.Low>Marker.Length+24*LineBytes)return false;
                using(var f=new FileStream(h,save?FileAccess.ReadWrite:FileAccess.Read)){
                    if(!created){
                        var bytes=new byte[info.Low];
                        for(int pos=0;pos<bytes.Length;){
                            int n=f.Read(bytes,pos,bytes.Length-pos);if(n==0)return false;
                            pos+=n;
                        }
                        var rows=!change&&op==Operation.Read?new List<Sample>():null;
                        string value=Encoding.ASCII.GetString(bytes);
                        if(!(change?DecodeChange(value,op):Decode(value,rows)))return false;
                        if(rows!=null){
                            rows.Sort((a,b)=>a.Hour.CompareTo(b.Hour));
                            samples.AddRange(rows);
                        }
                    }
                    if(clear){
                        byte remove=1;
                        if(!SetFileInformationByHandle(h,4,ref remove,1))return false; // FileDispositionInfo
                    }else if(save){
                        var text=new StringBuilder(change?ChangeMarker:Marker);
                        if(change)text.Append(changedAt.Value.ToString("o",CultureInfo.InvariantCulture));
                        else foreach(var s in samples)
                            text.Append(s.Hour.ToString(Pattern,CultureInfo.InvariantCulture)).Append(' ').Append(s.Code).Append("\r\n");
                        var data=Encoding.ASCII.GetBytes(text.ToString());
                        f.Position=0;f.Write(data,0,data.Length);f.SetLength(data.Length);
                    }
                }
            }
            if(!clear)return true;
            // Check after the final handle closes. File.Exists also returns false for access errors.
            try{File.GetAttributes(file);}
            catch(FileNotFoundException){return true;}
            catch(DirectoryNotFoundException){return true;}
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
         catch(ArgumentException){}catch(NotSupportedException){}
        return false;
    }
}
}
