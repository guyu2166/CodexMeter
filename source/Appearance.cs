using System;
using System.Text;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace LocalQuota {
sealed class Appearance {
 public bool Transparent=true,Animated=false,AfterApps=false;
 public bool Radar=true,Ip=true,MaskIp=false,Dot=true,Reset=true,LocalTokens=false,IpLamp=true,Week=false;
 // Transient paint state, never encoded in appearance.ini.
 public bool Consuming,Bright,IpKnown,IpAlert,IpBright;
 public bool ShowIpLamp {get{return Ip&&IpLamp;}}
 public string RegionSummary;
 internal UsageWeek WeekData;
 internal string WeekStatus;
 public bool HasPortrait {get{return Themes.IsPortrait(Theme);}}
 public int Extra {get{return HasPortrait&&Ring?32:0;}}
 public int Theme=0,Mode=3,Stroke=2,ColorCode=-1;
 public bool Badge {get{return Ring||Theme!=0;}}
 public int Width(bool dual){return (dual?268:190)-(Badge?0:30)+Extra;}
 public bool Ring {get{return (Mode&1)!=0;}}
 public bool Bar {get{return (Mode&2)!=0;}}
 public static readonly string[] Names={"隐藏进度","仅圆环","仅横条","圆环和横条"};
 public static readonly string[] Colors={"随剩余额度变色","青绿","蓝色","琥珀","紫色"};
 public static readonly int[] Palette={-1,0x59e8c1,0x66baff,0xffb958,0xc5a5ff};
 static string PathName {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"appearance.ini");}}
 public string Encode(){
    return "Week="+(Week?"1":"0")+"\r\nIpLamp="+(IpLamp?"1":"0")+"\r\nLocalTokens="+(LocalTokens?"1":"0")+"\r\nReset="+(Reset?"1":"0")+"\r\nRadar="+(Radar?"1":"0")+"\r\nIp="+(Ip?"1":"0")+"\r\nMaskIp="+(MaskIp?"1":"0")+"\r\nDot="+(Dot?"1":"0")+"\r\nAfterApps="+(AfterApps?"1":"0")+"\r\nMotion="+(Animated?"1":"0")+"\r\nTheme="+Theme+"\r\nTransparent="+(Transparent?"1":"0")+"\r\nStyle="+Mode+"\r\nThickness="+Stroke+"\r\nColor="+(ColorCode<0?"auto":ColorCode.ToString("X6"))+"\r\n";
 }
 public static Appearance Decode(string content){
    var p=new Appearance();
    bool hasReset=false;
    foreach(string l in content.Split('\n')){
      string[] parts=l.Trim().Split('=');
      if(parts.Length!=2)continue;
      int n;string key=parts[0],v=parts[1];
      if(key=="Color"){
        if(v.Length==6 && int.TryParse(v,System.Globalization.NumberStyles.HexNumber,null,out n))p.ColorCode=n;
      }else if(int.TryParse(v,out n)){
         if(n==0||n==1){
           if(key=="Reset"){hasReset=true;p.Reset=n==1;}
           if(key=="Radar")p.Radar=n==1;
           if(key=="Ip")p.Ip=n==1;
           if(key=="MaskIp")p.MaskIp=n==1;
           if(key=="IpLamp")p.IpLamp=n==1;
           if(key=="Week")p.Week=n==1;
           if(key=="LocalTokens")p.LocalTokens=n==1;
           if(key=="Dot")p.Dot=n==1;
         }
         if(key=="AfterApps"&&(n==0||n==1))p.AfterApps=n==1;
         if(key=="Transparent"&&(n==0||n==1))p.Transparent=n==1;
         if(key=="Motion"&&(n==0||n==1))p.Animated=n==1;
         if(key=="Theme"&&Themes.Available(n))p.Theme=n;
         if(key=="Style"&&n>=0&&n<=3)p.Mode=n;
         if(key=="Thickness"&&n>=1&&n<=3)p.Stroke=n;
      }
    }
    // Preserve a previous opt-out of all website requests during upgrade.
    if(!hasReset&&!p.Radar&&!p.Ip)p.Reset=false;
    return p;
 }
 public static Appearance Load(){
   try{
     var f=new FileInfo(PathName);
     if(f.Exists && (f.Attributes&FileAttributes.ReparsePoint)==0 && f.Length<=512)
        return Decode(File.ReadAllText(f.FullName));
   }catch(IOException){}catch(UnauthorizedAccessException){}
   return new Appearance();
 }
 public bool Save(){
    try{
       var dest=PathName;
       if(File.Exists(dest)&&(File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0)return false;
       string tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
       File.WriteAllText(tmp,Encode(),Encoding.ASCII);
       if(File.Exists(dest))File.Replace(tmp,dest,null);else File.Move(tmp,dest);
       return true;
    }catch{return false;}
 }
 public Color Accent(Color fallback){return ColorCode<0?fallback:Color.FromArgb(ColorCode>>16,(ColorCode>>8)&255,ColorCode&255);}
 public bool Apply(int action) {
   if(action>=100&&Themes.Available(action-100))Theme=action-100;
   else if(action==60||action==61)AfterApps=action==61;
   else if(action==70)Radar=!Radar;
   else if(action==71)Ip=!Ip;
   else if(action==72)MaskIp=!MaskIp;
   else if(action==73)Dot=!Dot;
   else if(action==74)Reset=!Reset;
   else if(action==75)LocalTokens=!LocalTokens;
   else if(action==76)IpLamp=!IpLamp;
   else if(action==78)Week=!Week;
   else if(action==11)Animated=!Animated;
   else if(action==10)Transparent=!Transparent;
   else if(action>=20&&action<=23)Mode=action-20;
   else if(action>=31&&action<=33)Stroke=action-30;
   else if(action>=40&&action<40+Palette.Length)ColorCode=Palette[action-40];
   else if(action==49){
      using(var dialog=new ColorDialog{FullOpen=true,AnyColor=true,Color=Accent(Color.FromArgb(89,232,193))}){
        if(dialog.ShowDialog()!=DialogResult.OK)return false;
        ColorCode=dialog.Color.ToArgb()&0xffffff;
      }
   }else if(action==50){Theme=0;Animated=false;Transparent=true;Mode=3;Stroke=2;ColorCode=-1;}
   else return false;
   return true;
 }
}
// Paint a premultiplied ARGB surface, without sampling the screen or wallpaper.
static class Surface {
 [StructLayout(LayoutKind.Sequential)]struct Blend{public byte op,flags,alpha,format;}
 [StructLayout(LayoutKind.Sequential)]struct Size2{public int cx,cy;}
 [StructLayout(LayoutKind.Sequential)]struct Header{
    public uint size; public int width,height;public ushort planes,bits;public uint compress,bytes;public int xp,yp;public uint colors,important;
 }
 [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr h);
 [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr h);
 [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr h,IntPtr obj);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
 [DllImport("gdi32.dll")]static extern IntPtr CreateDIBSection(IntPtr h,ref Header info,uint usage,out IntPtr bits,IntPtr section,uint offset);
 [DllImport("user32.dll",SetLastError=true)]static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dst,IntPtr pt,ref Size2 size,IntPtr src,ref Shell.Pt offset,uint key,ref Blend blend,uint flags);
 internal static bool Present(IntPtr window,Shell.Rect r,Reading data,string reason,bool light,Appearance pref){
    if(r.W<=0||r.H<=0||r.W>1200||r.H>400)return false;
    IntPtr dc=CreateCompatibleDC(IntPtr.Zero),old=IntPtr.Zero,dib=IntPtr.Zero,ptr;
    if(dc==IntPtr.Zero)return false;
    try{
       var info=new Header{size=40,width=r.W,height=-r.H,planes=1,bits=32};
       dib=CreateDIBSection(dc,ref info,0,out ptr,IntPtr.Zero,0);
       if(dib==IntPtr.Zero||ptr==IntPtr.Zero)return false;
       using(var b=new Bitmap(r.W,r.H,4*r.W,PixelFormat.Format32bppPArgb,ptr))
       using(var g=Graphics.FromImage(b))Face.Paint(g,r.W,r.H,data,reason,light,pref);
       old=SelectObject(dc,dib);
       var blend=new Blend{alpha=255,format=1};var origin=new Shell.Pt();
       var size=new Size2{cx=r.W,cy=r.H};
       return UpdateLayeredWindow(window,IntPtr.Zero,IntPtr.Zero,ref size,dc,ref origin,0,ref blend,2);
    }finally{
       if(old!=IntPtr.Zero)SelectObject(dc,old);
       if(dib!=IntPtr.Zero)DeleteObject(dib);
       DeleteDC(dc);
    }
 }
}
}
