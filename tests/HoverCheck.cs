using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using LocalQuota;
using Pref=LocalQuota.Appearance;
internal static class HoverCheck {
    static int checks;
    static void Check(bool value,string what){
        if(!value)throw new InvalidOperationException("Failed: "+what);
        ++checks;
    }
    static RadarData Demo(){
        var rows=new RadarRow[9];
        for(int i=0;i<rows.Length;i++){
            rows[i]=new RadarRow{Name="Model "+(i+1),Average=141-i*7};
            for(int j=0;j<7;j++)if(j!=0||i==0)
                rows[i].Cells[j]=new RadarValue{Score=146.12-i*7.4-j*2.4,Cost=18.28/(j+1),Minutes=110.5/(j+1)};
        }
        return new RadarData{Rows=rows};
    }
    static Bitmap Draw(Pref p,RadarData data,IpData ip,float scale){
        var bmp=new Bitmap((int)(Board.Width*scale),(int)(Board.Height(p.Radar,p.Ip,data,p.Reset)*scale),PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(bmp))
            Board.Draw(g,bmp.Size,p,data,"演示数据",ip,"示例地址", "用量增加",true,0,new RefreshInfo{Quota="额度已更新  11:33:08"});
        return bmp;
    }
    static Bitmap FaceTest(Pref p){
        var b=new Bitmap(p.Width(false),38);
        using(var g=Graphics.FromImage(b))Face.Paint(g,b.Width,b.Height,new Reading(new WindowQuota{Used=26,Duration=10080,Seconds=2200000000L}),null,false,p,0.4f);
        return b;
    }
    static void Main(string[] args){
        var ip=new IpData{Address="192.0.2.18",Risk=14};
        var demo=Demo();
        var p=new Pref();
        Check(p.Radar&&p.Ip&&p.Dot&&p.Reset&&!p.MaskIp,"defaults");
        var old=Pref.Decode("Transparent=1\nAfterApps=1\nMotion=1\nTheme=4\n");
        Check(old.AfterApps&&old.Transparent&&old.Animated&&old.Theme==(AnimePack.Installed?4:0)&&
            old.Dot&&old.Radar&&old.Ip&&old.Reset,"upgrade");
        foreach(int action in new[]{70,71,72,73,74})Check(old.Apply(action),"action");
        var restored=Pref.Decode(old.Encode());
        Check(!restored.Radar&&!restored.Ip&&!restored.Dot&&!restored.Reset&&restored.MaskIp&&
            restored.Theme==old.Theme,"switch persistence");
        Check(!old.Encode().Contains(ip.Address)&&!old.Encode().Replace("LocalTokens=0","").Contains("Token"),"no private values");
        Check(!Board.DisplayIP(ip,true).Contains("192")&&Board.DisplayIP(ip,false)==ip.Address,"IP privacy");
        Check(Board.Pages(demo)==1&&Board.Pages(new RadarData{Rows=new RadarRow[64]})==7,"pages");
        foreach(var area in new[]{new Rectangle(-1920,0,1920,1032),new Rectangle(0,-1080,1920,1030),
            new Rectangle(0,0,1366,728),new Rectangle(0,0,1024,720),new Rectangle(5,50,2560,1380)}){
            foreach(int dpi in new[]{96,120,144,192}){
                foreach(int x in new[]{area.Left,area.Right-200}){
                    foreach(int y in new[]{area.Top-38,area.Bottom}){
                        var pos=Board.Place(area,new Rectangle(x,y,200,38),Board.Height(true,true,demo,true),dpi);
                        Check(area.Contains(pos)&&pos.Height>0&&pos.Width>0,"containment");
                    }
                }
            }
        }
        foreach(int id in Themes.Order)foreach(bool clear in new[]{true,false}){
            p=new Pref{Transparent=clear,Theme=id,Animated=false,IpLamp=false};
            using(var gray=FaceTest(p)){
                p.Consuming=true;p.Bright=true;
                using(var bright=FaceTest(p)){
                    p.Bright=false;
                    using(var dim=FaceTest(p)){
                        int x=gray.Width-8;
                        Check(gray.GetPixel(x,17).G==(Themes.Light(id,false,clear)?115:152),"gray "+id);
                        Check(bright.GetPixel(x,17).G==247&&dim.GetPixel(x,17).G==118,"pulse");
                    }
                }
            }
        }
        foreach(bool radar in new[]{true,false})foreach(bool showIp in new[]{true,false})
        foreach(bool ready in new[]{true,false})foreach(float z in new[]{.85f,1.0f,1.5f}){
            p=new Pref{Radar=radar,Ip=showIp};
            using(var pic=Draw(p,ready?demo:null,ready?ip:null,z))
                Check(pic.GetPixel(10,10).A>0,"paint");
        }
        // An explicit local test fixture may be supplied by the developer. No network calls.
        if(args.Length==1){
            using(var f=File.OpenRead(args[0]))demo=RadarData.Parse(PublicWeb.ReadBounded(f,true));
            Check(demo!=null,"fixture");
            int count=0;
            foreach(var row in demo.Rows)foreach(var cell in row.Cells)if(cell!=null)count++;
            Console.WriteLine("Radar rows={0}, cells={1}",demo.Rows.Length,count);
            using(var b=Draw(new Pref(),demo,ip,1f)) b.Save("work/board-sample.png",ImageFormat.Png);
            using(var b=Draw(new Pref(),demo,ip,1.25f)) b.Save("work/board-125.png",ImageFormat.Png);
            using(var b=Draw(new Pref{Radar=false,Reset=false},null,ip,1f))b.Save("work/ip-only.png",ImageFormat.Png);
        }
        Console.WriteLine("Hover checks: {0} passed",checks);
    }
}
