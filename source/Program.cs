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
[assembly: AssemblyVersion("2.3.2.0")]
[assembly: AssemblyFileVersion("2.3.2.0")]
[assembly: AssemblyInformationalVersion("2.3.2")]
namespace LocalQuota {
sealed class Manager : NativeWindow,IDisposable {
 internal const string Tag="LocalCodexMeter.Manager.6F5E1A9A";
 internal const int RefreshMsg=0x8000+116, StopMsg=0x8000+117,StyleMsg=0x8000+119;
 readonly Appearance pref=Appearance.Load();
 [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool AppendMenu(IntPtr h,uint flags,UIntPtr id,string text);
 [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr h);
 [DllImport("user32.dll")] static extern int TrackPopupMenuEx(IntPtr menu,uint flags,int x,int y,IntPtr host,IntPtr extra);
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 readonly System.Windows.Forms.Timer dockWatch=new System.Windows.Forms.Timer();
 readonly System.Windows.Forms.Timer frames=new System.Windows.Forms.Timer();
 NotifyIcon fallback;
 readonly Icon[] trayIcons=new Icon[20];
 IpRegionHistory regions;
 DateTime seenIp,checkedHour;
 bool previousIpAlert,previousIpKnown;
 Meter face;
 readonly uint taskbarCreated;
 DateTime layoutAt=DateTime.MinValue,lastTick=DateTime.UtcNow;
 bool light,closing,showingMenu;
 readonly ActivityMeter activity=new ActivityMeter();
 LocalActivity local;
 readonly UsageSampler week=new UsageSampler();
 readonly MonitorFeeds feeds=new MonitorFeeds();
 readonly Stopwatch uptime=Stopwatch.StartNew();
 readonly HoverController hover;
 readonly AccountRefresh account;
 Reading sample {get{return account.Sample;}}
 string error {get{return account.Error;}}
 int lastCooldown;
 long nextWebTick;
 bool lastValid;
 internal const int SafeStatus=0x8000+120, ResetStatus=0x8000+121;
 void ArmHint(){
   if(!closing&&!showingMenu&&face!=null)hover.Arm(face.Handle);
 }
 void PaintPulse(DateTime now){
   bool active=pref.Dot&&activity.Active(now), valid=pref.Dot&&activity.Available(now);
   bool phase=(uptime.ElapsedMilliseconds/500)%2==0;
   bool bright=active&&phase,ipBright=pref.IpAlert&&phase;
   bool changedIp=pref.IpAlert!=previousIpAlert||pref.IpKnown!=previousIpKnown;
   previousIpAlert=pref.IpAlert;previousIpKnown=pref.IpKnown;
   if(valid!=lastValid||active!=pref.Consuming){lastValid=valid;hover.Update();}
   if(!changedIp&&pref.Consuming==active&&pref.Bright==bright&&pref.IpBright==ipBright)return;
   pref.IpBright=ipBright;
   pref.Consuming=active;pref.Bright=bright;
   hover.Pulse();
   if(fallback!=null&&fallback.Visible)TrayState();
   if(face!=null&&Shell.IsWindowVisible(face.Handle))try{face.Redraw();}catch(InvalidOperationException){Fallback();}
 }
 void WatchTokens(){
   if(local!=null){local.Dispose();local=null;}
   if(pref.Dot&&pref.LocalTokens)try{local=new LocalActivity(LocalActivity.Folder());}catch(Exception){}
 }
 void UpdateRegions(DateTime now){
   if(!pref.ShowIpLamp){
      regions=null;seenIp=feeds.Ip.At;checkedHour=DateTime.MinValue;
      pref.IpKnown=pref.IpAlert=false;pref.RegionSummary=null;return;
   }
   if(regions==null)regions=new IpRegionHistory();
   var ip=feeds.Ip;
   var hour=now.Date.AddHours(now.Hour);
   if(ip.At==seenIp&&hour==checkedHour)return;
   string code=ip.Data==null?null:ip.Data.CountryCode;
   if(ip.At!=seenIp&&ip.At!=DateTime.MinValue&&!String.IsNullOrEmpty(code))
       regions.Observe(ip.At,code);
   checkedHour=hour;seenIp=ip.At;
   pref.IpKnown=!String.IsNullOrEmpty(code);
   pref.IpAlert=pref.IpKnown&&regions.Alert(now,code);
   pref.RegionSummary=regions.Summary(now);
   hover.Update();
 }
 void SampleTick(){
   if(closing)return;
   long ms=uptime.ElapsedMilliseconds;
   if(ms>=nextWebTick){
     nextWebTick=ms+1000;
     if(feeds.Tick(pref,ms)|week.Step(pref,ms,DateTime.Now))hover.Update();
     UpdateRegions(DateTime.UtcNow);
   }
   var now=DateTime.UtcNow;
   if(local!=null&&local.Tick(ms))activity.Signal(now);
   if(account.Step(ms,now,pref.Dot)){
      hover.Update();
      try{Layout(now);}catch{Fallback();}
   }
   int cool=account.Cooldown(ms);
   if(cool!=lastCooldown){lastCooldown=cool;hover.Update();}
   PaintPulse(now);
 }
 IntPtr bar,list,notify;
 int buttonRight=-1;
 Shell.Rect lastList,lastTray,lastBar,wanted;
 bool arranging;
 static bool Changed(Shell.Rect x,Shell.Rect y){return x.L!=y.L||x.R!=y.R||x.T!=y.T||x.B!=y.B;}
 internal Manager(){
   // Keep certificate/hostname verification enabled. Require modern TLS on older .NET defaults.
   System.Net.ServicePointManager.SecurityProtocol=(System.Net.SecurityProtocolType)3072;
   account=new AccountRefresh(activity,Cli.Read);
   hover=new HoverController(pref,feeds,activity,RefreshAll,delegate{return account.Info(uptime.ElapsedMilliseconds);});
   WatchTokens();
   taskbarCreated=Shell.RegisterWindowMessage("TaskbarCreated");
   CreateHandle(new CreateParams{Caption=Tag,Style=unchecked((int)0x80000000),ExStyle=0x08000080,Width=0,Height=0});
   Theme();
   frames.Interval=125;
   frames.Tick+=delegate{
      if(closing||!pref.Animated||face==null||!Shell.IsWindowVisible(face.Handle)){frames.Stop();return;}
      try{face.Redraw();}catch{frames.Stop();}
   };
   dockWatch.Interval=250;
   dockWatch.Tick+=delegate{SampleTick();CheckDock();};
   dockWatch.Start();
   timer.Interval=4000;timer.Tick+=delegate{Tick();};timer.Start();Tick();SampleTick();
 }
 void Theme(){
   try{light=Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0))==1;}catch{light=false;}
 }
 void Tick(){
   if(closing)return;
   var now=DateTime.UtcNow;
   if((now-lastTick).TotalMinutes>3||now<lastTick.AddSeconds(-10)){account.Wake();layoutAt=DateTime.MinValue;PaintPulse(now);}
   lastTick=now;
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
 void RefreshAll(){
   if(closing)return;
   long ms=uptime.ElapsedMilliseconds;
   if(account.Busy||account.Cooldown(ms)>0)return;
   // Dispatch quota first. Each enabled source applies only its own sampling gate.
   account.Step(ms,DateTime.UtcNow,pref.Dot,true,true);
   feeds.Tick(pref,ms,true);
   if(pref.Week)week.Step(pref,ms,DateTime.Now,true);
   hover.Update();
 }
 void RefreshQuota(){
   if(closing)return;
   if(account.Step(uptime.ElapsedMilliseconds,DateTime.UtcNow,pref.Dot,true,false))hover.Update();
 }
 void Drop(){
   if(face!=null)hover.Close();
   frames.Stop();
   if(face!=null){var old=face;face=null;old.Dispose();}
 }
 void TrayState(){
   int dot=!pref.Dot?0:!pref.Consuming?1:pref.Bright?3:2;
   int ip=Face.IpState(pref),index=(ip+1)*4+dot;
   Icon wantedIcon=trayIcons[index]??(trayIcons[index]=Face.IconImage(dot,ip));
   if(fallback.Icon!=wantedIcon)fallback.Icon=wantedIcon;
 }
 void Fallback(){
   if(closing)return;
   frames.Stop();
   if(face!=null && Shell.IsWindow(face.Handle) && Shell.IsWindowVisible(face.Handle)){hover.Close();Shell.ShowWindow(face.Handle,0);}
   if(fallback==null){
      fallback=new NotifyIcon();
      fallback.MouseMove+=delegate{if(!closing&&!showingMenu)hover.Arm(IntPtr.Zero);};
      fallback.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Right)Menu();else RefreshQuota();};
   }
   TrayState();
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
     Drop();face=new Meter(bar,Menu,delegate{RefreshQuota();},pref,ArmHint);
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
   if(fallback!=null&&fallback.Visible){hover.Close();fallback.Visible=false;}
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
      if(i==17||i==19||i==0||i==12||i==1)AppendMenu(themes,0x800,UIntPtr.Zero,null);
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
   if(id==73||id==75){account.ResetUsage();WatchTokens();PaintPulse(DateTime.UtcNow);}
   if(id==78){hover.Close();week.Step(pref,uptime.ElapsedMilliseconds,DateTime.Now);}
   if(id>=70&&id<=76){
      hover.Close();feeds.Tick(pref,uptime.ElapsedMilliseconds);
      UpdateRegions(DateTime.UtcNow);PaintPulse(DateTime.UtcNow);
   }
   layoutAt=DateTime.MinValue;Drop();Tick();
   if(!pref.Save())MessageBox.Show("本次显示已更改，但未能保存外观。","Codex 额度");
 }
 void AddRefreshItems(IntPtr popup){
      bool busy=account.Busy;
      int seconds=account.Cooldown(uptime.ElapsedMilliseconds);
      uint flags=busy||seconds>0?1u:0u;
      string suffix=busy?"   ·   刷新中":seconds>0?"   ·   "+seconds+" 秒":"";
      AppendMenu(popup,flags,new UIntPtr(4),"立即刷新全部"+suffix);
      AppendMenu(popup,flags,new UIntPtr(1),"仅刷新额度"+suffix);
 }
 void Menu(){
    if(showingMenu||closing)return;
    hover.Close();showingMenu=true;
    IntPtr popup=CreatePopupMenu();int action=0;
    try{
      AppendMenu(popup,1,UIntPtr.Zero,"刻度 · Codex   2.3.2   |   额度每 5 分钟刷新");
      if(sample!=null){
        foreach(var a in sample.Rows)AppendMenu(popup,1,UIntPtr.Zero,
           (a.Duration==10080?"每周":a.Duration==300?"5 小时":a.Label)+"   "+(a.Due?"等待刷新":"剩余 "+a.Percent)+"   "+(a.Reset.HasValue?a.Reset.Value.ToLocalTime().ToString("MM/dd HH:mm:ss")+"  "+a.ResetLabel(DateTime.UtcNow):"未返回重置时间"));
        AppendMenu(popup,1,UIntPtr.Zero,"上次成功  "+sample.Sampled.ToLocalTime().ToString("MM/dd HH:mm:ss"));
      }
      if(error!=null)AppendMenu(popup,1,UIntPtr.Zero,error+"，将自动重试");
      AppendMenu(popup,0x800,UIntPtr.Zero,null);
      AddRefreshItems(popup);
      AppendMenu(popup,0x800,UIntPtr.Zero,null);
      IntPtr placement=CreatePopupMenu();ChildMenu(popup,placement,"任务栏位置");
      Item(placement,60,"紧贴通知区左侧",!pref.AfterApps);
      Item(placement,61,"跟随最后一个应用图标",pref.AfterApps);
      IntPtr insight=CreatePopupMenu();ChildMenu(popup,insight,"悬停面板与用量指示");
      Item(insight,70,"模型测评   ·   CodexRadar   /   30 分钟",pref.Radar);
      Item(insight,74,"重置预测与历史   ·   AI 哨兵   /   30 分钟",pref.Reset);
      Item(insight,71,"出口 IP 与风险   ·   IPPure   /   10 分钟",pref.Ip);
      Item(insight,72,"遮挡 IP 和地区",pref.MaskIp);
      if(pref.Ip)Item(insight,76,"IP 灯   ·   每小时记录一次地区，统计近 24 小时",pref.IpLamp);
      if(pref.ShowIpLamp){
          string state=!pref.IpKnown?"灰灯  ·  暂无地区":pref.IpAlert?"橙灯闪烁  ·  出口地区改变":"蓝灯  ·  常用地区";
          AppendMenu(insight,1,UIntPtr.Zero,state+(pref.MaskIp?"":"    "+pref.RegionSummary));
      }
      Item(insight,77,"清空本机 IP 地区记录",false);
      AppendMenu(insight,0x800,UIntPtr.Zero,null);
      Item(insight,78,"近七天用量   ·   只读本机任务和 Token 计数",pref.Week);
      Item(insight,73,"用量圆点   ·   每分钟比较账户用量",pref.Dot);
      if(pref.Dot)Item(insight,75,"本机即时检测   ·   只读会话 Token 计数",pref.LocalTokens);
      if(pref.Dot&&pref.LocalTokens&&(local==null||!local.Ready))
         AppendMenu(insight,1,UIntPtr.Zero,"本机检测不可用，仍按分钟比较账户用量");
      AppendMenu(insight,1,UIntPtr.Zero,activity.Local(DateTime.UtcNow)?"检测到本机 Token 增量":activity.Active(DateTime.UtcNow)?"检测到账户用量增加":activity.Available(DateTime.UtcNow)?(activity.Comparable?"等待下次采样，未检测到新增":"等待下次比较"):"无可用用量样本");
      ThemeMenu(popup);
      StyleMenu(popup);
      AppendMenu(popup,0x800,UIntPtr.Zero,null);
      AppendMenu(popup,LoginStart.Starts()?8u:0u,new UIntPtr(2),"登录 Windows 后自动启动");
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
    }else if(action==77){
      var history=regions??new IpRegionHistory();bool cleared=history.Clear();
      pref.IpKnown=pref.IpAlert=false;pref.RegionSummary=history.Summary(DateTime.UtcNow);
      seenIp=feeds.Ip.At;PaintPulse(DateTime.UtcNow);hover.Update();
      if(!cleared)MessageBox.Show("本次运行的地区记录已清空，无法确认本地记录文件已清除。请检查同名文件或目录权限。","刻度 · IP 灯");
    }else if(action>=10)SetStyle(action);
    if(action==4)RefreshAll();
    if(action==1)RefreshQuota();if(action==2)LoginStart.Toggle();if(action==3)Application.ExitThread();
 }
 protected override void WndProc(ref Message m){
   // Local diagnostics only expose availability and counts, never IP, scores, quota or tokens.
   if(m.Msg==ResetStatus){
      var reset=feeds.Reset;var data=reset.Data;
      var pending=data==null?null:data.Pending;
      int state=(pref.Reset?1:0)|(reset.Busy?2:0)|(reset.Failed?4:0)|(data==null?0:8)|
          (pending!=null&&pending.Current(DateTime.UtcNow)?16:0)|(data==null?0:data.History.Length<<5)|
          (local!=null&&local.Ready?128:0)|(activity.Local(DateTime.UtcNow)?256:0)|(pref.Consuming?512:0)|(pref.Bright?1024:0)|(pref.ShowIpLamp?2048:0)|(pref.IpKnown?4096:0)|(pref.IpAlert?8192:0)|
          (pref.Week?16384:0)|(week.Busy?32768:0)|(pref.WeekData!=null?65536:0)|(pref.WeekData!=null&&pref.WeekData.Partial?131072:0);
      if(pref.WeekData!=null){
          foreach(long amount in pref.WeekData.Tokens)if(amount>0){state|=262144;break;}
          foreach(int tasks in pref.WeekData.Tasks)if(tasks>0){state|=524288;break;}
      }
      m.Result=new IntPtr(state);return;
   }
   if(m.Msg==SafeStatus){
      var d=feeds.Radar.Data;var i=feeds.Ip.Data;
      int flags=(d==null?0:d.Rows.Length)|(i!=null?128:0)|(i!=null&&i.Risk.HasValue?256:0)|
        (activity.Available(DateTime.UtcNow)?512:0)|(sample!=null&&!sample.Due&&error==null?1024:0)|
        (feeds.Radar.Failed?2048:0)|(feeds.Ip.Failed?4096:0)|(pref.Dot?8192:0)|(activity.Comparable&&activity.Available(DateTime.UtcNow)?16384:0);
      flags|=(account.Busy?32768:0)|((account.Successes&32767)<<16);
      m.Result=new IntPtr(flags);return;
   }
   if(m.Msg==StyleMsg){
      int n=unchecked((int)m.WParam.ToInt64());
      if((n>=100&&Themes.Available(n-100))||n==10||n==11||(n>=20&&n<=23)||(n>=31&&n<=33)||(n>=40&&n<=44)||n==50||n==60||n==61)SetStyle(n);
      return;
   }
   if(m.Msg==RefreshMsg){RefreshQuota();return;}
   if(m.Msg==StopMsg||m.Msg==0x10){Application.ExitThread();return;}
   if((taskbarCreated!=0&&m.Msg==taskbarCreated)||m.Msg==0x7e||m.Msg==0x1a||m.Msg==0x31a||m.Msg==0x2e0){
      layoutAt=DateTime.MinValue;Theme();list=IntPtr.Zero;
   }
   if(m.Msg==0x218 && (m.WParam.ToInt32()==18||m.WParam.ToInt32()==7)){
      account.Wake();PaintPulse(DateTime.UtcNow);hover.Close();
   }
   base.WndProc(ref m);
 }
 public void Dispose(){
   closing=true;
   week.Dispose();
   if(local!=null)local.Dispose();
   feeds.Stop();
   dockWatch.Stop();dockWatch.Dispose();timer.Stop();timer.Dispose();Drop();hover.Dispose();frames.Dispose();
   if(fallback!=null){fallback.Visible=false;fallback.Dispose();}
   foreach(var image in trayIcons)if(image!=null)image.Dispose();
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
 [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h,int msg,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr result);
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
   IntPtr value;
   if(SendMessageTimeout(host,Manager.SafeStatus,IntPtr.Zero,IntPtr.Zero,2,800,out value)!=IntPtr.Zero){
      int flags=(int)value;
      Console.WriteLine("radarRows="+(flags&127)+" ipReady="+((flags&128)!=0)+" riskReady="+((flags&256)!=0)+" usageReady="+((flags&512)!=0)+" quotaReady="+((flags&1024)!=0));
      Console.WriteLine("quotaBusy="+((flags&32768)!=0)+" successfulReads="+(flags>>16));
      Console.WriteLine("radarFailed="+((flags&2048)!=0)+" ipFailed="+((flags&4096)!=0)+" dotEnabled="+((flags&8192)!=0)+" comparisonReady="+((flags&16384)!=0));
   }
   if(SendMessageTimeout(host,Manager.ResetStatus,IntPtr.Zero,IntPtr.Zero,2,800,out value)!=IntPtr.Zero){
      int state=(int)value;
      Console.WriteLine("resetEnabled="+((state&1)!=0)+" resetBusy="+((state&2)!=0)+" resetFailed="+((state&4)!=0)+
          " resetReady="+((state&8)!=0)+" forecast="+((state&16)!=0)+" historyCount="+((state>>5)&3));
      Console.WriteLine("ipLamp="+((state&2048)!=0)+" regionAvailable="+((state&4096)!=0)+" regionAlert="+((state&8192)!=0));
      Console.WriteLine("weekEnabled="+((state&16384)!=0)+" weekBusy="+((state&32768)!=0)+" weekReady="+((state&65536)!=0)+
          " partial="+((state&131072)!=0)+" hasTokens="+((state&262144)!=0)+" hasTasks="+((state&524288)!=0));
      Console.WriteLine("localWatch="+((state&128)!=0)+" recentTokens="+((state&256)!=0)+" pulse="+
          ((state&512)==0?"idle":(state&1024)!=0?"bright":"dim"));
   }
   if(meter==IntPtr.Zero)return 3;
   var r=Shell.Box(meter);var tray=Shell.Box(Shell.Descendant(bar,"TrayNotifyWnd"));var b=Shell.Box(bar);
   int last=Shell.LastButton(Shell.Descendant(bar,"MSTaskListWClass"),false),hit=0;
   foreach(int x in new[]{r.L+3,(r.L+r.R)/2,r.R-4})foreach(int y in new[]{r.T+3,(r.T+r.B)/2,r.B-4})
     if(Shell.WindowFromPoint(new Shell.Pt{X=x,Y=y})==meter)hit++;
   Console.WriteLine("version=2.3.2");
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
