using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;
namespace LocalQuota {
// All previews use the same painter and one in-memory snapshot, no CLI queries here.
sealed class Gallery : Form {
 internal const int W=1300,H=926;
 const int OX=24,OY=72;
 static readonly int[] Order=Themes.Order;
 const int MotionSwitch=17,ClearSwitch=18;
 static readonly int[] RowStart={0,5,10,14,17};
 static readonly string[] Titles={"","新世纪福音战士","间谍过家家","航海王","火影忍者","一拳超人","","","","","","","美少女战士","新世纪福音战士","间谍过家家","鬼灭之刃","葬送的芙莉莲"};
 readonly Timer ticker=new Timer{Interval=125};
 public bool Transparent {get{return pref.Transparent;}}
 public bool Animated {get{return pref.Animated;}}
 readonly Appearance pref;
 readonly Reading data;
 readonly string error;
 readonly bool light;
 int focus;
 public int Selection {get;private set;}
 internal Gallery(Appearance p,Reading current,string problem,bool daylight){
    pref=Appearance.Decode(p.Encode());data=current;error=problem;light=daylight;focus=p.Theme;
    Text="刻度 · Codex   |   主题";StartPosition=FormStartPosition.Manual;
    FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;MinimizeBox=false;
    AutoScaleMode=AutoScaleMode.None;ShowInTaskbar=true;DoubleBuffered=true;KeyPreview=true;
    BackColor=Themes.RGB(0x10151d);
    var space=Screen.FromPoint(Cursor.Position).WorkingArea;
    float dpi=1f;try{dpi=Shell.GetDpiForWindow(Shell.Taskbar())/120f;}catch{}
    float s=Math.Min(Math.Max(1f,dpi),Math.Min((space.Width-36)/(float)W,(space.Height-75)/(float)H));
    ClientSize=new Size((int)(W*s),(int)(H*s));
    Location=new Point(Math.Max(space.Left,Math.Min(space.Right-Width,Cursor.Position.X-Width/2)),Math.Max(space.Top,space.Bottom-Height-14));
    SetStyle(ControlStyles.ResizeRedraw,true);
    ticker.Tick+=delegate{
       if(!Visible||WindowState==FormWindowState.Minimized)return;
       var r=Tile(focus);float sx=ClientSize.Width/(float)W,sy=ClientSize.Height/(float)H;
       Invalidate(new Rectangle((int)(r.X*sx),(int)((r.Bottom-66)*sy),(int)(r.Width*sx)+1,(int)(65*sy)+1));
    };
    ticker.Enabled=pref.Animated;
 }
 protected override void Dispose(bool disposing){
    if(disposing)ticker.Dispose();
    base.Dispose(disposing);
 }
 static void TextAt(Graphics g,string text,int x,int y,float size,int rgb,bool bold){
   using(var f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
   using(var b=new SolidBrush(Themes.RGB(rgb)))g.DrawString(text,f,b,x,y,StringFormat.GenericTypographic);
 }
 static void Plate(Graphics g,float x,float y,float w,float h,int radius,Color color){
   using(var path=Themes.Frame(x,y,w,h,radius))using(var brush=new SolidBrush(color))g.FillPath(brush,path);
 }
 static Rectangle Tile(int i){
   if(i==MotionSwitch||i==ClearSwitch)return new Rectangle(OX+3*316,778+(i-MotionSwitch)*54,304,48);
   int n=Array.IndexOf(Order,i);
   if(n<0)return Rectangle.Empty;
   if(n<10)return new Rectangle(OX+(n%5)*253,OY+(n/5)*296,240,284);
   int j=n-10;
   return new Rectangle(OX+(j%4)*316,664+(j/4)*114,304,102);
 }
 static void Mark(Graphics g,int x,int y){
   using(var p=new Pen(Themes.RGB(0x6de6c3),2.6f)){
      p.StartCap=p.EndCap=LineCap.Round;
      g.DrawArc(p,x+1,y+1,29,29,134,266);
      g.DrawLine(p,x+15,y+16,x+22,y+8);
   }
   using(var b=new SolidBrush(Themes.RGB(0x6de6c3)))g.FillEllipse(b,x+12,y+13,6,6);
 }
 internal static void PaintAll(Graphics g,Appearance options,Reading current,string problem,bool daylight,int hover,bool example){
   g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.Clear(Themes.RGB(0x10151d));
   bool pale=daylight&&options.Transparent;
   int paper=pale?0xf3f6f9:0x10151d;
   int ink=pale?0x162236:0xf3f7fc,muted=pale?0x4b5c70:0xb6c5d6;
   int edge=pale?0xc3cfdd:0x303b49,action=pale?0x067361:0x6de6c3;
   if(pale)g.Clear(Themes.RGB(paper));
   Mark(g,25,23);
   TextAt(g,"刻度",67,20,25,ink,true);
   TextAt(g,"Codex",126,25,19,muted,false);
   TextAt(g,"主题",211,26,17,ink,true);
   using(var pen=new Pen(Themes.RGB(0x36404f),1))g.DrawLine(pen,194,28,194,48);
   TextAt(g,"2.1.3",W-72,29,14,muted,false);
   TextAt(g,options.Transparent?"透明背景  ·  17 款主题":"彩色背景  ·  17 款主题",W-254,29,14,muted,false);
   RectangleF clip=g.VisibleClipBounds;
   foreach(int i in Order){
     var r=Tile(i);if(!clip.IntersectsWith(r))continue;
     bool tall=Themes.IsPortrait(i),selected=options.Theme==i,on=hover==i;
     int x=r.Left,y=r.Top,cw=r.Width,ch=r.Height;
     var color=Themes.Pop(i);
     if(!options.Transparent)Plate(g,x,y,cw,ch,13,Themes.RGB(on?0x273442:0x1b2330));
     if(tall&&clip.Top<y+219){
       var saved=g.Save();
       try{
          using(var frame=Themes.Frame(x+1,y+1,cw-2,ch-2,13))g.SetClip(frame,CombineMode.Intersect);
          if(!options.Transparent){
          var area=new Rectangle(x,y,cw,218);
          using(var brush=new LinearGradientBrush(area,Themes.RGB(0x151c2b),Color.FromArgb(99,color),63f))
            g.FillRectangle(brush,area);
          using(var b=new SolidBrush(Color.FromArgb(33,color)))g.FillEllipse(b,x+46,y+54,cw-92,cw-92);
          using(var pen=new Pen(Color.FromArgb(78,color),1.1f)){
             g.DrawEllipse(pen,x+37,y+45,cw-74,cw-74);
             g.DrawArc(pen,x+29,y+37,cw-58,cw-58,147,94);
             g.DrawArc(pen,x+29,y+37,cw-58,cw-58,-41,78);
             g.DrawLine(pen,x+23,y+133,x+23,y+196);
          }
          using(var b=new SolidBrush(color))g.FillEllipse(b,x+20,y+165,7,7);
          }
          TextAt(g,Themes.Names[i],x+16,y+9,17,ink,true);
          TextAt(g,Titles[i],x+17,y+32,12,muted,false);
          Portrait.Paint(g,i,x+cw/2-85,y+48,170);
       }finally{g.Restore(saved);}
     }else if(!tall){
       using(var b=new SolidBrush(color))g.FillEllipse(b,x+16,y+18,8,8);
       TextAt(g,Themes.Names[i],x+32,y+10,16,ink,true);
     }
     using(var pen=new Pen(selected?Themes.RGB(action):on?Themes.RGB(pale?0x687e98:0xadbfd3):Themes.RGB(edge),selected?2.1f:1f))
     using(var frame=Themes.Frame(x+1,y+1,cw-2,ch-2,13))g.DrawPath(pen,frame);
     if(selected){
       using(var p=new Pen(Themes.RGB(action),2.4f)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLines(p,new[]{new Point(x+cw-33,y+21),new Point(x+cw-29,y+25),new Point(x+cw-20,y+16)});}
     }
     int bottom=r.Bottom-59;
     if(!options.Transparent)Plate(g,x+6,bottom,cw-12,49,7,Themes.RGB(daylight?0xe7eaef:0x101722));
     else if(tall)using(var p=new Pen(Themes.RGB(edge)))g.DrawLine(p,x+14,y+218,x+cw-14,y+218);
     var style=Appearance.Decode(options.Encode());style.Theme=i;
     bool two=current!=null&&current.Rows.Length==2;
     int w=style.Width(two);
     using(var img=new Bitmap(w,38,PixelFormat.Format32bppPArgb)){
       using(var pg=Graphics.FromImage(img))Face.Paint(pg,w,38,current,problem,daylight,style,on&&!example?-1f:.45f);
       int dw=Math.Min(w,cw-14),dh=(int)Math.Round(38f*dw/w);
       g.DrawImage(img,new Rectangle(x+(cw-dw)/2,bottom+(49-dh)/2,dw,dh),0,0,w,38,GraphicsUnit.Pixel);
     }
   }
   for(int which=MotionSwitch;which<=ClearSwitch;which++){
     var sw=Tile(which);int left=sw.X,top=sw.Y;
     bool active=which==MotionSwitch?options.Animated:options.Transparent;
     Plate(g,left,top,sw.Width,sw.Height,11,Themes.RGB(pale?0xe2eaf2:0x1b2631));
     TextAt(g,which==MotionSwitch?"动态背景":"透明背景",left+18,top+12,16,ink,true);
     TextAt(g,which==MotionSwitch?"D 键切换":"T 键切换",left+104,top+15,12,muted,false);
     Plate(g,left+239,top+12,45,24,12,Themes.RGB(active?0x5ad5b6:0x49576b));
     using(var brush=new SolidBrush(active?Themes.RGB(0x10232c):Color.White))
       g.FillEllipse(brush,left+(active?263:242),top+15,18,18);
   }
   TextAt(g,example?"外观示例，额度和重置时间为演示数据":"悬停预览，点击主题保存设置    ·    Enter 应用「"+Themes.Names[hover>=0&&hover<Order.Length?hover:options.Theme]+"」",OX,893,13,muted,false);
   TextAt(g,example?"10 款动漫立绘":"方向键选择    Enter 确定    Esc 取消",example?W-120:W-254,893,13,muted,false);
 }
 protected override void OnPaint(PaintEventArgs e){
    e.Graphics.ScaleTransform(ClientSize.Width/(float)W,ClientSize.Height/(float)H);
    PaintAll(e.Graphics,pref,data,error,light,focus,false);
 }
 int Find(Point p){
   int x=(int)(p.X*(double)W/ClientSize.Width),y=(int)(p.Y*(double)H/ClientSize.Height);
   for(int i=0;i<=ClearSwitch;i++)if(Tile(i).Contains(x,y))return i;
   return -1;
 }
 protected override void OnMouseMove(MouseEventArgs e){
   int i=Find(e.Location);Cursor=i<0?Cursors.Default:Cursors.Hand;
   ticker.Enabled=Animated && i>=0 && i<Order.Length;
   if(i>=0&&i<Order.Length&&i!=focus){focus=i;Invalidate();}
 }
 protected override void OnMouseLeave(EventArgs e){ticker.Stop();base.OnMouseLeave(e);}
 void Commit(int n){if(n==MotionSwitch||n==ClearSwitch){pref.Apply(n==MotionSwitch?11:10);ticker.Enabled=Animated;Invalidate();return;}if(n<0||n>=Order.Length)return;Selection=n;DialogResult=DialogResult.OK;Close();}
 protected override void OnMouseClick(MouseEventArgs e){if(e.Button==MouseButtons.Left)Commit(Find(e.Location));}
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
    if(key==Keys.D){Commit(MotionSwitch);return true;}
    if(key==Keys.T){Commit(ClearSwitch);return true;}
    if(key==Keys.Escape){DialogResult=DialogResult.Cancel;Close();return true;}
    if(key==Keys.Enter||key==Keys.Space){Commit(focus);return true;}
    int index=Array.IndexOf(Order,focus);
    if(key==Keys.Left||key==Keys.Right)index=(index+(key==Keys.Left?Order.Length-1:1))%Order.Length;
    else if(key==Keys.Up||key==Keys.Down){
       int row=0;
       while(index>=RowStart[row+1])row++;
       int target=(row+(key==Keys.Up?3:1))%4;
       int start=RowStart[target],end=RowStart[target+1];
       var r=Tile(focus);int mid=r.X+r.Width/2,best=W;
       for(int i=start;i<end;i++){
          var t=Tile(Order[i]);int d=Math.Abs(t.X+t.Width/2-mid);
          if(d<best){index=i;best=d;}
       }
    }else return base.ProcessCmdKey(ref msg,key);
    ticker.Enabled=Animated;focus=Order[index];Invalidate();return true;
 }
}
}
