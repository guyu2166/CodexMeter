using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using LocalQuota;
internal class ThemeSheet {
 static long Offset(int minutes){
   return (long)(DateTime.UtcNow.AddMinutes(minutes)-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;
 }
 static void Write(string name,Reading data,Appearance s,int hover=-1){
    using(var pic=new Bitmap(Gallery.W,Gallery.H)){
      using(var g=Graphics.FromImage(pic))Gallery.PaintAll(g,s,data,null,name=="themes-light",hover,true);
      pic.Save(Path.Combine("work",name+".png"),ImageFormat.Png);
    }
 }
 static void Main(){
    var p=new Appearance{Mode=1,Theme=0};
    var week=new WindowQuota{Used=36,Duration=10080,Seconds=Offset(5*1440+347)};
    var shortWin=new WindowQuota{Used=18,Duration=300,Seconds=Offset(234)};
    Write("themes",new Reading(week),p);
    Write("themes-light",new Reading(week),p);
    Write("themes-dual",new Reading(week,shortWin),p);
    Write("themes-five",new Reading(shortWin),p);
    p.Mode=3;p.Transparent=false;
    Write("themes-solid",new Reading(week),p);
    if(!AnimePack.Installed)return;
    Write("themes-anime",new Reading(week),p,12);
    int[] anime=Array.FindAll(Themes.Order,Themes.IsAnime);
    if(anime.Length!=10)throw new InvalidOperationException("Expected ten optional anime portraits");
    using(var bmp=new Bitmap(1300,540,PixelFormat.Format32bppPArgb)){
      using(var g=Graphics.FromImage(bmp)){
        g.Clear(Color.Transparent);
        for(int i=0;i<anime.Length;i++)Portrait.Paint(g,anime[i],(i%5)*260,270*(i/5),260);
      }
      bmp.Save("work/portraits.png",ImageFormat.Png);
    }
 }
}
