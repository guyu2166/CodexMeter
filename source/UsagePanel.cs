using System;
using System.Drawing;
using System.Globalization;

namespace LocalQuota {
internal static partial class Board {
    internal const int UsageHeight=232;
    const int UsageLeft=148,UsageTop=58,UsageDX=24,UsageDY=22,UsageSize=20;
    static readonly Color UsageZero=Color.FromArgb(40,60,78), UsageFuture=Color.FromArgb(17,29,41),
        UsageMissing=Color.FromArgb(47,57,71), UsageLow=Color.FromArgb(17,95,113),
        UsageMid=Color.FromArgb(24,171,158), UsageHigh=Color.FromArgb(154,250,195);

    // Drawing and hit-testing share the same design coordinates. Gutters are not cells.
    internal static Point UsageHit(Point designPoint,int y){
        int dx=designPoint.X-UsageLeft,dy=designPoint.Y-y-UsageTop;
        if(dx<0||dx>=24*UsageDX||dy<0||dy>=7*UsageDY||dx%UsageDX>=UsageSize||dy%UsageDY>=UsageSize)
            return new Point(-1,-1);
        return new Point(dx/UsageDX,dy/UsageDY);
    }
    static bool UsageCell(Point p){return p.X>=0&&p.X<24&&p.Y>=0&&p.Y<7;}
    static Color UsageTone(long value,long peak){
        if(value<=0||peak<=0)return UsageZero;
        // A square-root scale keeps smaller sessions visible beside a large one.
        double t=Math.Sqrt((double)value/peak);
        return t<.5?Mix(UsageLow,UsageMid,t*2):Mix(UsageMid,UsageHigh,t*2-1);
    }
    static string UsageNumber(decimal n){return n.ToString("N0",CultureInfo.InvariantCulture);}
    static string UsageCounts(long tasks,decimal tokens){
        return UsageNumber(tasks)+" 个任务   ·   "+UsageNumber(tokens)+" Token";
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
        internal string Detail(Point hover){
            if(!UsageCell(hover))return !any?"":(week.Partial?"已统计   ":"合计   ")+UsageCounts(taskTotal,tokenTotal);
            int d=hover.Y,h=hover.X;
            string when=First.AddDays(d).AddHours(h).ToString("MM/dd   HH':00'",CultureInfo.InvariantCulture)
                +"–"+h.ToString("00",CultureInfo.InvariantCulture)+":59";
            long value=Value(d,h);
            return when+"     "+(value==-2?"尚未到达":value==-1?"暂无数据":UsageCounts(week.Tasks[d,h],value));
        }
    }

    static void UsageLegend(Graphics g,int y){
        Text(g,"Token",744,y+6,47,25,12.5f,Muted,true,StringAlignment.Near,"Segoe UI");
        Text(g,"少",791,y+6,18,25,12,Muted);
        for(int i=0;i<=5;i++)Fill(g,UsageTone(i*i,25),811+i*15,y+13,12,12,3);
        Text(g,"多",904,y+6,19,25,12,Muted);
        Line(g,Rule,925,y+11,925,y+27);
        Fill(g,UsageFuture,941,y+12,14,14,3);
        Line(g,Muted,945,y+22,951,y+16);
        Text(g,"未来时段",962,y+6,80,25,12,Muted);
    }

    internal static void UsageCard(Graphics g,int y,UsageWeek data,string status,Point hover,DateTime localNow){
        var area=new Rectangle(20,y,1040,UsageHeight-10);
        if(!g.VisibleClipBounds.IntersectsWith(area))return;
        var view=new UsageView(data,localNow);
        bool selected=UsageCell(hover);
        Fill(g,Color.FromArgb(23,37,51),area.X,y,area.Width,area.Height,9);
        for(int i=0;i<4;i++)Fill(g,UsageTone((i+1)*(i+1),16),37+(i%2)*9,y+11+(i/2)*9,7,7,1.6f);
        Text(g,"近 7 天用量",61,y+5,89,27,14,Mint,true);
        if(String.IsNullOrWhiteSpace(status))
            status=data==null?"暂无本机用量":data.Partial?"部分记录不可用":"本机时间";
        Text(g,status,151,y+6,143,25,12,data==null||data.Partial||status.Contains("上次")?Gold:Muted);
        string detail=view.Detail(hover);
        bool compact=detail.Length>52;
        if(compact)detail=detail.Replace("     ","  ").Replace("   "," ");
        if(selected)Fill(g,Color.FromArgb(26,61,71),298,y+6,428,26,6);
        Text(g,detail,301,y+5,422,27,compact?10.5f:detail.Length>43?12:13.5f,
             selected?Mint:Ink,true,StringAlignment.Center);
        UsageLegend(g,y);
        Text(g,"日期",37,y+33,100,22,12.5f,Muted,true);
        Text(g,"任务数",748,y+33,103,22,12.5f,Muted,true,StringAlignment.Far);
        Text(g,"Token 数",873,y+33,166,22,12.5f,Muted,true,StringAlignment.Far);
        Line(g,Rule,734,y+38,734,y+207);
        for(int h=0;h<24;h++)
            Text(g,h.ToString("00",CultureInfo.InvariantCulture),UsageLeft+h*UsageDX-2,y+33,24,22,
                 12.5f,selected&&h==hover.X?Mint:Muted,true,StringAlignment.Center,"Segoe UI");
        for(int d=0;d<7;d++){
            DateTime date=view.First.AddDays(d);
            bool today=date==localNow.Date;
            int row=y+UsageTop+d*UsageDY;
            Color ink=selected&&d==hover.Y||today?Mint:Ink;
            Text(g,date.ToString("MM/dd",CultureInfo.InvariantCulture),37,row-1,51,22,14,ink,true,StringAlignment.Near,"Segoe UI");
            Text(g,today?"今天":"周"+"日一二三四五六"[(int)date.DayOfWeek],94,row-1,45,22,12.5f,today?Mint:Muted,today);
            for(int h=0;h<24;h++){
                int x=UsageLeft+h*UsageDX;
                long value=view.Value(d,h);
                Color shade=value==-2?UsageFuture:value==-1?UsageMissing:UsageTone(value,view.Peak);
                Fill(g,shade,x,row,UsageSize,UsageSize,4);
                if(value==-2)Line(g,Color.FromArgb(82,106,124),x+6,row+14,x+14,row+6);
                if(value==-1)Line(g,Muted,x+7,row+10,x+13,row+10);
                if(selected&&hover.X==h&&hover.Y==d){
                    using(var outline=Themes.Frame(x-.5f,row-.5f,UsageSize+1,UsageSize+1,4))
                    using(var pen=new Pen(Color.White,1.6f))g.DrawPath(pen,outline);
                }
            }
            string tasks=view.Hours[d]>0?UsageNumber(view.Tasks[d]):"—";
            string tokens=view.Hours[d]>0?UsageNumber(view.Tokens[d]):"—";
            Text(g,tasks,748,row-1,103,22,tasks.Length>11?12:14,view.Tasks[d]>0?ink:Muted,true,StringAlignment.Far,"Segoe UI");
            Text(g,tokens,868,row-1,171,22,tokens.Length>20?11:14,view.Tokens[d]>0?ink:Muted,true,StringAlignment.Far,"Segoe UI");
        }
    }
}
}
