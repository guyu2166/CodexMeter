using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
namespace LocalQuota {
// Static waist-up artwork. Decode the embedded sheet only on the first portrait request.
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
 static Bitmap Get(int id){
    if(!Themes.IsPortrait(id))throw new ArgumentOutOfRangeException("id");
    if(cards[id]==null){
       bool newer=id>=12; int first=newer?12:1,offset=newer?5:0;
       string resource=newer?"LocalQuota.Classic.png":"LocalQuota.Art.png";
       using(var stream=typeof(Portrait).Assembly.GetManifestResourceStream(resource))
       using(var src=new Bitmap(stream)){
          for(int j=0;j<5;j++)cards[first+j]=Scale(src,Crops[offset+j],384);
       }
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
