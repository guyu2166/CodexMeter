using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using LocalQuota;

// In-memory data only. Never read live session files or query an account.
internal static class UsagePanelCheck {
    static int checks;
    const int Top=13;
    static readonly DateTime Now=new DateTime(2027,1,2,10,24,15);
    static readonly Point None=new Point(-1,-1);
    static void Check(bool ok,string what){
        if(!ok)throw new Exception("Usage UI: "+what);
        checks++;
    }
    static Point Center(int h,int d){return new Point(107+h*17,Top+58+d*19);}
    static UsageWeek Sample(){
        var week=new UsageWeek{FirstDay=Now.Date.AddDays(-6)};
        for(int h=0;h<=5;h++)week.Tokens[0,h]=h*h*1000;
        week.Tasks[0,3]=2;
        week.Tasks[6,10]=17;
        week.Tokens[6,10]=12345678;
        week.Tokens[6,11]=Int64.MaxValue;
        week.Tasks[6,11]=Int32.MaxValue;
        return week;
    }
    static void Geometry(){
        Check(Board.UsageHeight==197,"card and bottom gap height");
        Check(Board.UsageHit(Center(23,0),Top)==new Point(23,0),"live clock wrapper");
        foreach(int offset in new[]{0,Top,747})
            for(int day=0;day<7;day++)for(int hour=0;hour<24;hour++){
                Point p=Center(hour,day);
                p.Offset(0,offset-Top);
                var cell=day==6&&hour>Now.Hour?None:new Point(hour,day);
                Check(Board.UsageHit(p,offset,Now)==cell,"center");
                Check(Board.UsageHit(new Point(p.X-7,p.Y-7),offset,Now)==cell,"inclusive first pixel");
                Check(Board.UsageHit(new Point(p.X+7,p.Y+7),offset,Now)==cell,"inclusive last pixel");
                Check(Board.UsageHit(new Point(p.X+8,p.Y),offset,Now)==None,"column gutter");
                Check(Board.UsageHit(new Point(p.X,p.Y+8),offset,Now)==None,"row gutter");
            }
        foreach(var p in new[]{new Point(99,Top+51),new Point(100,Top+50),new Point(508,Top+51),
            new Point(101,Top+184),new Point(560,Top+86),new Point(0,0)})
            Check(Board.UsageHit(p,Top)==None,"outside grid");
    }
    static void Units(){
        Check(Board.FormatTokens(0)=="0 Token"&&Board.FormatTokens(9999)=="9,999 Token","small exact units");
        Check(Board.FormatTokens(10000)=="1 万 Token"&&Board.FormatTokens(12345)=="1.23 万 Token","ten-thousand units");
        Check(Board.FormatTokens(12350)=="1.24 万 Token"&&Board.FormatTokens(99999949)=="9999.99 万 Token","round once");
        Check(Board.FormatTokens(99999950)=="1 亿 Token"&&Board.FormatTokens(100000000)=="1 亿 Token","rounded promotion");
        Check(Board.FormatTokens(123500000)=="1.24 亿 Token"&&Board.FormatTokens(500000000)=="5 亿 Token","hundred-million units");
        Check(Board.FormatTokens(Int64.MaxValue)=="92233720368.55 亿 Token","max hourly token count");
    }
    static void Values(){
        var week=Sample();
        var view=new Board.UsageView(week,Now);
        Check(view.First.Year==2026&&view.First.Day==27&&view.Hours[6]==11,"calendar and current hour");
        Check(view.Tasks[0]==2&&view.Tokens[0]==55000,"daily totals");
        Check(view.Tasks[6]==17&&view.Tokens[6]==12345678&&view.Peak==12345678,"future excluded");
        Check(view.Detail(None).Contains("19 个任务")&&view.Detail(None).Contains("1240.07 万 Token"),"weekly totals");
        Check(view.Detail(new Point(10,6))=="01/02   10:00–10:59     17 个任务   ·   1234.57 万 Token","current hour and units");
        Check(view.Detail(new Point(23,0)).Contains("12/27   23:00–23:59")&&view.Detail(new Point(0,1)).Contains("0 Token"),"midnight and zero");
        Check(!view.Selectable(new Point(11,6))&&view.Detail(new Point(11,6))==view.Detail(None),"future hover ignored");
        Check(view.Detail(new Point(24,7))==view.Detail(None),"invalid selection ignored");
        var missing=new Board.UsageView(null,Now);
        Check(missing.Detail(None)==""&&missing.Detail(new Point(1,0)).Contains("暂无数据"),"unavailable");
        Check(missing.Detail(new Point(23,6))=="","future ignored even if no data");
        week.Partial=true;
        var partial=new Board.UsageView(week,Now);
        Check(partial.Detail(None).Contains("已统计")&&partial.Detail(new Point(8,0)).Contains("暂无数据")
            &&partial.Detail(new Point(10,6)).Contains("1234.57 万 Token"),"partial data");
        week.Tokens[1,1]=week.Tokens[1,2]=Int64.MaxValue;
        week.Tasks[1,1]=week.Tasks[1,2]=Int32.MaxValue;
        var large=new Board.UsageView(week,Now);
        Check(large.Tokens[1]==2m*Int64.MaxValue&&large.Tasks[1]==2L*Int32.MaxValue,"overflow-free day totals");
        for(int d=0;d<7;d++)for(int h=0;h<24;h++){
            week.Tokens[d,h]=Int64.MaxValue;
            week.Tasks[d,h]=Int32.MaxValue;
        }
        var max=new Board.UsageView(week,Now.Date.AddHours(23));
        var summary=max.Detail(None);
        Check(summary.Contains(Board.FormatTokens(168m*Int64.MaxValue))
            &&summary.Contains((168L*Int32.MaxValue).ToString("N0",System.Globalization.CultureInfo.InvariantCulture)),
            "overflow-free full week at maximum values");
    }
    static Bitmap Paint(UsageWeek week,Point hover,float scale){
        var b=new Bitmap((int)Math.Ceiling(Board.Width*scale),(int)Math.Ceiling((Top+Board.UsageHeight)*scale),PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(b)){
            g.Clear(Color.FromArgb(13,22,32));
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
            g.ScaleTransform(scale,scale);
            Board.UsageCard(g,Top,week,"",hover,Now);
        }
        return b;
    }
    static Color Read(Bitmap image,Point p,float scale){
        return image.GetPixel((int)(p.X*scale),(int)(p.Y*scale));
    }
    static void Rendering(){
        var week=Sample();
        week.Tokens[6,10]=25000;
        foreach(float scale in new[]{.70f,1f,1.25f,1.5f,2f}){
            using(var image=Paint(week,None,scale))
            using(var selected=Paint(week,new Point(5,0),scale))
            using(var futureHover=Paint(week,new Point(21,6),scale))
            using(var missing=Paint(null,None,scale)){
                Check(Read(image,new Point(17,Top+35),scale).R==23,"card at expected origin");
                Check(Read(image,new Point(280,Top+Board.UsageHeight-3),scale).R==13,"gap after card");
                int prior=-1;
                for(int h=0;h<=5;h++){
                    Color c=Read(image,Center(h,0),scale);
                    int brightness=3*c.R+6*c.G+c.B;
                    Check(brightness>prior,"higher token count increases brightness");
                    prior=brightness;
                }
                Point idle=Center(0,0),future=Center(21,6);
                idle.Offset(-3,4);
                var empty=Read(image,idle,scale);
                var unavailable=Read(missing,idle,scale);
                var later=Read(image,future,scale);
                Check(empty!=unavailable&&empty!=later&&unavailable!=later,"zero, missing, future differ");
                Check(later==Read(image,new Point(17,Top+35),scale),"future uses card background");
                for(int h=11;h<=23;h++){
                    var point=Center(h,6);
                    Check(Read(futureHover,point,scale)==later&&Read(missing,point,scale)==later,"future cells stay empty");
                }
                Check(Read(image,new Point(285,Top+15),scale)==Read(futureHover,new Point(285,Top+15),scale),"future no hover pill");
                Check(Read(image,new Point(285,Top+15),scale)!=Read(selected,new Point(285,Top+15),scale),"hover shows detail pill");
                Check(Read(image,new Point(747,Top+126),scale).R==13,"right margin");
                Check(Read(image,new Point(732,Top+21),scale).R==23,"right corner clear");
            }
        }
    }
    static int Main(){
        Geometry();Units();Values();Rendering();
        Console.WriteLine("Usage panel checks: {0} passed",checks);
        return 0;
    }
}
