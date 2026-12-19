using System;
using System.Drawing;
using LocalQuota;
internal static class LampCheck {
    static int checks;
    static void Test(bool pass,string message){if(!pass)throw new Exception(message);checks++;}
    static void Pixel(Bitmap b,int x,int y,Color expected,string where){
        Test(b.GetPixel(x,y).ToArgb()==expected.ToArgb(),where);
    }
    static void Main(){
        var p=new Appearance();
        Test(p.Dot&&p.ShowIpLamp&&Face.IpState(p)==1,"default");
        Test(p.Apply(76)&&Face.IpState(p)==-1&&!Appearance.Decode(p.Encode()).IpLamp,"toggle");
        p.Apply(76);
        string settings=p.Encode();
        var idle=Color.FromArgb(142,152,164);
        var green=Color.FromArgb(49,247,164);
        var orange=Color.FromArgb(255,154,43);
        using(var b=new Bitmap(190,38))
        using(var g=Graphics.FromImage(b)){
            foreach(bool known in new[]{false,true})
            foreach(bool active in new[]{false,true})
            foreach(bool changed in new[]{false,true}){
                p.Consuming=active;p.IpKnown=known;p.IpAlert=changed;
                Test(p.Encode()==settings,"lamp state is transient");
                int ip=Face.IpState(p);
                Test(ip==(changed?3:1),"IP independent of region availability");
                p.Animated=true;
                foreach(float phase in new[]{0f,.25f,.5f,.75f}){
                    Face.Paint(g,190,38,null,"",false,p,phase);
                    Pixel(b,182,10,active?green:idle,"taskbar usage");
                    Pixel(b,182,25,changed?orange:idle,"taskbar IP");
                }
                p.Animated=false;
                using(var icon=Face.IconImage(active?3:1,ip))
                using(var tray=icon.ToBitmap()){
                    Pixel(tray,24,7,active?green:idle,"tray usage");
                    Pixel(tray,24,24,changed?orange:idle,"tray IP");
                }
                int height=Board.Height(p.Radar,p.Ip,null,p.Reset);
                using(var panel=new Bitmap(Board.Width,height))
                using(var canvas=Graphics.FromImage(panel)){
                    Board.Draw(canvas,panel.Size,p,null,"",null,"",active,0);
                    Pixel(panel,386,21,active?green:idle,"hover usage");
                    Pixel(panel,29,height-59,changed?orange:idle,"hover IP");
                }
            }
            p.Dot=false;
            Face.Paint(g,190,38,null,"",false,p);
            Pixel(b,182,17,orange,"IP alone");
            p.Dot=true;p.Ip=false;
            Test(!p.ShowIpLamp&&Face.IpState(p)==-1,"offline");
            Face.Paint(g,190,38,null,"",false,p);
            Pixel(b,182,17,green,"usage alone");
        }
        Console.WriteLine("Lamp checks: "+checks+" passed");
    }
}
