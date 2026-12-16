using System;
using System.Text;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Reflection;
[assembly: AssemblyTitle("刻度 · Codex 额度监控")]
[assembly: AssemblyProduct("刻度 · Codex")]
[assembly: AssemblyDescription("Local taskbar monitor for the installed Codex CLI")]
[assembly: AssemblyVersion("2.1.3.0")]
[assembly: AssemblyFileVersion("2.1.3.0")]
[assembly: AssemblyInformationalVersion("2.1.3")]
namespace LocalQuota {
sealed class Manager : NativeWindow,IDisposable {
 internal const string Tag="LocalCodexMeter.Manager.6F5E1A9A";
 internal const int RefreshMsg=0x8000+116, StopMsg=0x8000+117,DoneMsg=0x8000+118,StyleMsg=0x8000+119;
 readonly Appearance pref=Appearance.Load();
 [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool AppendMenu(IntPtr h,uint flags,UIntPtr id,string text);
 [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr h);
 [DllImport("user32.dll")] static extern int TrackPopupMenuEx(IntPtr menu,uint flags,int x,int y,IntPtr host,IntPtr extra);
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 readonly System.Windows.Forms.Timer dockWatch=new System.Windows.Forms.Timer();
 readonly System.Windows.Forms.Timer frames=new System.Windows.Forms.Timer();
 NotifyIcon fallback;Icon icon;
 Meter face;
 readonly uint taskbarCreated;
 DateTime next=DateTime.MinValue,last=DateTime.MinValue,layoutAt=DateTime.MinValue,expires=DateTime.MaxValue, lastTick=DateTime.UtcNow;
 bool light,busy,closing,showingMenu;
 Reading sample,received;string error,failed;int failures;bool dueRetried;
 IntPtr bar,list,notify;
 int buttonRight=-1;
 Shell.Rect lastList,lastTray,lastBar,wanted;
 bool arranging;
 static bool Changed(Shell.Rect x,Shell.Rect y){return x.L!=y.L||x.R!=y.R||x.T!=y.T||x.B!=y.B;}
 readonly object sync=new object();
 internal Manager(){
   taskbarCreated=Shell.RegisterWindowMessage("TaskbarCreated");
   CreateHandle(new CreateParams{Caption=Tag,Style=unchecked((int)0x80000000),ExStyle=0x08000080,Width=0,Height=0});
   Theme();
   frames.Interval=125;
   frames.Tick+=delegate{
      if(closing||!pref.Animated||face==null||!Shell.IsWindowVisible(face.Handle)){frames.Stop();return;}
      try{face.Redraw();}catch{frames.Stop();}
   };
   dockWatch.Interval=250;
   dockWatch.Tick+=delegate{CheckDock();};
   dockWatch.Start();
   timer.Interval=4000;timer.Tick+=delegate{Tick();};timer.Start();Tick();
 }
 void Theme(){
   try{light=Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0))==1;}catch{light=false;}
 }
 void Tick(){
   if(closing)return;
   var now=DateTime.UtcNow;
   if((now-lastTick).TotalMinutes>3||now<lastTick.AddSeconds(-10)){next=now;last=DateTime.MinValue;layoutAt=DateTime.MinValue;}
   lastTick=now;
   if(now>=next||now>=expires)Request(false);
   try{Layout(now);}catch{Fallback();}
 }
 // Check geometry separately from the account timer. No hooks, polling of titles or screen captures.
 void CheckDock(){
   if(closing||arranging||bar==IntPtr.Zero||list==IntPtr.Zero||notify==IntPtr.Zero)return;
   var now=DateTime.UtcNow;
   try{
     if(!Shell.IsWindowVisible(list)||!Shell.IsWindowVisible(notify)||
        Changed(lastList,Shell.Box(list))||Changed(lastTray,Shell.Box(notify))||Changed(lastBar,Shell.Box(bar))){
        layoutAt=DateTime.MinValue;
     }else if(now<layoutAt){
        if(face==null||!Shell.IsWindowVisible(face.Handle))return;
        if(!Changed(wanted,Shell.Box(face.Handle)))return;
     }
     Layout(now);
   }catch{Fallback();}
 }
 void Request(bool manual){
   if(closing||busy)return;
   var now=DateTime.UtcNow;
   if((now-last).TotalSeconds<(manual?15:5))return;
   busy=true;last=now;expires=DateTime.MaxValue;
   var handle=Handle;
   ThreadPool.QueueUserWorkItem(delegate(object ignored){
     Reading value=null;string problem=null;
     try{value=Cli.Read();}catch(Exception e){problem=Cli.Reason(e);}
     lock(sync){
       if(closing)return;
       received=value;failed=problem;PostMessage(handle,DoneMsg,IntPtr.Zero,IntPtr.Zero);
     }
   });
 }
 void Done(){
   if(!busy||closing)return;
   lock(sync){
     if(received==null&&failed==null)return;
     if(received!=null)sample=received;
     error=failed;received=null;failed=null;
   }
   busy=false;
   var now=DateTime.UtcNow;
   if(error==null){
     failures=0;next=now.AddMinutes(5);
     if(!sample.Due)dueRetried=false;
     foreach(var a in sample.Rows) if(a.Reset.HasValue){
       DateTime t=a.Reset.Value.AddSeconds(3);
       if(t<=now){if(dueRetried)continue;dueRetried=true;t=now.AddMinutes(1);}
       if(t<expires)expires=t;
     }
   }else{failures=Math.Min(4,failures+1);next=now.AddSeconds(75*(1<<(failures-1)));}
   Tick();
 }
 void Drop(){
   frames.Stop();
   if(face!=null){var old=face;face=null;old.Dispose();}
 }
 void Fallback(){
   if(closing)return;
   frames.Stop();
   if(face!=null && Shell.IsWindow(face.Handle) && Shell.IsWindowVisible(face.Handle))Shell.ShowWindow(face.Handle,0);
   if(fallback==null){
      icon=Face.IconImage();fallback=new NotifyIcon{Icon=icon};
      fallback.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Right)Menu();else Request(true);};
   }
   string s=(error==null?"":"旧值 ")+(sample==null?"Codex "+(error??"正在获取"):sample.Summary);
   string hint=s.Length>63?s.Substring(0,63):s;
   if(fallback.Text!=hint)fallback.Text=hint;
   if(!fallback.Visible)fallback.Visible=true;
 }
 void Layout(DateTime now){
   if(arranging||closing)return;
   arranging=true;
   try{Place(now);}finally{arranging=false;}
 }
 void Place(DateTime now){
   IntPtr current=Shell.Taskbar();
   if(bar!=current||!Shell.IsWindowVisible(list)||!Shell.IsWindowVisible(notify)||!Shell.IsChild(current,list)||!Shell.IsChild(current,notify)){
     Drop();bar=current;list=Shell.Descendant(bar,"MSTaskListWClass");
     notify=Shell.Descendant(bar,"TrayNotifyWnd");layoutAt=DateTime.MinValue;
   }
   if(bar==IntPtr.Zero||list==IntPtr.Zero||notify==IntPtr.Zero){Fallback();return;}
   var r=Shell.Box(bar);var lr=Shell.Box(list);var tr=Shell.Box(notify);
   bool changed=Changed(lastList,lr)||Changed(lastTray,tr)||Changed(lastBar,r);
   lastList=lr;lastTray=tr;lastBar=r;
   if(r.W<=r.H||r.H<20||tr.L<=lr.L||lr.W<=0||tr.W<=0){layoutAt=now.AddSeconds(2);Fallback();return;}
   if(changed||now>=layoutAt){
     buttonRight=Shell.LastButton(list,false);
     layoutAt=now.AddMilliseconds(pref.AfterApps?500:2000);
   }
   int dpi=Math.Max(96,(int)Shell.GetDpiForWindow(bar));
   double scale=Math.Min(dpi/120.0,r.H/38.0);
   int h=Math.Min(r.H,(int)Math.Round(38*scale)),gap=Math.Max(4,(int)(6*scale));
   int w=(int)Math.Round(pref.Width(sample!=null&&sample.Rows.Length>1)*scale);
   int? dock=Shell.DockX(lr.L,lr.R,tr.L,buttonRight,w,gap,pref.AfterApps);
   if(!dock.HasValue||w<100){layoutAt=now.AddMilliseconds(500);Fallback();return;}
   int x=dock.Value,y=r.T+(r.H-h)/2;
   if(face==null||!Shell.IsWindow(face.Handle)||Shell.GetParent(face.Handle)!=bar){
     Drop();face=new Meter(bar,Menu,delegate{Request(true);},pref);
     if(Shell.GetParent(face.Handle)!=bar){Drop();Fallback();return;}
   }
   wanted=new Shell.Rect{L=x,T=y,R=x+w,B=y+h};
   var actual=Shell.Box(face.Handle);
   bool moved=actual.L!=x||actual.T!=y||actual.W!=w||actual.H!=h||!Shell.IsWindowVisible(face.Handle);
   if(moved||Shell.WindowFromPoint(new Shell.Pt{X=x+w/2,Y=y+h/2})==list){
     var pt=new Shell.Pt{X=x,Y=y};
     if(!Shell.ScreenToClient(bar,ref pt)||!Shell.SetWindowPos(face.Handle,IntPtr.Zero,pt.X,pt.Y,w,h,0x50)){Fallback();return;}
   }
   try{face.Change(sample,error,light,moved);}
   catch(InvalidOperationException){
     if(!pref.Transparent)throw;
     pref.Transparent=false;Drop();Place(now);return;
   }
   frames.Enabled=pref.Animated && Shell.IsWindowVisible(face.Handle);
   if(fallback!=null&&fallback.Visible)fallback.Visible=false;
 }
 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string RunName="LocalCodexMeter_6F5E1A9A";
 static string Cmd { get{return "\""+Application.ExecutablePath+"\"";} }
 static bool Starts(){
    try{return string.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\"+RunKey,RunName,null) as string,Cmd,StringComparison.OrdinalIgnoreCase);}catch{return false;}
 }
 static void Toggle(){
   try{
     using(var k=Registry.CurrentUser.CreateSubKey(RunKey)){
       if(Starts())k.DeleteValue(RunName,false);
       else if(k.GetValue(RunName)==null)k.SetValue(RunName,Cmd,RegistryValueKind.String);
       else throw new InvalidOperationException();
     }
   }catch{MessageBox.Show("无法更改本程序的登录启动设置，已保留原设置。","Codex 额度");}
 }
 static void Item(IntPtr menu,int id,string label,bool on){
   AppendMenu(menu,on?8u:0u,new UIntPtr((uint)id),label);
 }
 static void ChildMenu(IntPtr parent,IntPtr sub,string label){
   AppendMenu(parent,0x10,new UIntPtr((ulong)sub.ToInt64()),label);
 }
 void ThemeMenu(IntPtr menu){
   Item(menu,80,"主题预览与选择…",false);
   IntPtr themes=CreatePopupMenu();ChildMenu(menu,themes,"主题  ·  "+Themes.Names[pref.Theme]);
   foreach(int i in Themes.Order){
      if(i==1||i==0||i==6||i==8||i==10)AppendMenu(themes,0x800,UIntPtr.Zero,null);
      Item(themes,100+i,Themes.Names[i],pref.Theme==i);
   }
 }
 void StyleMenu(IntPtr menu){
   Item(menu,10,"透明背景",pref.Transparent);
   Item(menu,11,"动态背景",pref.Animated);
   IntPtr shape=CreatePopupMenu(),size=CreatePopupMenu(),color=CreatePopupMenu();
   ChildMenu(menu,shape,"进度样式");ChildMenu(menu,size,"横条粗细");ChildMenu(menu,color,"进度颜色");
   for(int i=0;i<4;i++)Item(shape,i+20,Appearance.Names[i],pref.Mode==i);
   for(int i=1;i<=3;i++)Item(size,i+30,new string[]{"细","标准","粗"}[i-1],pref.Stroke==i);
   for(int i=0;i<Appearance.Palette.Length;i++)Item(color,40+i,Appearance.Colors[i],pref.ColorCode==Appearance.Palette[i]);
   Item(color,49,"自定义颜色…",Array.IndexOf(Appearance.Palette,pref.ColorCode)<0);
   Item(menu,50,"恢复默认外观",false);
 }
 void SetStyle(int id){
   if(!pref.Apply(id))return;
   layoutAt=DateTime.MinValue;Drop();Tick();
   if(!pref.Save())MessageBox.Show("本次显示已更改，但未能保存外观。","Codex 额度");
 }
 void Menu(){
    if(showingMenu||closing)return;
    showingMenu=true;
    IntPtr popup=CreatePopupMenu();int action=0;
    try{
      AppendMenu(popup,1,UIntPtr.Zero,"刻度 · Codex   2.1.3   |   每 5 分钟刷新");
      if(sample!=null){
        foreach(var a in sample.Rows)AppendMenu(popup,1,UIntPtr.Zero,
           (a.Duration==10080?"每周":a.Duration==300?"5 小时":a.Label)+"   "+(a.Due?"等待刷新":"剩余 "+a.Percent)+"   "+(a.Reset.HasValue?a.Reset.Value.ToLocalTime().ToString("MM/dd HH:mm:ss")+"  "+a.ResetLabel(DateTime.UtcNow):"未返回重置时间"));
        AppendMenu(popup,1,UIntPtr.Zero,"上次成功  "+sample.Sampled.ToLocalTime().ToString("MM/dd HH:mm:ss"));
      }
      if(error!=null)AppendMenu(popup,1,UIntPtr.Zero,error+"，将自动重试");
      AppendMenu(popup,0x800,UIntPtr.Zero,null);
      bool wait=busy||(DateTime.UtcNow-last).TotalSeconds<15;
      AppendMenu(popup,wait?1u:0u,new UIntPtr(1),busy?"正在刷新…":wait?"刚刚刷新":"立即刷新");
      AppendMenu(popup,0x800,UIntPtr.Zero,null);
      IntPtr placement=CreatePopupMenu();ChildMenu(popup,placement,"任务栏位置");
      Item(placement,60,"紧贴通知区左侧",!pref.AfterApps);
      Item(placement,61,"跟随最后一个应用图标",pref.AfterApps);
      ThemeMenu(popup);
      StyleMenu(popup);
      AppendMenu(popup,0x800,UIntPtr.Zero,null);
      AppendMenu(popup,Starts()?8u:0u,new UIntPtr(2),"登录 Windows 后自动启动");
      AppendMenu(popup,0x800,UIntPtr.Zero,null);
      AppendMenu(popup,0,new UIntPtr(3),"退出刻度");
      Point p=Cursor.Position;Shell.SetForegroundWindow(Handle);
      action=TrackPopupMenuEx(popup,0x102,p.X,p.Y,Handle,IntPtr.Zero);
      PostMessage(Handle,0,IntPtr.Zero,IntPtr.Zero);
    }finally{DestroyMenu(popup);showingMenu=false;}
    if(action==80){
      if(!showingMenu){
       showingMenu=true;
       try{
        using(var gallery=new Gallery(pref,sample,error,light)){
          if(gallery.ShowDialog()==DialogResult.OK){pref.Animated=gallery.Animated;pref.Transparent=gallery.Transparent;SetStyle(100+gallery.Selection);}
        }
       }finally{showingMenu=false;}
      }
    }else if(action>=10)SetStyle(action);
    if(action==1)Request(true);if(action==2)Toggle();if(action==3)Application.ExitThread();
 }
 protected override void WndProc(ref Message m){
   if(m.Msg==StyleMsg){
      int n=unchecked((int)m.WParam.ToInt64());
      if((n>=100&&n<100+Themes.Names.Length)||n==10||n==11||(n>=20&&n<=23)||(n>=31&&n<=33)||(n>=40&&n<=44)||n==50||n==60||n==61)SetStyle(n);
      return;
   }
   if(m.Msg==DoneMsg){Done();return;}
   if(m.Msg==RefreshMsg){Request(true);return;}
   if(m.Msg==StopMsg||m.Msg==0x10){Application.ExitThread();return;}
   if((taskbarCreated!=0&&m.Msg==taskbarCreated)||m.Msg==0x7e||m.Msg==0x1a||m.Msg==0x31a||m.Msg==0x2e0){
      layoutAt=DateTime.MinValue;Theme();list=IntPtr.Zero;
   }
   if(m.Msg==0x218 && (m.WParam.ToInt32()==18||m.WParam.ToInt32()==7))next=DateTime.MinValue;
   base.WndProc(ref m);
 }
 public void Dispose(){
   lock(sync){closing=true;}
   dockWatch.Stop();dockWatch.Dispose();timer.Stop();timer.Dispose();Drop();frames.Dispose();
   if(fallback!=null){fallback.Visible=false;fallback.Dispose();}
   if(icon!=null)icon.Dispose();
   if(Handle!=IntPtr.Zero)DestroyHandle();
 }
}
internal static class Program {
 const string Instance=@"Local\LocalCodexMeter.6F5E1A9A";
 [STAThread] static int Main(string[] args){
   if(args.Length!=0){
     IntPtr h=Shell.FindWindow(null,Manager.Tag);
     if(args[0]=="--status"){return Check(h,args.Length==2&&args[1]=="--details");}
     if(h!=IntPtr.Zero&&args.Length==2&&args[0]=="--appearance"){
        int n;
        if(!int.TryParse(args[1],out n))return 2;
        return Manager.PostMessage(h,Manager.StyleMsg,new IntPtr(n),IntPtr.Zero)?0:2;
     }
     if(h!=IntPtr.Zero&&(args[0]=="--refresh"||args[0]=="--stop"))
       return Manager.PostMessage(h,args[0]=="--refresh"?Manager.RefreshMsg:Manager.StopMsg,IntPtr.Zero,IntPtr.Zero)?0:2;
     return 2;
   }
   bool first;
   using(var mutex=new Mutex(true,Instance,out first)){
     if(!first){
       var host=Shell.FindWindow(null,Manager.Tag);
       if(host!=IntPtr.Zero)Manager.PostMessage(host,Manager.RefreshMsg,IntPtr.Zero,IntPtr.Zero);
       return 0;
     }
     Application.EnableVisualStyles();
     using(var host=new Manager())Application.Run();
     GC.KeepAlive(mutex);
   }
   return 0;
 }
 static int Check(IntPtr host,bool details){
   try{Console.OutputEncoding=new UTF8Encoding(false);}catch(IOException){}
   if(host==IntPtr.Zero){Console.WriteLine("Not running");return 2;}
   uint id;Shell.GetWindowThreadProcessId(host,out id);
   IntPtr bar=Shell.Taskbar(),meter=IntPtr.Zero;
   if(bar!=IntPtr.Zero)Shell.EnumChildWindows(bar,delegate(IntPtr c,IntPtr d){
     uint pid;Shell.GetWindowThreadProcessId(c,out pid);
     if(pid==id && Shell.GetParent(c)==bar && Shell.IsWindowVisible(c)){meter=c;return false;}return true;
   },IntPtr.Zero);
   Console.WriteLine((details?"pid="+id+" ":"")+"attached="+(meter!=IntPtr.Zero));
   if(meter==IntPtr.Zero)return 3;
   var r=Shell.Box(meter);var tray=Shell.Box(Shell.Descendant(bar,"TrayNotifyWnd"));var b=Shell.Box(bar);
   int last=Shell.LastButton(Shell.Descendant(bar,"MSTaskListWClass"),false),hit=0;
   foreach(int x in new[]{r.L+3,(r.L+r.R)/2,r.R-4})foreach(int y in new[]{r.T+3,(r.T+r.B)/2,r.B-4})
     if(Shell.WindowFromPoint(new Shell.Pt{X=x,Y=y})==meter)hit++;
   Console.WriteLine("version=2.1.3");
   Console.WriteLine("layered="+((Shell.GetWindowLong(meter,-20)&0x80000)!=0));
   Console.WriteLine("parent="+Shell.ClassName(Shell.GetParent(meter))+" points="+hit+"/9");
   if(details){
      Console.WriteLine("rect="+r+" dpi="+Shell.GetDpiForWindow(bar)+" lastButton="+last+" trayLeft="+tray.L);
      var s=new StringBuilder(256);Shell.GetWindowText(meter,s,256);
      Console.WriteLine(s.ToString());
   }
   return hit==9&&last>=0&&r.L>=last&&r.R<=tray.L&&r.T>=b.T&&r.B<=b.B?0:4;
 }
}
}
