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
    static Point Center(int h,int d){return new Point(158+h*24,Top+68+d*22);}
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
        foreach(int offset in new[]{0,Top,747})
            for(int day=0;day<7;day++)for(int hour=0;hour<24;hour++){
                Point p=Center(hour,day);
                p.Offset(0,offset-Top);
                var cell=new Point(hour,day);
                Check(Board.UsageHit(p,offset)==cell,"center");
                Check(Board.UsageHit(new Point(p.X-10,p.Y-10),offset)==cell,"inclusive first pixel");
                Check(Board.UsageHit(new Point(p.X+9,p.Y+9),offset)==cell,"inclusive last pixel");
                Check(Board.UsageHit(new Point(p.X+10,p.Y),offset)==None,"column gutter");
                Check(Board.UsageHit(new Point(p.X,p.Y+10),offset)==None,"row gutter");
            }
        foreach(var p in new[]{new Point(147,Top+58),new Point(148,Top+57),new Point(724,Top+58),
            new Point(149,Top+212),new Point(818,Top+86),new Point(0,0)})
            Check(Board.UsageHit(p,Top)==None,"outside grid");
    }
    static void Values(){
        var week=Sample();
        var view=new Board.UsageView(week,Now);
        Check(view.First.Year==2026&&view.First.Day==27&&view.Hours[6]==11,"calendar and current hour");
        Check(view.Tasks[0]==2&&view.Tokens[0]==55000,"daily totals");
        Check(view.Tasks[6]==17&&view.Tokens[6]==12345678&&view.Peak==12345678,"future excluded");
        Check(view.Detail(None).Contains("19 个任务")&&view.Detail(None).Contains("12,400,678 Token"),"weekly totals");
        Check(view.Detail(new Point(10,6))=="01/02   10:00–10:59     17 个任务   ·   12,345,678 Token","exact current hour");
        Check(view.Detail(new Point(23,0)).Contains("12/27   23:00–23:59")&&view.Detail(new Point(0,1)).Contains("0 Token"),"midnight and zero");
        Check(view.Detail(new Point(11,6)).Contains("尚未到达"),"future message");
        Check(view.Detail(new Point(24,7))==view.Detail(None),"invalid selection ignored");
        var missing=new Board.UsageView(null,Now);
        Check(missing.Detail(None)==""&&missing.Detail(new Point(1,0)).Contains("暂无数据"),"unavailable");
        Check(missing.Detail(new Point(23,6)).Contains("尚未到达"),"future even if no data");
        week.Partial=true;
        var partial=new Board.UsageView(week,Now);
        Check(partial.Detail(None).Contains("已统计")&&partial.Detail(new Point(8,0)).Contains("暂无数据")
            &&partial.Detail(new Point(10,6)).Contains("12,345,678 Token"),"partial data");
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
        Check(summary.Contains((168m*Int64.MaxValue).ToString("N0",System.Globalization.CultureInfo.InvariantCulture))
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
            using(var missing=Paint(null,None,scale)){
                Check(Read(image,new Point(29,Top+35),scale).R==23,"card at expected origin");
                Check(Read(image,new Point(280,Top+Board.UsageHeight-3),scale).R==13,"gap after card");
                int prior=-1;
                for(int h=0;h<=5;h++){
                    Color c=Read(image,Center(h,0),scale);
                    int brightness=3*c.R+6*c.G+c.B;
                    Check(brightness>prior,"higher token count increases brightness");
                    prior=brightness;
                }
                Point idle=Center(0,0),future=Center(21,6);
                idle.Offset(-5,4);future.Offset(-5,4);
                var empty=Read(image,idle,scale);
                var unavailable=Read(missing,idle,scale);
                var later=Read(image,future,scale);
                Check(empty!=unavailable&&empty!=later&&unavailable!=later,"zero, missing, future differ");
                Check(Read(image,new Point(314,Top+17),scale)!=Read(selected,new Point(314,Top+17),scale),"hover shows detail pill");
                Check(Read(image,new Point(892,Top+19),scale)==Read(image,Center(5,0),scale)
                    &&Read(image,new Point(901,Top+19),scale).R==23,"brightest swatch and clear label gap");
            }
        }
    }
    static int Main(){
        Geometry();Values();Rendering();
        Console.WriteLine("Usage panel checks: {0} passed",checks);
        return 0;
    }
}
