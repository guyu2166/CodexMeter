using System;
using System.Drawing;
using LocalQuota;
internal static class LampCheck {
    static int checks;
    static void Test(bool pass,string message){if(!pass)throw new Exception(message);checks++;}
    static void Main(){
        var p=new Appearance();
        Test(p.Dot&&p.ShowIpLamp&&Face.IpState(p)==0,"default");
        Test(p.Apply(76)&&Face.IpState(p)==-1&&!Appearance.Decode(p.Encode()).IpLamp,"toggle");
        p.Apply(76);
        using(var b=new Bitmap(190,38))
        using(var g=Graphics.FromImage(b)){
            foreach(bool lit in new[]{false,true})
            foreach(bool active in new[]{false,true})
            foreach(int ip in new[]{0,1,2}){
                p.Consuming=active;p.Bright=p.IpBright=lit;p.IpKnown=ip>0;p.IpAlert=ip>1;
                Face.Paint(g,190,38,null,"",false,p);
                var top=b.GetPixel(182,10);
                var bottom=b.GetPixel(182,25);
                Test(top.G==(!active?152:lit?247:118),"green phase");
                int state=ip==2&&lit?3:ip;
                Test(Face.IpState(p)==state&&bottom.ToArgb()==Face.IpColor(state).ToArgb(),"IP phase");
            }
            p.Ip=false;
            Test(!p.ShowIpLamp&&Face.IpState(p)==-1,"offline");
        }
        Console.WriteLine("Lamp checks: "+checks+" passed");
    }
}
