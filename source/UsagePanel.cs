using System;
using System.Drawing;
using System.Globalization;

namespace LocalQuota {
internal static partial class Board {
    internal const int UsageHeight=197;
    const int UsageLeft=100,UsageTop=51,UsageDX=17,UsageDY=19,UsageSize=15;
    static readonly Color UsageZero=Color.FromArgb(40,60,78),
        UsageMissing=Color.FromArgb(47,57,71), UsageLow=Color.FromArgb(17,95,113),
        UsageMid=Color.FromArgb(24,171,158), UsageHigh=Color.FromArgb(154,250,195);

    // Drawing and hit-testing share the same design coordinates. Gutters are not cells.
    internal static Point UsageHit(Point designPoint,int y){
        return UsageHit(designPoint,y,DateTime.Now);
    }
    internal static Point UsageHit(Point designPoint,int y,DateTime localNow){
        int dx=designPoint.X-UsageLeft,dy=designPoint.Y-y-UsageTop;
        if(dx<0||dx>=24*UsageDX||dy<0||dy>=7*UsageDY||dx%UsageDX>=UsageSize||dy%UsageDY>=UsageSize)
            return new Point(-1,-1);
        int hour=dx/UsageDX,day=dy/UsageDY;
        return day==6&&hour>localNow.Hour?new Point(-1,-1):new Point(hour,day);
    }
    static bool UsageCell(Point p){return p.X>=0&&p.X<24&&p.Y>=0&&p.Y<7;}
    static Color UsageTone(long value,long peak){
        if(value<=0||peak<=0)return UsageZero;
        // A square-root scale keeps smaller sessions visible beside a large one.
        double t=Math.Sqrt((double)value/peak);
        return t<.5?Mix(UsageLow,UsageMid,t*2):Mix(UsageMid,UsageHigh,t*2-1);
    }
    static string UsageNumber(decimal n){return n.ToString("N0",CultureInfo.InvariantCulture);}
    internal static string FormatTokens(decimal count){
        if(count<10000m)return UsageNumber(count)+" Token";
        // Round once after summation, promoting a rounded 10,000 万 to 1 亿.
        bool useYi=count>=99999950m;
        decimal value=Decimal.Round(count/(useYi?100000000m:10000m),2,MidpointRounding.AwayFromZero);
        return value.ToString("0.##",CultureInfo.InvariantCulture)+(useYi?" 亿 Token":" 万 Token");
    }
    static string UsageCounts(long tasks,decimal tokens){
        return UsageNumber(tasks)+" 个任务   ·   "+FormatTokens(tokens);
    }

    // Only aggregates enter this view. The axes follow the reader's local calendar.
    internal sealed class UsageView {
        internal readonly DateTime First;
        internal readonly long[] Tasks=new long[7];
        internal readonly decimal[] Tokens=new decimal[7];
        internal readonly int[] Hours=new int[7];
        internal readonly long Peak;
        readonly UsageWeek week;
        readonly DateTime now;
        readonly long taskTotal;
        readonly decimal tokenTotal;
        readonly bool any;
        internal UsageView(UsageWeek data,DateTime localNow){
            now=localNow;
            week=data;
            First=week==null?now.Date.AddDays(-6):week.FirstDay.Date;
            for(int d=0;d<7;d++)for(int h=0;h<24;h++){
                long value=Value(d,h);
                if(value<0)continue;
                any=true;
                Hours[d]++;
                Tasks[d]+=week.Tasks[d,h];Tokens[d]+=value;
                taskTotal+=week.Tasks[d,h];tokenTotal+=value;
                Peak=Math.Max(Peak,value);
            }
        }
        internal long Value(int day,int hour){
            if(First.AddDays(day).AddHours(hour)>now)return -2;
            if(week==null||week.Tokens[day,hour]<0||week.Tasks[day,hour]<0)return -1;
            // Partial input cannot prove inactivity for a bucket with no observations.
            if(week.Partial&&week.Tokens[day,hour]==0&&week.Tasks[day,hour]==0)return -1;
            return week.Tokens[day,hour];
        }
        internal bool Selectable(Point hover){return UsageCell(hover)&&Value(hover.Y,hover.X)!=-2;}
        internal string Detail(Point hover){
            if(!Selectable(hover))return !any?"":(week.Partial?"已统计   ":"合计   ")+UsageCounts(taskTotal,tokenTotal);
            int d=hover.Y,h=hover.X;
            string when=First.AddDays(d).AddHours(h).ToString("MM/dd   HH':00'",CultureInfo.InvariantCulture)
                +"–"+h.ToString("00",CultureInfo.InvariantCulture)+":59";
            long value=Value(d,h);
            return when+"     "+(value==-1?"暂无数据":UsageCounts(week.Tasks[d,h],value));
        }
    }

    // Keep units and all digits visible even for a day of 24 maximum-sized counters.
    static void UsageRight(Graphics g,string text,int x,int y,int width,int height,float size,Color color){
        float scale=1;
        if(text.Length*size>width){
            using(var font=new Font("Microsoft YaHei UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var format=StringFormat.GenericTypographic){
                float measured=g.MeasureString(text,font,PointF.Empty,format).Width;
                if(measured>width-3)scale=(width-3)/measured;
            }
        }
        if(scale>=1){
            Text(g,text,x,y,width,height,size,color,true,StringAlignment.Far);
            return;
        }
        var saved=g.Save();
        try{
            g.TranslateTransform(x+width,y);
            g.ScaleTransform(scale,1);
            Text(g,text,-width/scale,0,width/scale,height,size,color,true,StringAlignment.Far);
        }finally{g.Restore(saved);}
    }

    internal static void UsageCard(Graphics g,int y,UsageWeek data,string status,Point hover,DateTime localNow){
        var area=new Rectangle(12,y,732,UsageHeight-8);
        if(!g.VisibleClipBounds.IntersectsWith(area))return;
        var view=new UsageView(data,localNow);
        bool selected=view.Selectable(hover);
        Fill(g,Color.FromArgb(23,37,51),area.X,y,area.Width,area.Height,8);
        for(int i=0;i<4;i++)Fill(g,UsageTone((i+1)*(i+1),16),24+(i%2)*8,y+9+(i/2)*8,6.5f,6.5f,1.5f);
        Text(g,"近 7 天用量",46,y+3,85,26,14,Mint,true);
        if(String.IsNullOrWhiteSpace(status))status=data==null?"暂无本机用量":data.Partial?"部分记录不可用":"";
        if(status.Length!=0)Text(g,status,132,y+3,136,26,12,Gold);
        string detail=view.Detail(hover);
        bool compact=detail.Length>51;
        if(compact)detail=detail.Replace("     ","  ").Replace("   "," ");
        if(selected)Fill(g,Color.FromArgb(26,61,71),272,y+4,461,24,5);
        UsageRight(g,detail,279,y+3,selected?444:453,26,compact?12:13.5f,selected?Mint:Ink);

        Text(g,"日期",24,y+29,68,19,12,Muted,true);
        Text(g,"任务数",522,y+29,68,19,12,Muted,true,StringAlignment.Far);
        Text(g,"用量",600,y+29,132,19,12,Muted,true,StringAlignment.Far);
        Line(g,Rule,514,y+33,514,y+179);
        for(int h=0;h<24;h++)
            Text(g,h.ToString("00",CultureInfo.InvariantCulture),UsageLeft+h*UsageDX-1,y+29,UsageDX,19,
                 11.5f,selected&&h==hover.X?Mint:Muted,true,StringAlignment.Center,"Segoe UI");
        for(int d=0;d<7;d++){
            DateTime date=view.First.AddDays(d);
            bool today=date==localNow.Date;
            int row=y+UsageTop+d*UsageDY;
            Color ink=selected&&d==hover.Y||today?Mint:Ink;
            Text(g,date.ToString("MM/dd",CultureInfo.InvariantCulture),24,row-2,40,19,13,ink,true,StringAlignment.Near,"Segoe UI");
            Text(g,today?"今天":"周"+"日一二三四五六"[(int)date.DayOfWeek],67,row-2,30,19,12,today?Mint:Muted,today);
            for(int h=0;h<24;h++){
                int x=UsageLeft+h*UsageDX;
                long value=view.Value(d,h);
                if(value==-2)continue;
                Fill(g,value==-1?UsageMissing:UsageTone(value,view.Peak),x,row,UsageSize,UsageSize,3);
                if(value==-1)Line(g,Muted,x+5,row+7.5f,x+10,row+7.5f);
                if(selected&&hover.X==h&&hover.Y==d){
                    using(var outline=Themes.Frame(x-.5f,row-.5f,UsageSize+1,UsageSize+1,3))
                    using(var pen=new Pen(Color.White,1.4f))g.DrawPath(pen,outline);
                }
            }
            string tasks=view.Hours[d]>0?UsageNumber(view.Tasks[d]):"—";
            string tokens=view.Hours[d]>0?FormatTokens(view.Tokens[d]):"—";
            UsageRight(g,tasks,522,row-2,68,19,tasks.Length>9?11:13,view.Tasks[d]>0?ink:Muted);
            UsageRight(g,tokens,598,row-2,134,19,tokens.Length>16?11:12.5f,view.Tokens[d]>0?ink:Muted);
        }
    }
}
}
