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
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetMenuString(IntPtr h,uint id,StringBuilder b,int n,uint flags);
 static int count;
 static void Expect(bool ok,string why){if(!ok)throw new Exception(why);count++;}
 [STAThread]static int Main(){
   try{
     var flags=BindingFlags.Instance|BindingFlags.NonPublic;
     var m=(Manager)FormatterServices.GetUninitializedObject(typeof(Manager));
     for(int i=0;i<17;i++){
       var a=new Appearance{Theme=i,Mode=1};
       typeof(Manager).GetField("pref",flags).SetValue(m,a);
       var h=CreatePopupMenu();
       try{
         typeof(Manager).GetMethod("ThemeMenu",flags).Invoke(m,new object[]{h});
         var sub=GetSubMenu(h,1);
         Expect(GetMenuItemCount(h)==2&&GetMenuItemCount(sub)==22,"menu count");
         for(uint j=0;j<17;j++){
           var title=new StringBuilder(200);
           GetMenuString(sub,j+100,title,200,0);
           Expect(title.ToString()==Themes.Names[j],"menu item name "+j);
           Expect(((GetMenuState(sub,j+100,0)&8)!=0)==(i==j),"current theme check");
         }
       }finally{DestroyMenu(h);}
       using(var gallery=new Gallery(a,null,null,false)){
         var toggle=(Rectangle)typeof(Gallery).GetMethod("Tile",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{17});
         var switchPoint=new Point((toggle.X+toggle.Width/2)*gallery.ClientSize.Width/Gallery.W,(toggle.Y+toggle.Height/2)*gallery.ClientSize.Height/Gallery.H);
         typeof(Gallery).GetMethod("OnMouseClick",flags).Invoke(gallery,new object[]{new MouseEventArgs(MouseButtons.Left,1,switchPoint.X,switchPoint.Y,0)});
         Expect(gallery.Animated&&!a.Animated&&gallery.DialogResult==DialogResult.None,"preview does not overwrite settings");
         typeof(Gallery).GetMethod("OnMouseLeave",flags).Invoke(gallery,new object[]{EventArgs.Empty});
         Expect(!((Timer)typeof(Gallery).GetField("ticker",flags).GetValue(gallery)).Enabled,"pause off window");
         typeof(Gallery).GetMethod("ProcessCmdKey",flags).Invoke(gallery,new object[]{new Message(),Keys.D});
         Expect(!gallery.Animated,"D shortcut");
         var alpha=(Rectangle)typeof(Gallery).GetMethod("Tile",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{18});
         var ap=new Point((alpha.X+alpha.Width/2)*gallery.ClientSize.Width/Gallery.W,(alpha.Y+alpha.Height/2)*gallery.ClientSize.Height/Gallery.H);
         typeof(Gallery).GetMethod("OnMouseClick",flags).Invoke(gallery,new object[]{new MouseEventArgs(MouseButtons.Left,1,ap.X,ap.Y,0)});
         Expect(!gallery.Transparent&&a.Transparent&&gallery.DialogResult==DialogResult.None,"transparent preview");
         typeof(Gallery).GetMethod("ProcessCmdKey",flags).Invoke(gallery,new object[]{new Message(),Keys.T});
         Expect(gallery.Transparent,"T shortcut");
         var tile=(Rectangle)typeof(Gallery).GetMethod("Tile",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{i});
         var p=new Point((tile.X+tile.Width/2)*gallery.ClientSize.Width/Gallery.W,(tile.Y+tile.Height/2)*gallery.ClientSize.Height/Gallery.H);
         var mouse=new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0);
         typeof(Gallery).GetMethod("OnMouseClick",flags).Invoke(gallery,new object[]{mouse});
         Expect(gallery.Selection==i && gallery.DialogResult==DialogResult.OK,"card selection "+i);
       }
     }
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
