using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

// Standalone masthead. From the repository root on Windows:
// csc /codepage:65001 /r:System.Drawing.dll /out:work\Showcase.exe docs\design\Showcase.cs
// work\Showcase.exe [output.png] [Bears.jpg] [Puppies.png]
// The quota figures below are fixed examples. No account or network access is used.
internal static class Showcase {
    const int W=1560, H=500, C=W/2;
    const string CN="Microsoft YaHei UI", EN="Segoe UI";
    static Color Ink(int rgb,int alpha=255) { return Color.FromArgb(alpha,(rgb>>16)&255,(rgb>>8)&255,rgb&255); }
    static readonly Color Mint=Ink(0x67F4CF);

    static GraphicsPath Rounded(float x,float y,float w,float h,float r) {
        var p=new GraphicsPath();
        p.AddArc(x,y,2*r,2*r,180,90);
        p.AddArc(x+w-2*r,y,2*r,2*r,270,90);
        p.AddArc(x+w-2*r,y+h-2*r,2*r,2*r,0,90);
        p.AddArc(x,y+h-2*r,2*r,2*r,90,90);
        p.CloseFigure();
        return p;
    }
    static void Dot(Graphics g,float x,float y,float radius,Color color) {
        using(var fill=new SolidBrush(color)) g.FillEllipse(fill,x-radius,y-radius,2*radius,2*radius);
    }
    static void Spark(Graphics g,float x,float y,float radius,Color color) {
        using(var path=new GraphicsPath())
        using(var fill=new SolidBrush(color)) {
            path.AddBezier(x,y-radius,x+1,y-1,x+2,y-1,x+radius*.8f,y);
            path.AddBezier(x+radius*.8f,y,x+2,y+1,x+1,y+1,x,y+radius);
            path.AddBezier(x,y+radius,x-1,y+1,x-2,y+1,x-radius*.8f,y);
            path.AddBezier(x-radius*.8f,y,x-2,y-1,x-1,y-1,x,y-radius);
            g.FillPath(fill,path);
        }
    }
    // Smooth light falloff without the radial banding of a GDI+ path gradient.
    static double Gaussian(double distance,double radius) {
        double v=distance/radius;
        return Math.Exp(-v*v);
    }
    static void Sea(Bitmap canvas) {
        int[] pixels=new int[W*H];
        var left=new double[W]; var right=new double[W]; var center=new double[W];
        for(int x=0;x<W;x++) {
            left[x]=Gaussian(x-130,326);
            right[x]=Gaussian(x-1430,312);
            center[x]=Gaussian(x-C,440);
        }
        for(int y=0;y<H;y++) {
            double side=Gaussian(y-305,276), top=Gaussian(y+20,182), k=1.0-y/(double)H;
            for(int x=0;x<W;x++) {
                double a=left[x]*side,b=right[x]*side,c=center[x]*top;
                int r=(int)(6+5*k+9*b+4*c);
                int g=(int)(19+13*k+76*a+52*b+45*c);
                int blue=(int)(32+13*k+66*a+66*b+24*c);
                pixels[y*W+x]=unchecked((int)0xff000000)|(r<<16)|(g<<8)|blue;
            }
        }
        var data=canvas.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,canvas.PixelFormat);
        try { Marshal.Copy(pixels,0,data.Scan0,pixels.Length); }
        finally { canvas.UnlockBits(data); }
    }
    static void Dial(Graphics g,float cx,float cy,float r) {
        using(var arc=new Pen(Ink(0x73E2D6,38),1.2f)) {
            g.DrawEllipse(arc,cx-r,cy-r,r*2,r*2);
            for(int i=0;i<128;i++) {
                var a=i*Math.PI/64;
                float x=(float)Math.Cos(a),y=(float)Math.Sin(a);
                int step=i%8==0?15:i%4==0?10:5;
                arc.Color=Ink(0x7EF8DD,i%8==0?95:44);
                arc.Width=i%8==0?2:1.5f;
                g.DrawLine(arc,cx+(r+6)*x,cy+(r+6)*y,cx+(r+6+step)*x,cy+(r+6+step)*y);
            }
        }
    }
    static void Background(Graphics g) {
        // Faint instrument dials frame the two illustrations.
        for(int y=17;y<H;y+=26)
        for(int x=13;x<W;x+=26)
            Dot(g,x,y,1.3f,Ink(0xB1FFF3,Math.Abs(x-C)<370?12:33));
        Dial(g,209,282,184);
        using(var edge=new Pen(Ink(0x82D8CB,159),3.5f)) g.DrawEllipse(edge,35,108,348,348);
        Dial(g,1351,282,184);
        Spark(g,52,86,12,Ink(0xFFDEAA));
        Spark(g,116,52,7,Mint);
        Spark(g,1181,141,12,Mint);
        Spark(g,1520,146,10,Ink(0xFFDEAA));
        Spark(g,364,74,9,Mint);
        // A centered index marks zero on the linear scale.
        for(int i=-17;i<=17;i++) {
            float len=i==0?25:i%4==0?15:7;
            using(var pen=new Pen(i==0?Mint:Ink(0x79EBD8,181-9*Math.Abs(i)),i==0?4:2.4f)) {
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawLine(pen,C+i*11,57,C+i*11,57-len);
            }
        }
    }

    static GraphicsPath Words(string text,string family,float size,bool bold) {
        var path=new GraphicsPath();
        using(var font=new FontFamily(family))
        using(var format=StringFormat.GenericTypographic)
            path.AddString(text,font,bold?(int)FontStyle.Bold:0,size,PointF.Empty,format);
        return path;
    }
    // Center using actual glyph bounds, including Latin ascenders and Chinese strokes.
    static void Paint(Graphics g,GraphicsPath path,float x,float y,Color top,Color bottom) {
        var b=path.GetBounds();
        using(var move=new Matrix()) {
            move.Translate(x-b.X-b.Width/2,y-b.Y-b.Height/2);
            path.Transform(move);
        }
        using(var fill=new LinearGradientBrush(new RectangleF(x-b.Width/2,y-b.Height/2-1,b.Width,b.Height+2),top,bottom,90f))
            g.FillPath(fill,path);
    }
    static void Label(Graphics g,string text,float x,float y,float size,string family,bool bold,Color color) {
        using(var path=Words(text,family,size,bold)) Paint(g,path,x,y,color,color);
    }
    static void Title(Graphics g) {
        using(var cn=Words("刻度",CN,80,true))
        using(var en=Words("CodexMeter",EN,88,true)) {
            float a=cn.GetBounds().Width,b=en.GetBounds().Width, dot=C+(a-b)/2;
            Paint(g,cn,dot-32-a/2,135,Ink(0xA0FFE2),Ink(0x49E9C7));
            Dot(g,dot,135,7,Mint);
            Paint(g,en,dot+32+b/2,135,Ink(0xFFFFFF),Ink(0xDEFBF8));
        }
        string[] sections={"任务栏额度","七天用量","重置预测","模型测评","出口 IP"};
        float[] widths=new float[sections.Length];
        float width=0;
        for(int i=0;i<sections.Length;i++)
            using(var path=Words(sections[i],CN,26,false)) width+=(widths[i]=path.GetBounds().Width)+(i==0?0:50);
        float left=C-width/2;
        for(int i=0;i<sections.Length;i++) {
            Label(g,sections[i],left+widths[i]/2,222,26,CN,false,Ink(0xD7EDEB));
            left+=widths[i]+50;
            if(i<sections.Length-1) Dot(g,left-25,222,3.3f,Mint);
        }
        using(var version=Rounded(1401,28,124,44,22))
        using(var ink=new SolidBrush(Ink(0x0F393F,217)))
        using(var pen=new Pen(Ink(0x78FBE3,100),1.4f)) {
            g.FillPath(ink,version); g.DrawPath(pen,version);
        }
        Label(g,"v2.3.3",1463,50,25,EN,true,Mint);
    }
    static void Gauge(Graphics g,int x,int y) {
        using(var pen=new Pen(Ink(0x466370),7.5f)) {
            g.DrawEllipse(pen,x-36,y-36,72,72);
            pen.StartCap=pen.EndCap=LineCap.Round;
            pen.Color=Mint;
            g.DrawArc(pen,x-36,y-36,72,72,-90,360*.76f);
            pen.Width=5.5f;
            pen.LineJoin=LineJoin.Round;
            g.DrawLines(pen,new[]{new Point(x-14,y-10),new Point(x-4,y),new Point(x-14,y+10)});
            g.DrawLine(pen,x+4,y+10,x+16,y+10);
        }
    }
    static void Row(Graphics g,int y,string name,string percent,string when,string remaining) {
        Label(g,name,593,y,30,CN,false,Ink(0xE7F0F4));
        Label(g,percent,694,y,38,EN,true,Mint);
        Label(g,when,853,y,33,EN,false,Ink(0xF3FAFC));
        Label(g,remaining,1021,y,29,CN,false,Ink(0xD4E6EF));
    }
    static void Preview(Graphics g) {
        var area=new Rectangle(426,283,708,154);
        using(var shadow=Rounded(area.X,area.Y+9,area.Width,area.Height,29))
        using(var ink=new SolidBrush(Ink(0x020916,43))) g.FillPath(ink,shadow);
        using(var shape=Rounded(area.X,area.Y,area.Width,area.Height,29))
        using(var panel=new LinearGradientBrush(area,Ink(0x193945),Ink(0x102430),84f))
        using(var edge=new LinearGradientBrush(area,Ink(0x79E0CE,175),Ink(0x50889D,115),79f))
        using(var line=new Pen(edge,2)) {
            g.FillPath(panel,shape); g.DrawPath(line,shape);
        }
        Gauge(g,493,358);
        Row(g,328,"周余","76%","12/24 10:30","4d后重置");
        Row(g,378,"5h余","62%","12/20 12:30","2h后重置");
        Dot(g,1104,328,14,Ink(0x4FFFAA,34)); Dot(g,1104,328,7.5f,Ink(0x57F7AA));
        Dot(g,1104,378,14,Ink(0x68B7FF,33)); Dot(g,1104,378,7.5f,Ink(0x68B7FF));
        for(int i=0;i<2;i++) {
            float x=562+275*i;
            using(var pen=new Pen(Ink(0x42616E),6)) {
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawLine(pen,x,412,x+254,412);
                pen.Color=Mint;
                g.DrawLine(pen,x,412,x+254*(i==0?.76f:.62f),412);
            }
        }
    }
    // Each portrait fills the dial. Clip the draw call only, leaving the input untouched.
    static void Portrait(Graphics g,string file,int cx,int cy,int radius,bool bears=false) {
        using(var image=Image.FromFile(file))
        using(var mask=new GraphicsPath())
        using(var edge=new Pen(Ink(0x82D8CB,170),3.5f)) {
            mask.AddEllipse(cx-radius,cy-radius,radius*2,radius*2);
            var state=g.Save();
            g.SetClip(mask,CombineMode.Intersect);
            float k=2f*(radius+2)/(bears?438:255);
            if(bears){
                g.FillPath(Brushes.White,mask);
                g.DrawImage(image,new RectangleF(cx-234*k,cy-489*k,k*image.Width,k*image.Height));
            }else{
                using(var paper=new SolidBrush(Ink(0xB3EFE1)))g.FillPath(paper,mask);
                g.DrawImage(image,new RectangleF(cx-k*166,cy-k*162,k*image.Width,k*image.Height));
            }
            g.Restore(state);
            g.DrawPath(edge,mask);
        }
    }
    static void Main(string[] args) {
        var output=Path.GetFullPath(args.Length>0?args[0]:"docs/images/cover.png");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        using(var canvas=new Bitmap(W,H,PixelFormat.Format32bppPArgb)) {
            Sea(canvas);
            using(var g=Graphics.FromImage(canvas)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.CompositingQuality=CompositingQuality.HighQuality;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                Background(g);
                Portrait(g,args.Length>1?args[1]:"source/Bears.jpg",209,282,174,true);
                Portrait(g,args.Length>2?args[2]:"source/Puppies.png",1351,282,174);
                Title(g);
                Preview(g);
            }
            canvas.Save(output,ImageFormat.Png);
        }
    }
}

