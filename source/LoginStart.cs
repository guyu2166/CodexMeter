using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace LocalQuota {
internal static class LoginStart {
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName="LocalCodexMeter_6F5E1A9A";
    const int Maximum=260;
    // Released local builds. Filenames and version metadata alone do not identify another copy.
    static readonly string[] Previous={
        "504DE0EC677205CE47AD05175E65E56A690019A523CE10BA74E41F2EF9F3D584", // 2.0.1
        "80E40A41D24BE0245D25AFC27D8161076C3E3FD39BF77BF6375889832A252F8E", // 2.1.3
        "E343AAD878F7207E77E41666AD3804FA87CE763B460F4D4AF2BCD0F858002FF0", // 2.2.0
        "B60B7E7D9CC4964C2A8CD0AB0DDCE1DA8839BC498856DAFC998E49E4EC165DE8", // 2.3.1
        "2AEB922A7A09485B6A5AE61F3607D1072546CBB780A69F8519ACE3C1D16FE72C", // 2.3.2
        "FBD22EB1845A5564E628CD6AC1D128FE6C5BE7586CA093BCB496C9E39A551D70"  // 2.3.3
    };
    // Query just our value. Refuse other types, expansion, embedded NULs and malformed strings.
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int RegQueryValueExW(SafeRegistryHandle key,string name,IntPtr reserved,
        out int type,[Out] byte[] bytes,ref int size);
    internal static string Decode(int result,int type,byte[] raw,int size){
        if(result==2)return null; // ERROR_FILE_NOT_FOUND only
        if(result==234)return ""; // oversized entry, not ours
        if(result!=0)throw new IOException();
        if(type!=1||size<4||(size&1)!=0||size>2*(Maximum+1)||size>raw.Length ||
            raw[size-2]!=0||raw[size-1]!=0)return "";
        var value=new UnicodeEncoding(false,false,true).GetString(raw,0,size-2);
        return value.IndexOf('\0')>=0 ? "" : value;
    }
    static string Read(RegistryKey key){
        if(key==null)return null;
        var bytes=new byte[2*(Maximum+1)];
        int type,size=bytes.Length;
        int rc=RegQueryValueExW(key.Handle,RunName,IntPtr.Zero,out type,bytes,ref size);
        return Decode(rc,type,bytes,size);
    }
    static bool SafePath(string path){
        if(String.IsNullOrEmpty(path)||path.Length+2>Maximum||path.Length<8||
           !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||
           !((path[0]>='A'&&path[0]<='Z')||(path[0]>='a'&&path[0]<='z'))||
           path[1]!=':'||path[2]!='\\'||path.IndexOf('%')>=0)return false;
        foreach(string part in path.Substring(3).Split('\\')){
            if(part.Length==0||part.Trim()!=part||part.EndsWith(".",StringComparison.Ordinal)||
               part.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return false;
            string stem=part.Split('.')[0].TrimEnd().ToUpperInvariant();
            if(stem=="CON"||stem=="PRN"||stem=="NUL"||stem=="AUX"||stem=="CONIN$"||stem=="CONOUT$"||
               (stem.Length==4&&(stem.StartsWith("COM")||stem.StartsWith("LPT"))&&
                "0123456789¹²³".IndexOf(stem[3])>=0))return false;
        }
        return true;
    }
    internal static string Parse(string raw){
        if(String.IsNullOrEmpty(raw))return null;
        if(raw.Length>=2 && raw[0]=='"'&&raw[raw.Length-1]=='"')raw=raw.Substring(1,raw.Length-2);
        else foreach(char c in raw)if(Char.IsWhiteSpace(c))return null;
        return SafePath(raw)?raw:null;
    }
    static bool LocalFile(string path){
        var drive=new DriveInfo(path.Substring(0,3));
        if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)return false;
        int pos=2;
        do{
            string dir=path.Substring(0,pos==2?3:pos);
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return false;
            pos=path.IndexOf('\\',pos+1);
        }while(pos>=0);
        return (File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))==0;
    }
    static string Digest(string path){
        using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var sha=SHA256.Create()){
            if(f.Length<4096||f.Length>32*1024*1024)return null;
            return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
        }
    }
    internal static bool Recognized(string candidate,string current){
        if(candidate==null||candidate.Length!=64)return false;
        foreach(char c in candidate)if(!Uri.IsHexDigit(c))return false;
        return candidate==current||Array.IndexOf(Previous,candidate)>=0;
    }
    static bool IsCopy(string other,string current){
        try{
            if(!LocalFile(other))return false;
            string hash=Digest(other);
            return Recognized(hash,null)||Recognized(hash,Digest(current));
        }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    // null command means removal. An unknown value never authorizes a registry write.
    internal static bool Plan(string before,string current,Func<string,string,bool> copy,out string command){
        command=null;
        if(!SafePath(current))return false;
        if(before!=null){
            string path=Parse(before);
            if(path==null)return false;
            if(String.Equals(path,current,StringComparison.OrdinalIgnoreCase))return true;
            if(!copy(path,current))return false;
        }
        command="\""+current+"\"";
        return true;
    }
    internal static bool Starts(){
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(RunKey,false))
                return String.Equals(Parse(Read(key)),Application.ExecutablePath,StringComparison.OrdinalIgnoreCase);
        }catch{return false;}
    }
    internal static void Toggle(){
        try{
            string current=Application.ExecutablePath,desired,before;
            using(var key=Registry.CurrentUser.OpenSubKey(RunKey,false))before=Read(key);
            if(!SafePath(current)||!LocalFile(current)||!Plan(before,current,IsCopy,out desired)){
                MessageBox.Show("无法确认启动路径是否属于刻度，已保留原设置。请在原副本中关闭登录启动，或检查 Windows 启动项。","刻度 · 登录启动");
                return;
            }
            using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){
                // Recheck after hashing; do not overwrite a concurrently changed command.
                if(Read(key)!=before){
                    MessageBox.Show("启动项刚刚发生变化。本次未写入，请重新打开菜单。","刻度 · 登录启动");
                    return;
                }
                if(desired==null)key.DeleteValue(RunName,false);
                else key.SetValue(RunName,desired,RegistryValueKind.String);
                if(Read(key)!=desired)throw new IOException();
            }
        }catch{
            MessageBox.Show("未能确认登录启动设置。请检查程序文件是否仍在原位置，以及当前用户是否有权修改启动项。","刻度 · 登录启动");
        }
    }
}
}
