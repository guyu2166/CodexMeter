using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;
namespace LocalQuota {
// All previews use the same painter and one in-memory snapshot, no CLI queries here.
sealed class Gallery : Form {
 internal const int W=1300,H=692;
 const int OX=24,OY=82,MotionSwitch=100,ClearSwitch=101,BuiltIn=102,Anime=103;
 static readonly int[] Order=Themes.Order;
 static readonly int[] RowStart={0,2,6,10,13,18,23};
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
    pref=Appearance.Decode(p.Encode());data=current;error=problem;light=daylight;focus=pref.Theme;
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
       Invalidate(new Rectangle((int)(r.X*sx),(int)(r.Y*sy),(int)(r.Width*sx)+1,(int)(r.Height*sy)+1));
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
   if(i==MotionSwitch||i==ClearSwitch)return new Rectangle(814+(i-MotionSwitch)*237,18,225,46);
   if(i==BuiltIn||i==Anime)return AnimePack.Installed?new Rectangle(365+(i-BuiltIn)*140,18,134,46):Rectangle.Empty;
   int n=Array.IndexOf(Order,i);
   if(n<0)return Rectangle.Empty;
   if(n<2)return new Rectangle(OX+n*633,OY,619,169);
   if(n<10)return new Rectangle(OX+((n-2)%4)*316,OY+184+((n-2)/4)*128,304,116);
   if(n<13)return new Rectangle(OX+(n-10)*421,OY+440,409,116);
   int j=n-13;
   return new Rectangle(OX+(j%5)*253,OY+(j/5)*284,240,272);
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
   TextAt(g,"v2.5.1",264,29,14,muted,false);
   int currentId=Themes.Available(hover)?hover:options.Theme;
   bool anime=Themes.IsAnime(currentId)&&AnimePack.Installed;
   if(AnimePack.Installed){
      for(int which=BuiltIn;which<=Anime;which++){
         var r=Tile(which);bool hit=(which==Anime)==anime;
         Plate(g,r.X,r.Y,r.Width,r.Height,11,Themes.RGB(hit?action:pale?0xe2eaf2:0x1b2631));
         TextAt(g,which==BuiltIn?"内置主题  13":"动漫主题  10",r.X+20,r.Y+12,16,hit?(pale?0xffffff:0x112333):ink,true);
      }
   }
   RectangleF clip=g.VisibleClipBounds;
   foreach(int i in Order){
     if(Themes.IsAnime(i)!=anime)continue;
     var r=Tile(i);if(!clip.IntersectsWith(r))continue;
     bool tall=Themes.IsAnime(i),feature=i==21||i==22,selected=options.Theme==i,on=hover==i;
     int x=r.Left,y=r.Top,cw=r.Width,ch=r.Height;
     var color=Themes.Pop(i);
     if(!options.Transparent)Plate(g,x,y,cw,ch,13,Themes.RGB(on?0x273442:0x1b2330));
     if(feature){
       if(!options.Transparent){
           using(var frame=Themes.Frame(x+1,y+1,cw-2,ch-2,13))
           using(var grad=new LinearGradientBrush(r,Color.FromArgb(80,color),Color.FromArgb(5,color),24f))
              g.FillPath(grad,frame);
       }
       Portrait.Paint(g,i,x+23,y+9,150);
       TextAt(g,Themes.Names[i],x+201,y+26,25,ink,true);
     }else if(tall&&clip.Top<y+211){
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
          Portrait.Paint(g,i,x+cw/2-80,y+48,160);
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
     if(feature){x+=194;cw-=220;}
     int bottom=feature?y+76:r.Bottom-(tall?59:68);
     if(!options.Transparent)Plate(g,x+6,bottom,cw-12,49,7,Themes.RGB(daylight?0xe7eaef:0x101722));
     else if(tall)using(var p=new Pen(Themes.RGB(edge)))g.DrawLine(p,x+14,y+208,x+cw-14,y+208);
     var style=Appearance.Decode(options.Encode());style.Theme=i;
     bool two=current!=null&&current.Rows.Length==2;
     int w=style.Width(two);
     int previewWidth=feature?w*5/4:w,previewHeight=feature?47:38;
     using(var img=new Bitmap(previewWidth,previewHeight,PixelFormat.Format32bppPArgb)){
       using(var pg=Graphics.FromImage(img))Face.Paint(pg,previewWidth,previewHeight,current,problem,daylight,style,on&&!example?-1f:.45f);
       int dw=Math.Min(previewWidth,cw-14),dh=(int)Math.Round((double)previewHeight*dw/previewWidth);
       g.DrawImage(img,new Rectangle(x+(cw-dw)/2,bottom+(49-dh)/2,dw,dh),0,0,previewWidth,previewHeight,GraphicsUnit.Pixel);
     }
   }
   for(int which=MotionSwitch;which<=ClearSwitch;which++){
     var sw=Tile(which);int left=sw.X,top=sw.Y;
     bool active=which==MotionSwitch?options.Animated:options.Transparent;
     Plate(g,left,top,sw.Width,sw.Height,11,Themes.RGB(pale?0xe2eaf2:0x1b2631));
     TextAt(g,which==MotionSwitch?"动态背景":"透明背景",left+18,top+12,16,ink,true);
     TextAt(g,which==MotionSwitch?"D":"T",left+118,top+13,14,muted,false);
     Plate(g,left+165,top+11,45,24,12,Themes.RGB(active?0x5ad5b6:0x49576b));
     using(var brush=new SolidBrush(active?Themes.RGB(0x10232c):Color.White))
       g.FillEllipse(brush,left+(active?189:168),top+14,18,18);
   }
   TextAt(g,example?"额度与时间为演示数据":"点击主题保存    ·    Enter 应用「"+Themes.Names[currentId]+"」",OX,655,14,muted,false);
   string help=example?Order.Length+" 款主题":(AnimePack.Installed?"Tab 切换主题包    ":"")+"方向键选择    Enter 确定    Esc 取消";
   TextAt(g,help,example?W-110:AnimePack.Installed?W-395:W-269,655,14,muted,false);
 }
 protected override void OnPaint(PaintEventArgs e){
    e.Graphics.ScaleTransform(ClientSize.Width/(float)W,ClientSize.Height/(float)H);
    PaintAll(e.Graphics,pref,data,error,light,focus,false);
 }
 int Find(Point p){
   int x=(int)(p.X*(double)W/ClientSize.Width),y=(int)(p.Y*(double)H/ClientSize.Height);
   for(int i=MotionSwitch;i<=Anime;i++)if(Tile(i).Contains(x,y))return i;
   foreach(int i in Order)if(Themes.IsAnime(i)==Themes.IsAnime(focus)&&Tile(i).Contains(x,y))return i;
   return -1;
 }
 protected override void OnMouseMove(MouseEventArgs e){
   int i=Find(e.Location);Cursor=i<0?Cursors.Default:Cursors.Hand;
   ticker.Enabled=Animated && Themes.Available(i);
   if(Themes.Available(i)&&i!=focus){focus=i;Invalidate();}
 }
 protected override void OnMouseLeave(EventArgs e){ticker.Stop();base.OnMouseLeave(e);}
 void Commit(int n){
    if((n==BuiltIn||n==Anime)&&AnimePack.Installed){
        focus=(n==Anime)==Themes.IsAnime(pref.Theme)?pref.Theme:n==Anime?Order[13]:Order[0];
        ticker.Enabled=Animated;Invalidate();return;
    }
    if(n==MotionSwitch||n==ClearSwitch){pref.Apply(n==MotionSwitch?11:10);ticker.Enabled=Animated;Invalidate();return;}
    if(!Themes.Available(n))return;
    Selection=n;DialogResult=DialogResult.OK;Close();
 }
 protected override void OnMouseClick(MouseEventArgs e){if(e.Button==MouseButtons.Left)Commit(Find(e.Location));}
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
    if(key==Keys.D){Commit(MotionSwitch);return true;}
    if(key==Keys.T){Commit(ClearSwitch);return true;}
    if(key==Keys.Escape){DialogResult=DialogResult.Cancel;Close();return true;}
    if(key==Keys.Enter||key==Keys.Space){Commit(focus);return true;}
    if(key==Keys.Tab&&AnimePack.Installed){Commit(Themes.IsAnime(focus)?BuiltIn:Anime);return true;}
    int index=Array.IndexOf(Order,focus);
    if(key==Keys.Left||key==Keys.Right)index=(index+(key==Keys.Left?Order.Length-1:1))%Order.Length;
    else if(key==Keys.Up||key==Keys.Down){
       int row=0;
       while(index>=RowStart[row+1])row++;
       int rows=AnimePack.Installed?6:4;
       int target=(row+(key==Keys.Up?rows-1:1))%rows;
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
