using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace LocalQuota {
static class Themes {
 // These IDs are persisted in appearance.ini. Menu position is independent of ID.
 internal static readonly string[] Names={"经典青绿","葛城美里","约尔·福杰","妮可·罗宾","纲手","地狱的吹雪","液态玻璃 · 晨雾","液态玻璃 · 暮紫","机甲 · 赤焰","科技 · 电光","水墨 · 远山","极光 · 星夜","月野兔","绫波丽","阿尼亚·福杰","灶门祢豆子","芙莉莲","弥散渐变 · 朝霞","弥散渐变 · 深海","点阵美学 · 白瓷","点阵美学 · 曜黑","一二布布","线条小狗"};
 internal static bool IsAnime(int id){return (id>=1&&id<=5)||(id>=12&&id<=16);}
 internal static bool IsPortrait(int id){return IsAnime(id)||id==21||id==22;}
 internal static bool Available(int id){
    return id>=0&&id<Names.Length&&(!IsAnime(id)||AnimePack.Installed);
 }
 internal static readonly int[] Order=AnimePack.Installed
    ? new[]{21,22,17,18,19,20,0,6,7,8,9,10,11,12,13,14,15,16,1,2,3,4,5}
    : new[]{21,22,17,18,19,20,0,6,7,8,9,10,11};
 // Solid palettes select their own ink. Transparent modes use the taskbar's contrast.
 internal static bool Light(int id,bool systemLight,bool transparent){
    if(transparent||id<17||id>22)return systemLight;
    return id!=18&&id!=20;
 }
 static readonly int[] Dark={0x59e8c1,0xffa9af,0xffd693,0xc1baff,0xb8eba1,0x85f1de,0xa8e8ff,0xe6c2ff,0xff9553,0x5deafe,0xb3e2d6,0x94f2df,0xffdc79,0x9ce2ff,0xffacc9,0xffb0a3,0xb6efce,0xffbd94,0x87e5ff,0xff9f9b,0xff9962,0xffb9b2,0xffdd79};
 static readonly int[] Day={0x006755,0x8e1929,0x814000,0x433a99,0x164f1b,0x046855,0x064b86,0x663099,0x9b3609,0x04547c,0x264c47,0x255287,0x814909,0x005c91,0x9a2358,0x942441,0x216342,0x832e38,0x303996,0xa12440,0x922e13,0x853b39,0x724307};
 static readonly int[] A={0x1c2127,0x742841,0x75364a,0x3f4689,0x376248,0x18524d,0x396894,0x614a92,0x5d3024,0x114358,0x284343,0x23426e,0x503569,0x23476f,0x6e334d,0x682c46,0x1c5749,0xffd5cb,0x182552,0xfffdfb,0x1a191c,0xffdbd1,0xffebae};
 static readonly int[] B={0x1c2127,0x211b36,0x2b1b28,0x171b3c,0x162e27,0x112c31,0x19374a,0x372956,0x2b2528,0x0d1f31,0x132c32,0x1d223e,0x211c38,0x0c2335,0x361934,0x281a2b,0x0b2c34,0xc3f0df,0x171642,0xf4f1ee,0x090a0b,0xffeee2,0xfff8e2};
 static readonly int[] Brand={0x59e8c1,0xff7685,0xf4b670,0x9b9dff,0xaace79,0x60d9b8,0xa4dbff,0xd6abff,0xff762e,0x26e6ff,0x77b9a4,0x59e8da,0xffcc6d,0x73cfff,0xf38ab4,0xff948c,0x76e1b5,0xff8873,0x77bbff,0xff5862,0xff682b,0xf79c8b,0xf3b239};
 internal static Color RGB(int c){return Color.FromArgb((c>>16)&255,(c>>8)&255,c&255);}
 internal static Color Hue(int i,bool light){return RGB((light?Day:Dark)[i]);}
 internal static Color Pop(int i){return RGB(Brand[i]);}
 static Color Mix(Color a,Color b,float t){return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}
 internal static GraphicsPath Frame(float x,float y,float w,float h,float r){
    var p=new GraphicsPath();float d=r*2;
    p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
 }
 static void Stroke(Graphics g,Color c,float size,params float[] pts){
    var points=new PointF[pts.Length/2];for(int n=0;n<points.Length;n++)points[n]=new PointF(pts[2*n],pts[2*n+1]);
    using(var p=new Pen(c,size)){p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;g.DrawLines(p,points);}
 }
 static void Poly(Graphics g,Color c,params float[] pts){
    var points=new PointF[pts.Length/2];for(int n=0;n<points.Length;n++)points[n]=new PointF(pts[2*n],pts[2*n+1]);
    using(var b=new SolidBrush(c))g.FillPolygon(b,points);
 }
 static void Dot(Graphics g,Color c,float x,float y,float r){
   using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,r*2,r*2);
 }
 static void Glint(Graphics g,Color c,float x,float y,float r){
    Poly(g,c,x,y-r,x+r*.25f,y-r*.24f,x+r*.88f,y,x+r*.25f,y+r*.24f,x,y+r,x-r*.25f,y+r*.24f,x-r*.88f,y,x-r*.25f,y-r*.24f);
 }
 static void Glow(Graphics g,Color c,float x,float y,float w,float h){
    using(var p=new GraphicsPath()){
      p.AddEllipse(x-w/2,y-h/2,w,h);
      using(var b=new PathGradientBrush(p)){b.CenterColor=c;b.SurroundColors=new[]{Color.FromArgb(0,c)};g.FillPath(b,p);}
    }
 }
 // Offset colour fields blend across the full width of both single and double layouts.
 static void Mesh(Graphics g,float w,float h,bool sunrise){
    Glow(g,Color.FromArgb(196,RGB(sunrise?0xff8b9e:0x4938a4)),.09f*w,.94f*h,.82f*w,2.55f*h);
    Glow(g,Color.FromArgb(224,RGB(sunrise?0xffbd72:0x075e8d)),.37f*w,-.04f*h,.76f*w,2.34f*h);
    Glow(g,Color.FromArgb(205,RGB(sunrise?0xfff7da:0x164c93)),.54f*w,1.12f*h,.83f*w,2.18f*h);
    Glow(g,Color.FromArgb(181,RGB(sunrise?0x8de9d5:0x6532b8)),.93f*w,.02f*h,.69f*w,2.29f*h);
    Glow(g,Color.FromArgb(124,RGB(sunrise?0x98efcf:0x12658e)),w,h,.54f*w,1.38f*h);
 }
 static void MatrixEdge(Graphics g,float w,float h,bool white){
    Color tint=RGB(white?0xd23648:0xff682b);
    Glow(g,Color.FromArgb(white?34:42,tint),15,h,72,63);
    // Keep the middle of the strip free of dots behind the quota figures.
    using(var brush=new SolidBrush(Color.FromArgb(white?47:65,white?RGB(0x6d6264):RGB(0xdcc2b6)))){
       for(float x=6;x<w-4;x+=4){
          g.FillEllipse(brush,x-0.7f,1.55f,1.4f,1.4f);
          if(x<38)g.FillEllipse(brush,x-0.7f,h-2.95f,1.4f,1.4f);
       }
       brush.Color=Color.FromArgb(white?134:166,tint);
       for(int j=0;j<3;j++)g.FillEllipse(brush,w-19-j*4,1.35f,1.8f,1.8f);
    }
 }
 static void PeachAndHoney(Graphics g,float w,float h,bool peach){
    Color accent=RGB(peach?0xf39380:0xf9b12c);
    Color ink=RGB(peach?0x9a5038:0xb36110);
    Glow(g,Color.FromArgb(166,Color.White),19,17,70,61);
    Glow(g,Color.FromArgb(103,accent),w-11,0,125,42);
    using(var p=new Pen(Color.FromArgb(150,Color.White),1.35f)){
       g.DrawBezier(p,0,9,10,-3,23,7,42,-2);
       g.DrawBezier(p,w-53,-2,w-21,9,w-9,-3,w+4,11);
    }
    if(peach){
       Glint(g,Color.FromArgb(167,ink),35,5,2.7f);
       Dot(g,Color.White,31,3,.95f);
       Dot(g,accent,3,h-6,1.8f);
    }else{
       for(int i=0;i<5;i++){
          double theta=Math.PI*.4*i;
          Dot(g,Color.White,34+2.2f*(float)Math.Cos(theta),5+2.2f*(float)Math.Sin(theta),1.45f);
       }
       Dot(g,ink,34,5,1.3f);
       Glint(g,accent,4,h-5,2.6f);
    }
 }
 internal static void Backdrop(Graphics g,int w,int h,int id,bool light,bool alpha,float k){
    // Transparent mode leaves the entire static background untouched, for every theme.
    if(alpha||id==0)return;
    var save=g.Save();
    try{
      var accent=Pop(id);bool glass=id==6||id==7;
      Color a=RGB(A[id]),b=RGB(B[id]);
      if(light&&id<17){a=Mix(accent,Color.White,.75f);b=Mix(accent,Color.White,.92f);}
      g.Clear(b);
      float wd=w/k,ht=h/k;
      g.ScaleTransform(k,k);
      using(var path=Frame(.5f,.5f,wd-1,ht-1,glass?12:id==8?3:7)){
        g.SetClip(path);
        using(var gradient=new LinearGradientBrush(new RectangleF(0,0,wd,ht),a,b,12f))g.FillPath(gradient,path);
        if(id==17||id==18){
          Mesh(g,wd,ht,id==17);
        }else if(id==19||id==20){
          MatrixEdge(g,wd,ht,id==19);
        }else if(id==21||id==22){
          PeachAndHoney(g,wd,ht,id==21);
        }else if(IsAnime(id)){
          Glow(g,Color.FromArgb(100,accent),17,19,51,50);
          if(id==1||id==3||id==12||id==14){
            Glint(g,Color.FromArgb(170,Hue(id,light)),36,5,2.3f);
            Glint(g,Color.FromArgb(140,Hue(id,light)),3,29,1.8f);
          }else if(id==2||id==13){
            Stroke(g,Color.FromArgb(185,accent),1.3f,1,9,7,3,12,3);
            Stroke(g,Color.FromArgb(190,RGB(0xf95665)),1.8f,31,34,36,29);
          }else if(id==4||id==15){
            for(int i=0;i<3;i++)for(int j=0;j<3;j++)if((i+j)%2==0)
              using(var br=new SolidBrush(Color.FromArgb(65,RGB(0x52d7ad))))g.FillRectangle(br,i*12,j*13,12,13);
          }else{
            for(int i=0;i<5;i++)Dot(g,Color.FromArgb(166,Color.White),34+(float)Math.Sin(Math.PI*i*.4)*1.7f,5+(float)Math.Cos(Math.PI*i*.4)*1.7f,1);
          }
        }else if(glass){
          // Static refraction and edge lighting. Never capture the desktop.
          using(var shine=new LinearGradientBrush(new RectangleF(0,0,wd,ht),Color.FromArgb(light?134:77,Color.White),Color.FromArgb(2,Color.White),90f)){
             shine.InterpolationColors=new ColorBlend{Colors=new[]{Color.FromArgb(light?154:86,Color.White),Color.FromArgb(14,Color.White),Color.FromArgb(6,accent),Color.FromArgb(63,accent)},Positions=new[]{0f,.31f,.69f,1f}};
             g.FillPath(shine,path);
          }
          Glow(g,Color.FromArgb(110,id==6?RGB(0x75ecff):RGB(0xff88d8)),27,ht,85,23);
          Glow(g,Color.FromArgb(100,id==6?RGB(0xb2caff):RGB(0x88bcff)),wd-28,0,96,14);
          using(var rim=new LinearGradientBrush(new RectangleF(0,0,wd,ht),Color.White,accent,34f)){
             rim.InterpolationColors=new ColorBlend{Colors=new[]{Color.FromArgb(221,Color.White),Color.FromArgb(41,accent),Color.FromArgb(45,Color.White),Color.FromArgb(192,Color.White)},Positions=new[]{0f,.42f,.68f,1f}};
             using(var pen=new Pen(rim,1.35f))g.DrawPath(pen,path);
          }
          Stroke(g,Color.FromArgb(120,Color.White),.85f,12,1.2f,38,1.2f);
        }else if(id==8){
          Poly(g,Color.FromArgb(88,accent),0,0,14,0,1,13);
          for(int i=0;i<4;i++)Stroke(g,Color.FromArgb(182,accent),1.4f,2+i*4,37,5+i*4,33);
          Stroke(g,Color.FromArgb(204,accent),1.3f,wd-20,1,wd-7,1,wd-1,7,wd-1,14);
          Stroke(g,Color.FromArgb(123,Hue(id,light)),.95f,0,23,0,6,7,0,40,0);
        }else if(id==9){
          for(int i=0;i<6;i++){Stroke(g,Color.FromArgb(36,accent),.9f,i*7,1,i*7,38);Stroke(g,Color.FromArgb(30,accent),.9f,0,i*7,38,i*7);}
          Stroke(g,Color.FromArgb(163,accent),1,0,29,6,29,10,33,26,33);
          Stroke(g,Color.FromArgb(110,accent),1,wd-38,1,wd-6,1,wd-2,5,wd-2,29);
          Glow(g,Color.FromArgb(100,accent),10,16,42,44);
        }else if(id==10){
          Color wash=light?RGB(0x286258):RGB(0xa0d9c8);
          Poly(g,Color.FromArgb(62,wash),0,22,12,10,20,19,34,14,55,37,0,37);
          Poly(g,Color.FromArgb(52,wash),0,32,16,24,26,30,37,22,72,38,0,38);
          Dot(g,Color.FromArgb(210,RGB(0xd14b36)),4,7,2.5f);
        }else{
          Glow(g,Color.FromArgb(104,RGB(0x3af2d2)),44,0,112,19);
          Glow(g,Color.FromArgb(123,RGB(0x945dfb)),wd-33,ht,110,18);
          for(int x=1;x<wd;x+=13)Dot(g,Color.FromArgb(107,Color.White),x,3+(x*7)%32,.58f);
          Glint(g,Color.FromArgb(209,Color.White),33,4,2.1f);
        }
      }
    }finally{g.Restore(save);}
 }
 // Each glyph is independent of the background, including on a transparent taskbar.
 static readonly string[] Heart={
    ".111.111.","121111111","211111111","111111111",
    ".1111111.","..11111..","...111...","....1...."
 };
 static readonly string[] Flame={
    "....1....","....11...","...111...","...1111..",".1.11211.",
    ".1112211.","111222111","11122221.",".1222211.","..11111.."
 };
 static void MatrixGlyph(Graphics g,bool heart,bool light){
    string[] rows=heart?Heart:Flame;
    Color edge=RGB(heart?(light?0xce2942:0xff6a79):(light?0xd44113:0xff6528));
    Color spark=RGB(heart?(light?0xf97778:0xffc3bb):(light?0xf68b15:0xffce54));
    float pitch=heart?3.04f:2.9f;
    using(var brush=new SolidBrush(edge)){
       for(int row=0;row<rows.Length;row++){
          float y=16+(row-(rows.Length-1)*.5f)*pitch;
          for(int col=0;col<9;col++){
             char cell=rows[row][col];
             if(cell=='.')continue;
             brush.Color=cell=='2'?spark:edge;
             float r=pitch*.414f;
             g.FillEllipse(brush,16+(col-4)*pitch-r,y-r,2*r,2*r);
          }
       }
    }
 }
 static void Sunrise(Graphics g){
    using(var sky=new LinearGradientBrush(new RectangleF(2,2,28,28),RGB(0xec5076),RGB(0xffba56),85f))
       g.FillEllipse(sky,2,2,28,28);
    Dot(g,RGB(0xfff7bf),15.5f,14,6.6f);
    // The glassy sea and the ridge share the sun's circular silhouette.
    var saved=g.Save();
    try{
       using(var path=new GraphicsPath()){
          path.AddEllipse(2,2,28,28);
          g.SetClip(path,CombineMode.Intersect);
       }
       using(var crest=new GraphicsPath()){
          crest.AddBezier(0,16,9,11,16,25,32,13);
          crest.AddLine(32,13,32,32);crest.AddLine(32,32,0,32);crest.CloseFigure();
          using(var b=new SolidBrush(RGB(0x7ff3cf)))g.FillPath(b,crest);
       }
       using(var trough=new GraphicsPath()){
          trough.AddBezier(0,22,12,27,20,12,32,20);
          trough.AddLine(32,20,32,32);trough.AddLine(32,32,0,32);trough.CloseFigure();
          using(var b=new LinearGradientBrush(new RectangleF(0,16,32,16),RGB(0x0f897f),RGB(0x13c1b0),0f))
             g.FillPath(b,trough);
       }
       using(var pen=new Pen(Color.FromArgb(223,Color.White),1.25f))
          g.DrawBezier(pen,2,22,12,26,20,12,31,20);
    }finally{g.Restore(saved);}
 }
 static void Abyss(Graphics g){
    using(var ocean=new LinearGradientBrush(new RectangleF(2,2,28,28),RGB(0x1f277e),RGB(0x1369c1),70f))
       g.FillEllipse(ocean,2,2,28,28);
    Glow(g,Color.FromArgb(212,RGB(0x9748f8)),21,13,19,21);
    // A luminous curling breaker with a hollow centre and three drops of spray.
    using(var wave=new GraphicsPath()){
       wave.AddBezier(3,19,10,20,8,7,19,9);
       wave.AddBezier(19,9,24,10,26,14,23,18);
       wave.AddBezier(23,18,22,13,16,14,16,18);
       wave.AddBezier(16,18,16,23,24,25,29,15);
       wave.AddBezier(29,15,29,26,13,35,3,19);
       using(var b=new LinearGradientBrush(new RectangleF(3,9,26,19),RGB(0xbffff9),RGB(0x28d4ee),80f))
          g.FillPath(b,wave);
    }
    using(var pen=new Pen(RGB(0x1d78bb),1.45f))g.DrawBezier(pen,6,21,11,22,11,12,17,12);
    Dot(g,RGB(0xf8fffd),12,7,1.2f);
    Dot(g,RGB(0x81f5ff),8,10,1);
    Dot(g,Color.White,26,11,.85f);
 }
 internal static void Badge(Graphics g,int id,bool ring,float k,int h,Color arc,Color track,double level,bool light){
   float mid=h/2f;
   if(ring){
      float r=16.45f*k;
      using(var pen=new Pen(track,1.85f*k))g.DrawEllipse(pen,19*k-r,mid-r,2*r,2*r);
      if(level>0)using(var pen=new Pen(arc,1.95f*k)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawArc(pen,19*k-r,mid-r,r*2,r*2,-90,(float)(360*level));}
   }
   float size=(ring?28.5f:34)*k,x=19*k-size/2,y=mid-size/2;
   var old=g.Save();
   try{
     g.TranslateTransform(x,y);g.ScaleTransform(size/32,size/32);
     var hue=Hue(id,light);
     if(id==17){
       Sunrise(g);
     }else if(id==18){
       Abyss(g);
     }else if(id==19||id==20){
       MatrixGlyph(g,id==19,light);
     }else if(id==6||id==7){
       Color c1=id==6?RGB(0x6aeeff):RGB(0xff91ec),c2=id==6?RGB(0x3869db):RGB(0x6939db);
       using(var grad=new LinearGradientBrush(new RectangleF(2,2,28,28),c1,c2,60f))g.FillEllipse(grad,2,2,28,28);
       using(var pen=new Pen(Color.FromArgb(167,Color.White),1.3f))g.DrawEllipse(pen,2,2,28,28);
       Glow(g,Color.FromArgb(199,c1),19,24,22,12);
       using(var b=new LinearGradientBrush(new RectangleF(6,4,19,12),Color.FromArgb(226,Color.White),Color.FromArgb(9,Color.White),90f))g.FillEllipse(b,6,4,19,12);
       Stroke(g,Color.White,2.2f,10,17,14,21,22,12);
       Dot(g,Color.White,10,8,1.7f);Dot(g,Color.FromArgb(196,Color.White),24,21,1);
     }else if(id==8){
       Poly(g,RGB(0x2d3548),2,6,16,2,30,6,27,22,16,31,5,22);
       for(int f=0;f<2;f++){
         Poly(g,RGB(0xdce3ed),16,3,8,5,6,12,10,22,16,26);
         Poly(g,RGB(0x67728e),6,12,12,14,16,26,10,22);
         Poly(g,RGB(0x242538),6,12,16,15,16,20,8,17);
         Stroke(g,RGB(0x66f9ff),1.8f,9,15,14,16.5f);
         Poly(g,RGB(0xff993c),0,3,16,11,16,14,6,10);
         Stroke(g,RGB(0xffcf6e),1.1f,1,3,16,11);
         g.TranslateTransform(32,0);g.ScaleTransform(-1,1);
       }
       Poly(g,RGB(0xf05428),13,5,19,5,16,14);Poly(g,RGB(0xef4027),13,24,16,21,19,24,16,29);
     }else if(id==9){
       for(int i=0;i<4;i++){for(int j=9;j<=23;j+=7){Stroke(g,hue,1.4f,j,2,j,7);Dot(g,hue,j,2,1.4f);}g.TranslateTransform(32,0);g.RotateTransform(90);}
       using(var p=Frame(6,6,20,20,3))using(var pen=new Pen(hue,1.8f)){g.FillPath(Brushes.MidnightBlue,p);g.DrawPath(pen,p);}
       Stroke(g,RGB(0x6cf0ff),2.2f,11,13,14,16,11,19);Stroke(g,Color.White,1.9f,17,19,21,19);
     }else if(id==10){
       Dot(g,RGB(0xf1efe2),16,16,14.1f);Dot(g,RGB(0xda5243),20,10,4);
       Poly(g,RGB(0xaac7bc),2,17,10,9,19,17,22,12,30,17,23,24,9,23);
       Poly(g,RGB(0x4b7f73),4,22,15,14,22,19,28,18,22,26,13,28);
       Poly(g,RGB(0x183f43),3,20,10,17,18,23,27,20,22,26,15,29,7,26);
       Stroke(g,RGB(0xfffbed),1.3f,6,21,16,21,12,23,21,24);
     }else{
       Dot(g,RGB(0x252b54),16,16,14);
       for(int j=0;j<3;j++)using(var pen=new Pen(new[]{RGB(0x6fffd8),RGB(0x62c9ff),RGB(0xb18eff)}[j],2.1f))g.DrawBezier(pen,3,17+3*j,12,6+3*j,19,24+3*j,28,9+3*j);
       Glint(g,Color.White,16,8,4.6f);Glint(g,Color.White,20,25,2.2f);
     }
   }finally{g.Restore(old);}
 }
}
}
