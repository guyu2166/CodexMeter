using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Globalization;
using LocalQuota;

internal static class ResetPanelCheck {
    static int count;
    static void Check(bool ok,string what){
        if(!ok)throw new Exception("Reset panel failed: "+what);
        count++;
    }
    static Bitmap Render(Appearance p,RadarData radar,ResetData data,string stamp,DateTime now,float scale){
        int h=Board.Height(p.Radar,p.Ip,radar,p.Reset,p.Week);
        var b=new Bitmap((int)(scale*Board.Width),(int)(scale*h));
        var ip=new IpData{Address="192.0.2.18",Risk=14,CountryCode="JP"};
        p.IpKnown=true;p.RegionSummary="常用 日本 · 10/24";p.IpAlert=true;
        using(var g=Graphics.FromImage(b))
            Board.Draw(g,b.Size,p,radar,"12 分钟前",ip,"4 分钟前",true,0,
                new RefreshInfo{Quota="额度 · 2 分钟前"},
                false,false,data,stamp,now);
        return b;
    }

    static void Main(string[] args){
        Check(Board.PurityColor(0)==Board.PurityColor(59.99)&&Board.PurityColor(59.99).R>Board.PurityColor(59.99).G,"below 60 red");
        Check(Board.PurityColor(60)==Board.PurityColor(89.99)&&Board.PurityColor(60).G>190&&Board.PurityColor(60).R>200,"60 to 90 yellow");
        Check(Board.PurityColor(90)==Board.PurityColor(100)&&Board.PurityColor(90).G>Board.PurityColor(90).R,"90 and above green");
        Check(Board.PurityColor(null)!=Board.PurityColor(0)&&Board.PurityColor(null)!=Board.PurityColor(90),"missing score neutral");
        var t=new DateTime(2026,12,19,7,46,50,DateTimeKind.Utc);
        var p=new Appearance();
        Check(p.Reset&&p.Apply(74)&&!p.Reset&&!Appearance.Decode(p.Encode()).Reset,"independent off");
        Check(p.Apply(74)&&p.Reset&&Appearance.Decode(p.Encode()).Reset,"independent on");
        Check(!Appearance.Decode("Radar=0\nIp=0\n").Reset,"respect previous offline mode");
        Check(Appearance.Decode("Radar=0\nIp=0\nReset=1\n").Reset,"reset only");
        Check(Appearance.Decode("Radar=1\nIp=0\n").Reset,"upgrade with online panel");
        var r=new ResetRecord{Stage="scheduled",AnnouncedUtc=t.AddHours(-2),AtUtc=t.Date.AddDays(1),
                Bound="before",Scope="所有付费用户"};
        var data=new ResetData{Pending=r,History=new[]{
            new ResetRecord{AtUtc=t.AddDays(-7),Occasion="示例"},
            new ResetRecord{AtUtc=t.AddDays(-15),Scope="所有付费用户"},
            new ResetRecord{AtUtc=t.AddDays(-370),Scope="付费用户"}}};
        Check(Board.Prediction(null,t)=="暂无"&&Board.Remaining(null,t)=="","no prediction");
        Check(Board.Prediction(r,t)=="12/20 08:00 前","CST and bound");
        Check(Board.Remaining(r,t)=="还剩 16 小时 13 分","match site minute");
        Check(Board.Remaining(r,r.AtUtc.Value.AddSeconds(-1))=="还剩 1 分钟","never zero minutes");
        Check(Board.Remaining(r,r.AtUtc.Value)==""&&Board.Prediction(r,r.AtUtc.Value)=="暂无","elapsed");
        Check(Board.Prediction(r,r.AtUtc.Value.AddMinutes(1))=="暂无"&&Board.Remaining(r,r.AtUtc.Value.AddMinutes(1))=="","deadline is not confirmation");
        Check(Board.Prediction(r,t.AddDays(7))=="暂无","stale cache");
        Check(Board.Beijing(new DateTime(2026,12,31,22,0,0,DateTimeKind.Utc),t)=="2027/01/01 06:00","year rollover");
        r.Bound="around";
        Check(Board.Prediction(r,t).EndsWith("左右")&&Board.Remaining(r,r.AtUtc.Value.AddMinutes(59))=="预计时段内","grace");
        Check(Board.Remaining(r,r.AtUtc.Value.AddMinutes(61))==""&&Board.Prediction(r,r.AtUtc.Value.AddMinutes(61))=="暂无","after grace");
        r.AtUtc=null;
        Check(Board.Prediction(r,t)=="时间待公布"&&Board.Remaining(r,t)=="已预告","no time given");
        Check(Board.Remaining(r,t.AddDays(2))=="等待确认","undated waiting");
        r.AtUtc=t.AddDays(2);
        Check(Board.Remaining(r,t)=="还剩 2 天","days");
        foreach(bool radar in new[]{false,true})foreach(bool ip in new[]{false,true})
        foreach(int rows in new[]{0,9,11})foreach(var fixture in new[]{data,new ResetData(),null})
        foreach(float z in new[]{.8f,1f,1.25f}){
            var pref=new Appearance{Ip=ip,Radar=radar,Reset=true};
            RadarData demo=null;
            if(rows!=0){
                demo=new RadarData{Rows=new RadarRow[rows]};
                for(int i=0;i<rows;i++)demo.Rows[i]=new RadarRow{Name="Model"};
            }
            int h=Board.Height(radar,ip,demo,true);
            Check(h==Board.Height(radar,ip,demo,false)+Board.ResetHeight,"independent card size");
            using(var b=Render(pref,demo,fixture,"旧值 · 35 分钟前",t,z)){
                int y=(int)((h-(ip?77:10)-Board.ResetHeight+35)*z);
                Check(b.GetPixel((int)(17*z),y).R==23,"card visible");
                Check(Board.RefreshHit(new Point((int)(688*z),(int)(28*z)),b.Size,h),"manual refresh aligned");
            }
            var area=new Rectangle(-1366,0,1366,720);
            Check(area.Contains(Board.Place(area,new Rectangle(-450,720,260,43),h,144)),"on-screen");
        }
        // Optional public fixtures for local visual review. No live network or account input.
        if(args.Length==3){
            var now=DateTime.Parse(args[2],CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal);
            var source=ResetData.Parse(File.ReadAllText(args[0]),now);
            RadarData table;
            using(var f=File.OpenRead(args[1]))table=RadarData.Parse(PublicWeb.ReadBounded(f,true));
            Check(source!=null&&table!=null,"complete public datasets");
            string stamp="12 分钟前";
            var week=new UsageWeek{FirstDay=now.ToLocalTime().Date.AddDays(-6)};
            var rng=new Random(246);
            for(int d=0;d<7;d++)for(int h=0;h<24;h++){
                if(d==6&&h>now.ToLocalTime().Hour)continue;
                if(h>=1&&h<7||rng.Next(10)<(h<8||h>21?7:2))continue;
                week.Tasks[d,h]=rng.Next(1,1+(h<8?2:h>15?8:5));
                week.Tokens[d,h]=week.Tasks[d,h]*rng.Next(1800,78000)*9L;
            }
            using(var b=Render(new Appearance{Week=true,WeekData=week,WeekStatus=""},table,source,stamp,now,1f))b.Save("work/forecast-board.png",ImageFormat.Png);
            var past=new ResetData{History=source.History};
            using(var b=Render(new Appearance{Radar=false,Ip=false},null,past,stamp,now,1f))b.Save("work/no-forecast.png",ImageFormat.Png);
            using(var b=Render(new Appearance{Radar=false,Ip=false},null,source,stamp,now,1f))b.Save("work/forecast-only.png",ImageFormat.Png);
        }
        Console.WriteLine("Reset panel checks: "+count+" passed");
    }
}
