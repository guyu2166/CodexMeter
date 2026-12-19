using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
namespace LocalQuota {
// Static mascots are embedded. The optional ten portraits use verified external sheets.
// Keep a small atlas plus one tiny cached raster per taskbar scale for each design.
internal static class Portrait {
 static readonly Rectangle[] Crops={
    new Rectangle(0,0,413,778),new Rectangle(419,0,382,778),
    new Rectangle(809,0,396,778),new Rectangle(1214,0,391,778),
    new Rectangle(1615,0,407,778),
    new Rectangle(0,25,449,699),new Rectangle(464,56,361,668),
    new Rectangle(865,124,410,600),new Rectangle(1279,68,452,656),
    new Rectangle(1736,65,436,659)
 };
 static readonly Bitmap[] cards=new Bitmap[Themes.Names.Length];
 static readonly Bitmap[] mini=new Bitmap[Themes.Names.Length];
 static Bitmap Scale(Bitmap source,Rectangle crop,int height){
    int width=(int)Math.Round(crop.Width*(double)height/crop.Height);
    var b=new Bitmap(Math.Max(width,1),height,PixelFormat.Format32bppPArgb);
    using(var g=Graphics.FromImage(b)){
       g.InterpolationMode=InterpolationMode.HighQualityBicubic;
       g.PixelOffsetMode=PixelOffsetMode.Half;
       g.DrawImage(source,new Rectangle(0,0,b.Width,b.Height),crop,GraphicsUnit.Pixel);
    }
    return b;
 }
 // The author's original comic is embedded unchanged. For the taskbar, only
 // clear the edge-connected white paper in the visible frame, keeping white fur.
 static Bitmap BearIcon(Bitmap original){
    var frame=new Rectangle(49,342,369,299);
    using(var icon=original.Clone(frame,PixelFormat.Format32bppArgb)){
        int w=icon.Width,h=icon.Height;
        var queue=new System.Collections.Generic.Queue<int>();
        var visited=new bool[w*h];
        for(int x=0;x<w;x++){queue.Enqueue(x);queue.Enqueue(x+w*(h-1));}
        for(int y=0;y<h;y++){queue.Enqueue(y*w);queue.Enqueue(y*w+w-1);}
        while(queue.Count>0){
            int i=queue.Dequeue();
            if(visited[i])continue;
            visited[i]=true;
            int x=i%w,y=i/w;
            var c=icon.GetPixel(x,y);
            if(Math.Min(c.B,Math.Min(c.R,c.G))<224)continue;
            icon.SetPixel(x,y,Color.Transparent);
            if(x>0)queue.Enqueue(i-1);
            if(x<w-1)queue.Enqueue(i+1);
            if(y>0)queue.Enqueue(i-w);
            if(y<h-1)queue.Enqueue(i+w);
        }
        return new Bitmap(icon);
    }
 }
 static Bitmap Get(int id){
    if(!Themes.Available(id)||!Themes.IsPortrait(id))throw new ArgumentOutOfRangeException("id");
    if(cards[id]==null){
       if(!Themes.IsAnime(id)){
          string icon=id==21?"LocalQuota.Bears.jpg":"LocalQuota.Puppies.png";
          using(var stream=typeof(Portrait).Assembly.GetManifestResourceStream(icon))
          using(var picture=new Bitmap(stream))
          using(var src=id==21?BearIcon(picture):picture.Clone(new Rectangle(48,84,238,154),PixelFormat.Format32bppArgb)){
             var canvas=new Bitmap(384,384,PixelFormat.Format32bppPArgb);
             float k=380f/Math.Max(src.Width,src.Height);
             float w=src.Width*k,h=src.Height*k;
             using(var g=Graphics.FromImage(canvas)){
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(src,new RectangleF((384-w)/2,(384-h)/2,w,h),new RectangleF(0,0,src.Width,src.Height),GraphicsUnit.Pixel);
             }
             cards[id]=canvas;
          }
          return cards[id];
       }
       bool newer=id>=12; int first=newer?12:1,offset=newer?5:0;
       int sheet=newer?1:0;
       using(var stream=AnimePack.Open(sheet))
       using(var src=new Bitmap(stream)){
          for(int j=0;j<5;j++)cards[first+j]=Scale(src,Crops[offset+j],384);
       }
       AnimePack.Release(sheet);
    }
    return cards[id];
 }
 internal static void Paint(Graphics g,int id,float x,float y,float size){
    var card=Get(id);int h=Math.Max(1,(int)Math.Round(size));
    if(h<101){
       if(mini[id]==null||mini[id].Height!=h){
           if(mini[id]!=null)mini[id].Dispose();
           mini[id]=Scale(card,new Rectangle(0,0,card.Width,card.Height),h);
       }
       var icon=mini[id];
       g.DrawImageUnscaled(icon,(int)Math.Round(x+(size-icon.Width)/2),(int)Math.Round(y));
    }else{
       var saved=g.Save();
       try{
          g.InterpolationMode=InterpolationMode.HighQualityBicubic;
          g.PixelOffsetMode=PixelOffsetMode.Half;
          float w=size*card.Width/card.Height;
          g.DrawImage(card,new RectangleF(x+(size-w)/2,y,w,size),new RectangleF(0,0,card.Width,card.Height),GraphicsUnit.Pixel);
       }finally{g.Restore(saved);}
    }
 }
}
}
