using System;
using System.Drawing;
using System.Globalization;

namespace LocalQuota {
internal static partial class Board {
    internal const int ResetHeight=85;

    // AI Reset Alert's Chinese page uses UTC+8. Account windows still use local time.
    internal static string Beijing(DateTime utc,DateTime nowUtc){
        DateTime local=utc.AddHours(8);
        return local.ToString(local.Year==nowUtc.AddHours(8).Year?"MM/dd HH:mm":"yyyy/MM/dd HH:mm",
            CultureInfo.InvariantCulture);
    }
    internal static string Prediction(ResetRecord item,DateTime nowUtc){
        if(item==null||!item.Current(nowUtc))return "暂无";
        if(item.Stage=="rolling_out"&&(!item.AtUtc.HasValue||item.AtUtc.Value<=nowUtc))return "正在陆续重置";
        if(!item.AtUtc.HasValue)return "时间待公布";
        string suffix=item.Bound=="before"?" 前":item.Bound=="around"?" 左右":item.Bound=="after"?" 后":"";
        return Beijing(item.AtUtc.Value,nowUtc)+suffix;
    }
    internal static string Remaining(ResetRecord item,DateTime nowUtc){
        if(item==null||!item.Current(nowUtc))return "";
        if(!item.AtUtc.HasValue)return item.Stage=="rolling_out"?"":item.Awaiting(nowUtc)?"等待确认":"已预告";
        TimeSpan delta=item.AtUtc.Value-nowUtc;
        if(delta<=TimeSpan.Zero)return item.Stage=="rolling_out"?"":"预计时段内";
        // Same rounding as the site. Show one minute until the deadline is reached.
        long mins=Math.Max(1,delta.Ticks/TimeSpan.TicksPerMinute);
        if(mins>=1440)return "还剩 "+(mins/1440)+" 天"+((mins/60)%24==0?"":" "+((mins/60)%24)+" 小时");
        if(mins>=60)return "还剩 "+(mins/60)+" 小时"+(mins%60==0?"":" "+(mins%60)+" 分");
        return "还剩 "+mins+" 分钟";
    }
    static void ResetCard(Graphics g,int y,ResetData data,string status,DateTime nowUtc){
        const int divider=312;
        Fill(g,Color.FromArgb(23,37,51),12,y,Width-24,ResetHeight-8,8);
        Line(g,Rule,divider,y+10,divider,y+67);
        using(var pen=new Pen(Mint,1.4f)){
            g.DrawEllipse(pen,26,y+10,12,12);
            g.DrawLine(pen,32,y+12,32,y+16);
            g.DrawLine(pen,32,y+16,35,y+18);
        }
        Text(g,"AI 哨兵  /  重置预测",45,y+5,126,21,12.5f,Mint,true);
        status=status??"";
        Text(g,status,173,y+5,125,21,11.5f,status.Contains("旧值")||status.Contains("失败")?Gold:Muted,false,StringAlignment.Far);
        ResetRecord next=data==null?null:data.Pending;
        if(next!=null&&!next.Current(nowUtc))next=null;
        string when=Prediction(next,nowUtc);
        if(next==null){
            Text(g,when,26,y+25,272,42,17,Muted,true);
        }else{
            string countdown=Remaining(next,nowUtc);
            string detail=next.Scope;
            if(!String.IsNullOrWhiteSpace(next.Occasion))
                detail=String.IsNullOrWhiteSpace(detail)?next.Occasion:detail+"  ·  "+next.Occasion;
            int top=String.IsNullOrWhiteSpace(detail)?32:25;
            Text(g,when,26,y+top,154,26,when.Length>15?13:16.5f,Ink,true);
            Text(g,countdown,181,y+top,117,26,12.5f,countdown=="等待确认"?Gold:Mint,true,StringAlignment.Far);
            if(!String.IsNullOrWhiteSpace(detail))Text(g,detail,26,y+50,272,21,11.5f,Muted);
        }

        int n=data==null||data.History==null?0:Math.Min(3,data.History.Length);
        Text(g,n==3?"最近 3 次重置":"最近重置",326,y+5,190,21,12.5f,Mint,true);
        Text(g,"北京时间",630,y+5,100,21,11.5f,Muted,false,StringAlignment.Far);
        if(n==0){
            Text(g,"暂无",326,y+25,404,42,17,Muted,true);
            return;
        }
        for(int j=0;j<n;j++){
            ResetRecord r=data.History[j];
            int x=326+138*j;
            if(j>0)Line(g,Rule,x-12,y+29,x-12,y+66);
            string time=Beijing(r.AtUtc.Value,nowUtc);
            Text(g,time,x,y+25,123,26,time.Length>12?14:16.5f,Ink,true,StringAlignment.Near,"Segoe UI");
            string note=String.IsNullOrWhiteSpace(r.Occasion)?r.Scope:r.Occasion;
            Text(g,String.IsNullOrWhiteSpace(note)?"已完成":note,x,y+50,123,21,11.5f,Muted);
        }
    }
}
}
