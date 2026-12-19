using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using LocalQuota;using Appearance=LocalQuota.Appearance;
static class ThemeMenuTest{
 [DllImport("user32.dll")]static extern IntPtr CreatePopupMenu();
 [DllImport("user32.dll")]static extern bool DestroyMenu(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetSubMenu(IntPtr h,int pos);
 [DllImport("user32.dll")]static extern uint GetMenuState(IntPtr h,uint id,uint flags);
 [DllImport("user32.dll")]static extern int GetMenuItemCount(IntPtr h);
 [DllImport("user32.dll")]static extern uint GetMenuItemID(IntPtr h,int pos);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetMenuString(IntPtr h,uint id,StringBuilder b,int n,uint flags);
 static int count;
 const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
 const int MotionSwitch=100,ClearSwitch=101,BuiltInTab=102,AnimeTab=103;
 static void Expect(bool ok,string why){if(!ok)throw new Exception(why);count++;}
 static Rectangle Tile(int id){
   return (Rectangle)typeof(Gallery).GetMethod("Tile",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{id});
 }
 static Point Center(Gallery g,Rectangle r){
   return new Point((r.X+r.Width/2)*g.ClientSize.Width/Gallery.W,(r.Y+r.Height/2)*g.ClientSize.Height/Gallery.H);
 }
 static void Click(Gallery g,int id){
   Rectangle r=Tile(id);
   Expect(!r.IsEmpty&&new Rectangle(0,0,Gallery.W,Gallery.H).Contains(r),"tile in bounds "+id);
   Point p=Center(g,r);
   typeof(Gallery).GetMethod("OnMouseClick",flags).Invoke(g,new object[]{new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0)});
 }
 static void Tabs(){
   using(var g=new Gallery(new Appearance{Theme=21},null,null,false)){
     if(AnimePack.Installed){
       Click(g,AnimeTab);
       Expect(g.DialogResult==DialogResult.None,"switch to add-on page without saving");
       Click(g,12);
       Expect(g.Selection==12&&g.DialogResult==DialogResult.OK,"select anime from built-in page");
     }else{
       Expect(Tile(BuiltInTab).IsEmpty&&Tile(AnimeTab).IsEmpty,"tabs hidden without the add-on");
       for(int id=0;id<Themes.Names.Length;id++)
         if(Themes.IsAnime(id))Expect(Tile(id).IsEmpty,"unavailable gallery tile "+id);
       Click(g,22);
       Expect(g.Selection==22&&g.DialogResult==DialogResult.OK,"built-in selection without add-on");
     }
   }
   if(AnimePack.Installed)using(var g=new Gallery(new Appearance{Theme=4},null,null,false)){
     Click(g,BuiltInTab);
     Expect(g.DialogResult==DialogResult.None,"switch to built-ins without saving");
     Click(g,22);
     Expect(g.Selection==22&&g.DialogResult==DialogResult.OK,"select built-in from anime page");
   }
 }
 static void CheckMenu(IntPtr h,int selected){
   var sub=GetSubMenu(h,1);
   int separators=AnimePack.Installed?5:3;
   int length=GetMenuItemCount(sub),seen=0,gaps=0;
   Expect(sub!=IntPtr.Zero&&GetMenuItemCount(h)==2&&length==Themes.Order.Length+separators,"menu count");
   for(int pos=0;pos<length;pos++){
     uint state=GetMenuState(sub,(uint)pos,0x400);
     Expect(state!=UInt32.MaxValue,"menu position "+pos);
     if((state&0x800)!=0){gaps++;continue;}
     Expect(seen<Themes.Order.Length&&GetMenuItemID(sub,pos)==100+Themes.Order[seen],"menu order "+pos);
     seen++;
   }
   Expect(seen==Themes.Order.Length&&gaps==separators,"menu groups");
   for(int id=0;id<Themes.Names.Length;id++){
     uint command=(uint)(100+id);
     var title=new StringBuilder(200);
     int n=GetMenuString(sub,command,title,200,0);
     uint state=GetMenuState(sub,command,0);
     if(!Themes.Available(id)){
       Expect(n==0&&state==UInt32.MaxValue,"unavailable theme in menu "+id);
       continue;
     }
     Expect(state!=UInt32.MaxValue&&title.ToString()==Themes.Names[id],"menu item name "+id);
     Expect(((state&8)!=0)==(selected==id),"current theme check "+id);
   }
 }
 [STAThread]static int Main(){
   try{
     var m=(Manager)FormatterServices.GetUninitializedObject(typeof(Manager));
     foreach(int i in Themes.Order){
       var a=new Appearance{Theme=i,Mode=1};
       typeof(Manager).GetField("pref",flags).SetValue(m,a);
       var h=CreatePopupMenu();
       try{
         typeof(Manager).GetMethod("ThemeMenu",flags).Invoke(m,new object[]{h});
         CheckMenu(h,i);
       }finally{DestroyMenu(h);}
       using(var gallery=new Gallery(a,null,null,false)){
         Click(gallery,MotionSwitch);
         Expect(gallery.Animated&&!a.Animated&&gallery.DialogResult==DialogResult.None,"preview does not overwrite settings");
         typeof(Gallery).GetMethod("OnMouseLeave",flags).Invoke(gallery,new object[]{EventArgs.Empty});
         Expect(!((Timer)typeof(Gallery).GetField("ticker",flags).GetValue(gallery)).Enabled,"pause off window");
         typeof(Gallery).GetMethod("ProcessCmdKey",flags).Invoke(gallery,new object[]{new Message(),Keys.D});
         Expect(!gallery.Animated,"D shortcut");
         Click(gallery,ClearSwitch);
         Expect(!gallery.Transparent&&a.Transparent&&gallery.DialogResult==DialogResult.None,"transparent preview");
         typeof(Gallery).GetMethod("ProcessCmdKey",flags).Invoke(gallery,new object[]{new Message(),Keys.T});
         Expect(gallery.Transparent,"T shortcut");
         Click(gallery,i);
         Expect(gallery.Selection==i && gallery.DialogResult==DialogResult.OK,"card selection "+i);
       }
     }
     Tabs();
     var old=Appearance.Decode("Transparent=1\nStyle=1\nThickness=2\nColor=auto");
     Expect(old.Theme==0 && old.Ring && !old.Bar,"migration");
     string week=@"{""usedPercent"":36,""windowDurationMins"":10080,""resetsAt"":2417447000}";
     string fh=@"{""usedPercent"":18,""windowDurationMins"":300,""resetsAt"":2417357000}";
     foreach(string[] pair in new[]{new[]{week,"null"},new[]{"null",fh},new[]{fh,week},new[]{week,fh},new[]{fh,"null"}}){
       string s="{\"id\":2,\"result\":{\"rateLimitsByLimitId\":{\"codex\":{\"primary\":"+pair[0]+",\"secondary\":"+pair[1]+"}}}}";
       var d=Reading.From(Cli.Parse(s));bool both=s.Contains(week)&&s.Contains(fh);
       Expect(d.Rows.Length==(both?2:1),"actual rows");
       Expect(d.Rows[0].Label==(s.Contains(week)?"周":"5h"),"window labels");
       if(both)Expect(d.Rows[1].Label=="5h"&&d.Rows[1].Left==82,"five-hour amount");
     }
     Console.WriteLine("Theme menu, gallery and duration tests: "+count+" passed");return 0;
   }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
 }
}
