using System;
using System.IO;
using System.Text;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Text;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using LocalQuota;
class DesignCheck {
 [DllImport("user32.dll")]static extern IntPtr CreatePopupMenu();
 [DllImport("user32.dll")]static extern bool DestroyMenu(IntPtr menu);
 [DllImport("user32.dll")]static extern uint GetMenuState(IntPtr menu,uint id,uint flags);
 [DllImport("user32.dll")]static extern int GetMenuItemCount(IntPtr menu);
 [DllImport("user32.dll")]static extern IntPtr GetSubMenu(IntPtr menu,int pos);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetMenuString(IntPtr menu,uint id,StringBuilder text,int cch,uint flags);
 static int checks;
 static void Expect(bool b){if(!b)throw new Exception("Check "+checks+" failed");checks++;}
 static void ValidateMenu(Appearance a){
   // Test only the menu builder against a fresh off-screen menu, with no CLI or startup.
   var host=(Manager)FormatterServices.GetUninitializedObject(typeof(Manager));
   typeof(Manager).GetField("pref",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(host,a);
   var menu=CreatePopupMenu();
   try{
     typeof(Manager).GetMethod("StyleMenu",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(host,new object[]{menu});
     Expect(GetMenuItemCount(menu)==6);
     for(uint i=0;i<6;i++){
       var text=new StringBuilder(96);GetMenuString(menu,i,text,96,0x400);Console.WriteLine(text);
       if(i>=2&&i<=4){IntPtr sub=GetSubMenu(menu,(int)i);Expect(GetMenuItemCount(sub)==new[]{0,0,4,3,6}[i]);}
     }
     Expect((GetMenuState(menu,10,0)&8)!=0);
     Expect((GetMenuState(GetSubMenu(menu,2),23,0)&8)!=0);
     Expect((GetMenuState(GetSubMenu(menu,3),32,0)&8)!=0);
     Expect((GetMenuState(GetSubMenu(menu,4),40,0)&8)!=0);
   }finally{DestroyMenu(menu);}
 }
 static void Say(Graphics g,string s,int x,int y,float size,Color c,bool bold){
  using(var f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(c))g.DrawString(s,f,brush,x,y);
 }
 static Bitmap Panel(int w,int h,Reading r,Appearance a,bool light){
   var b=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
   using(var g=Graphics.FromImage(b))Face.Paint(g,w,h,r,null,light,a);
   Expect(b.GetPixel(w-1,h-1).A==(a.Transparent?1:255));
   if(a.Bar){
     var left=b.GetPixel(a.Ring?44:13,h-2);var right=b.GetPixel(w-16,h-2);
     Console.WriteLine("BAR: "+left+" vs "+right); Expect(left.A>=230);
     Expect(left.ToArgb()!=right.ToArgb());
   }
   return b;
 }
 static int Main(){try{TestAll();return 0;}catch(Exception ex){Console.WriteLine(ex.GetType().Name+" "+ex.Message);return 1;}} static void TestAll(){
   ValidateMenu(new Appearance());
   var a=new WindowQuota{Duration=10080,Used=35,Seconds=2417447000L};
   var b=new WindowQuota{Duration=300,Used=18,Seconds=2417357000L};
   var single=new Reading(a);
   int[] order={3,2,1,0};
   using(var pic=new Bitmap(640,210)){
     using(var g=Graphics.FromImage(pic)){
       g.Clear(Color.FromArgb(247,249,251));
       g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
       for(int i=0;i<4;i++){
         int x=10+315*(i%2),y=5+100*(i/2);
         var pref=new Appearance{Mode=order[i],Stroke=i==1?3:2,ColorCode=i==1?0x66BAFF:i==2?0xC5A5FF:-1};
         Say(g,new[]{"圆环和横条 · 默认","仅横条 · 蓝色加粗","仅圆环 · 紫色","隐藏进度"}[i],x+5,y+3,14,Color.FromArgb(42,53,71),true);
         using(var brush=new LinearGradientBrush(new Rectangle(x,y+28,305,57),Color.FromArgb(25,31,43),Color.FromArgb(48,59,69),0f))
           g.FillRectangle(brush,x,y+28,305,57);
         int width=pref.Width(false);
         using(var frame=Panel(width,38,single,pref,false))g.DrawImageUnscaled(frame,x+(305-width)/2,y+37);
       }
     }
     pic.Save("work/choices.png",ImageFormat.Png);
   }
   for(int i=0;i<4;i++)for(int j=1;j<4;j++)foreach(bool t in new[]{false,true})foreach(bool light in new[]{false,true}){
     Console.WriteLine("case "+checks+" "+i+" "+j+" "+t+" "+light);var p=new Appearance{Mode=i,Stroke=j,Transparent=t,ColorCode=0x51A9FF};
     Expect(Appearance.Decode(p.Encode()).Encode()==p.Encode());
     using(var frame=Panel(p.Width(false),38,single,p,light)){}
     using(var doubleFrame=new Bitmap(p.Width(true),38,PixelFormat.Format32bppPArgb))using(var g=Graphics.FromImage(doubleFrame))Face.Paint(g,doubleFrame.Width,38,new Reading(a,b),null,light,p);
   }
   var invalid=Appearance.Decode("Style=6\nThickness=0\nColor=oops\nTransparent=9\n");
   Expect(invalid.Encode()==new Appearance().Encode());
   Console.WriteLine("menu+render+settings checks "+checks+" passed");
 }
}
