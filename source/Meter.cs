using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LocalQuota {
static class Face {
 static Color C(int r,int g,int b){return Color.FromArgb(r,g,b);}
 static void Label(Graphics g,string text,string family,FontStyle style,float size,Color color,float x,float top,float width,float h,StringAlignment side){
  using(var font=new Font(family,size,style,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(color))
  using(var f=new StringFormat(StringFormat.GenericTypographic)) {
    f.FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.NoClip;
    f.Alignment=side;f.LineAlignment=StringAlignment.Center;
    while(size>8 && g.MeasureString(text,font,Int32.MaxValue,f).Width>width+1) {
       Label(g,text,family,style,size-0.5f,color,x,top,width,h,side);return;
    }
    g.DrawString(text,font,brush,new RectangleF(x,top,width,h),f);
  }
 }
 static void Ring(Graphics g,float x,float y,float size,Color c,Color track,double value){
   float r=size*0.44f;
   using(var pen=new Pen(track,Math.Max(1.5f,size*0.075f)))g.DrawEllipse(pen,x-r,y-r,2*r,2*r);
   using(var pen=new Pen(c,Math.Max(1.5f,size*0.075f))){
     pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;
     if(value>0)g.DrawArc(pen,x-r,y-r,2*r,2*r,-90,(float)(360*value));
     pen.Width=Math.Max(1.4f,size*.065f);pen.LineJoin=LineJoin.Round;
     g.DrawLines(pen,new[]{new PointF(x-.17f*size,y-.12f*size),new PointF(x-.05f*size,y),new PointF(x-.17f*size,y+.12f*size)});
     g.DrawLine(pen,x+.04f*size,y+.12f*size,x+.19f*size,y+.12f*size);
   }
 }
 static void Lamp(Graphics g,float x,float y,float k,Color color,bool lit){
    float r=Math.Max(2.6f,(lit?4.05f:3.45f)*k);
    if(lit)using(var halo=new SolidBrush(Color.FromArgb(80,color)))g.FillEllipse(halo,x-r*1.65f,y-r*1.65f,r*3.3f,r*3.3f);
    using(var edge=new SolidBrush(Color.FromArgb(160,12,24,31)))g.FillEllipse(edge,x-r-.8f,y-r-.8f,r*2+1.6f,r*2+1.6f);
    using(var ink=new SolidBrush(color))g.FillEllipse(ink,x-r,y-r,r*2,r*2);
 }
 internal static Color IpColor(int state){
    return state==3?C(255,154,43):state==2?C(131,65,28):state==1?C(71,173,255):C(142,152,164);
 }
 internal static int IpState(Appearance p){return !p.ShowIpLamp?-1:!p.IpKnown?0:p.IpAlert?(p.IpBright?3:2):1;}
 public static void Paint(Graphics g,int w,int h,Reading data,string reason,bool light,Appearance pref=null,float phase=-1f){
   if(pref==null)pref=new Appearance{Transparent=false,Mode=1};
   light=Themes.Light(pref.Theme,light,pref.Transparent);
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=pref.Transparent?TextRenderingHint.AntiAliasGridFit:TextRenderingHint.ClearTypeGridFit;
   var bg=light?C(239,244,247):C(28,33,39);
   var fg=light?C(24,42,51):C(243,247,250);
   var sub=light?C(41,65,81):C(213,222,232);
   var track=light?C(198,213,220):C(64,78,88);
   var normal=Themes.Hue(pref.Theme,light);
   if(pref.Theme!=0){
     fg=light?C(16,29,42):C(249,250,254);
     sub=light?C(29,48,61):C(224,234,245);
   }
   var warn=light?C(152,69,0):C(255,192,92);
   var critical=light?C(171,37,32):C(255,127,116);
   DateTime now=DateTime.UtcNow;
   bool two=data!=null&&data.Rows.Length==2;
   float k=Math.Min(h/38f,w/(float)pref.Width(two));
   float stroke=Math.Max(1,(float)Math.Round(pref.Stroke*k));
   float cut=pref.Bar?stroke+1:0;
   float line=(38*k-cut)/2,fy=(h-38*k)/2;
   if(pref.Transparent)track=light?Color.FromArgb(60,0,0,0):Color.FromArgb(65,255,255,255);
   var row=data==null?null:data.Rows[0];
   bool stale=!string.IsNullOrEmpty(reason);
   bool expired=row!=null&&row.Due;
   var accent=stale?warn:row==null||expired?sub:row.Left<=10?critical:row.Left<=20?warn:normal;
   // One alpha step keeps the whole area clickable on a color-keyed desktop.
   g.Clear(pref.Transparent?Color.FromArgb(1,0,0,0):bg);
   Themes.Backdrop(g,w,h,pref.Theme,light,pref.Transparent,k);
   if(pref.Animated){
     if(phase<0)phase=(unchecked((uint)Environment.TickCount)%10000)/10000f;
     var state=g.Save();
     try{
       g.ScaleTransform(k,k);
       using(var frame=Themes.Frame(.5f,.5f,w/k-1,h/k-1,pref.Theme==8?3:7))g.SetClip(frame);
       Motion.Draw(g,pref.Theme,w/k,h/k,phase,Themes.Pop(pref.Theme),normal,pref.Transparent);
     }finally{g.Restore(state);}
   }
   float left=((pref.Badge?39:9)+pref.Extra)*k,content=w-left-(pref.Dot||pref.ShowIpLamp?15:8)*k;
   Color lineColor=pref.Accent(accent);
   if(pref.HasPortrait){
     Portrait.Paint(g,pref.Theme,0,(h-38*k)/2,38*k);
     if(pref.Ring)Ring(g,52*k,h/2f,27*k,lineColor,track,row==null||expired?0:(100-row.Used.Value)/100.0);
   }
   else if(pref.Theme!=0)Themes.Badge(g,pref.Theme,pref.Ring,k,h,lineColor,track,row==null||expired?0:(100-row.Used.Value)/100.0,light);
   else if(pref.Ring)Ring(g,19*k,h/2f,28*k,lineColor,track,row==null||expired?0:(100-row.Used.Value)/100.0);
   if(pref.Bar){
     g.SmoothingMode=SmoothingMode.None;
     float start=(float)Math.Round(pref.Badge?left:8*k);
     int bars=two?2:1;
     for(int i=0;i<bars;i++){
       var item=data==null?null:data.Rows[i];
       float length=(float)Math.Floor((w-start-8*k-(bars-1)*6*k)/bars);
       float x=(float)Math.Round(start+i*(length+6*k)),y=h-stroke-1;
       using(var brush=new SolidBrush(track))g.FillRectangle(brush,x,y,length,stroke);
       if(item!=null&&!item.Due){
         Color paint=stale?warn:item.Left<=10?critical:item.Left<=20?warn:normal;
         using(var brush=new SolidBrush(pref.Accent(paint)))g.FillRectangle(brush,x,y,(float)Math.Round(length*(100-item.Used.Value)/100.0),stroke);
       }
     }
   }
   g.SmoothingMode=SmoothingMode.AntiAlias;
   if(pref.Dot||pref.ShowIpLamp){
     float x=w-7.6f*k,y=h/2f-cut/2,offset=pref.Dot&&pref.ShowIpLamp?7.25f*k:0f;
     if(pref.Dot){
        var c=pref.Consuming?(pref.Bright?C(49,247,164):C(15,118,88)):(light?C(105,115,128):C(142,152,164));
        Lamp(g,x,y-offset,k,c,pref.Consuming&&pref.Bright);
     }
     if(pref.ShowIpLamp)Lamp(g,x,y+offset,k,IpColor(IpState(pref)),pref.IpAlert&&pref.IpBright);
   }
   if(two){
     for(int i=0;i<2;i++){
       var a=data.Rows[i];
       var clr=stale?warn:a.Due?sub:a.Left<=10?critical:a.Left<=20?warn:normal;
       float y=fy+i*line;
       Label(g,(stale?"!":"")+a.Label+(stale?"":"余"),"Microsoft YaHei UI",FontStyle.Regular,12*k,sub,left,y,32*k,line,StringAlignment.Near);
       Label(g,a.Due?"--":a.Percent,"Segoe UI",FontStyle.Bold,15*k,clr,left+34*k,y,43*k,line,StringAlignment.Near);
       Label(g,a.Due?"待刷新":a.Time,"Segoe UI",FontStyle.Regular,14*k,sub,left+79*k,y,content-142*k,line,StringAlignment.Near);
       Label(g,a.ResetLabel(now),"Microsoft YaHei UI",FontStyle.Regular,12*k,sub,left+content-62*k,y,62*k,line,StringAlignment.Far);
     }
   }else{
     Label(g,"Codex","Segoe UI",FontStyle.Bold,15*k,fg,left,fy,45*k,line,StringAlignment.Near);
     if(row!=null){
       string tag=stale?"旧值":row.Label=="额度"?"剩余":row.Label+"余";
       Label(g,tag,"Microsoft YaHei UI",FontStyle.Regular,12*k,stale?warn:sub,left+48*k,fy,31*k,line,StringAlignment.Center);
       Label(g,expired?"--":row.Percent,"Segoe UI",FontStyle.Bold,17*k,accent,left+79*k,fy,content-79*k,line,StringAlignment.Far);
       string when=expired?"已到重置时间":row.Time;
       Label(g,when,"Segoe UI",FontStyle.Regular,14*k,sub,left,fy+line,content-63*k,line-1*k,StringAlignment.Near);
       Label(g,row.ResetLabel(now),"Microsoft YaHei UI",FontStyle.Regular,12*k,sub,left+content-62*k,fy+line,62*k,line-1*k,StringAlignment.Far);
     }else{
       Label(g,"--","Segoe UI",FontStyle.Bold,17*k,accent,left+50*k,fy,content-50*k,line,StringAlignment.Far);
       Label(g,stale?reason:"正在获取额度","Microsoft YaHei UI",FontStyle.Regular,13*k,accent,left,fy+line,content,line-1*k,StringAlignment.Near);
     }
   }
 }
 public static Icon IconImage(int dot=0,int ip=-1) {
   using(var img=new Bitmap(32,32)){
     using(var g=Graphics.FromImage(img)){
       g.SmoothingMode=SmoothingMode.AntiAlias;
       g.Clear(Color.Transparent);g.FillEllipse(Brushes.Black,1,1,30,30);
       Ring(g,16,16,31,C(89,232,193),C(64,78,88),.77);
       if(ip>=0){
          g.FillEllipse(Brushes.Black,17,17,15,15);
          using(var brush=new SolidBrush(IpColor(ip)))g.FillEllipse(brush,19,19,11,11);
       }
       if(dot>0){
          g.FillEllipse(Brushes.Black,17,ip>=0?0:17,15,15);
          using(var brush=new SolidBrush(dot==1?C(142,152,164):dot==2?C(15,118,88):C(49,247,164)))
             g.FillEllipse(brush,19,ip>=0?2:19,11,11);
       }
     }
     var h=img.GetHicon();try{using(var t=Icon.FromHandle(h))return (Icon)t.Clone();}finally{DestroyIcon(h);}
   }
 }
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
}
sealed class Meter : NativeWindow,IDisposable {
 [StructLayout(LayoutKind.Sequential)]
 struct PaintStruct {
    public IntPtr dc; public int erase; public Shell.Rect rc; public int restore,update;
    public long a,b,c,d;
 }
 [DllImport("user32.dll")] static extern IntPtr BeginPaint(IntPtr h,out PaintStruct ps);
 [DllImport("user32.dll")] static extern bool EndPaint(IntPtr h,ref PaintStruct ps);
 [DllImport("user32.dll")] static extern bool InvalidateRect(IntPtr h,IntPtr r,bool erase);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SetWindowText(IntPtr h,string s);
 readonly Action menu,refresh,hover;
 readonly Appearance pref;
 public bool Light; public string Reason; public Reading Data;
 string stamp="";
 public Meter(IntPtr bar,Action open,Action query,Appearance options,Action over=null){
   hover=over;
   pref=options;
   menu=open;refresh=query;
   var cp=new CreateParams{Parent=bar,Caption="刻度 · Codex",Style=0x44000000,ExStyle=0x08000080|(pref.Transparent?0x80000:0),X=0,Y=0,Width=1,Height=1};
   CreateHandle(cp);
 }
 public void Change(Reading data,string reason,bool light,bool force){
   string title=data==null?"Codex "+(reason??"正在获取"):data.Summary+(data.Due?" | 到期":"")+(reason==null?"":" | "+reason+"，旧值");
   title+=" | "+Themes.Names[pref.Theme];
   string next=title+light.ToString()+pref.Encode();
   if(next==stamp&&!force)return;
   Data=data;Reason=reason;Light=light;stamp=next;
   SetWindowText(Handle,title+(pref.Animated?" | 动态背景":""));
   Redraw();
 }
 public void Redraw(){
   if(pref.Transparent){
      if(!Surface.Present(Handle,Shell.Box(Handle),Data,Reason,Light,pref))throw new InvalidOperationException("ARGB surface unavailable");
   }else InvalidateRect(Handle,IntPtr.Zero,false);
 }
 protected override void WndProc(ref Message m){
   switch(m.Msg){
    case 0x84:m.Result=new IntPtr(1);return;
    case 0x14: m.Result=new IntPtr(1);return;
    case 0x21: m.Result=new IntPtr(3);return;
    case 0x200: if(hover!=null)hover();return;
    case 0x202: refresh();return;
    case 0x205: menu();return;
    case 0xf:
      PaintStruct ps;IntPtr dc=BeginPaint(Handle,out ps);
      try{
        var box=Shell.Box(Handle);
        if(!pref.Transparent&&dc!=IntPtr.Zero&&box.W>0&&box.W<=1200&&box.H>0&&box.H<=400){
         using(var bmp=new Bitmap(box.W,box.H)){
           using(var g=Graphics.FromImage(bmp))Face.Paint(g,box.W,box.H,Data,Reason,Light,pref);
           using(var g=Graphics.FromHdc(dc))g.DrawImageUnscaled(bmp,0,0);
         }
        }
      }finally{EndPaint(Handle,ref ps);}return;
    default:base.WndProc(ref m);return;
   }
 }
 public void Dispose(){if(Handle!=IntPtr.Zero && Shell.IsWindow(Handle))DestroyHandle();else if(Handle!=IntPtr.Zero)ReleaseHandle();}
}
}
