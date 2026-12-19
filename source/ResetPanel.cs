using System;
using System.Drawing;
using System.Globalization;

namespace LocalQuota {
internal static partial class Board {
    internal const int ResetHeight=100;

    // AI Reset Alert's Chinese page uses UTC+8. Account windows still use local time.
    internal static string Beijing(DateTime utc,DateTime nowUtc){
        DateTime local=utc.AddHours(8);
        return local.ToString(local.Year==nowUtc.AddHours(8).Year?"MM/dd HH:mm":"yyyy/MM/dd HH:mm",
            CultureInfo.InvariantCulture);
    }
    internal static string Prediction(ResetRecord item,DateTime nowUtc){
        if(item==null||!item.Current(nowUtc))return "暂无新预告";
        if(!item.AtUtc.HasValue)return item.Stage=="rolling_out"?"正在陆续重置":"时间待公布";
        string suffix=item.Bound=="before"?" 前":item.Bound=="around"?" 左右":item.Bound=="after"?" 后":"";
        return Beijing(item.AtUtc.Value,nowUtc)+suffix;
    }
    internal static string Remaining(ResetRecord item,DateTime nowUtc){
        if(item==null||!item.Current(nowUtc))return "";
        if(item.Awaiting(nowUtc))return "等待确认";
        if(!item.AtUtc.HasValue)return item.Stage=="rolling_out"?"等待确认":"已预告";
        TimeSpan delta=item.AtUtc.Value-nowUtc;
        if(delta<=TimeSpan.Zero)return item.Bound=="around"?"预计时段内":"等待确认";
        // Same rounding as the site. Show one minute until the deadline is reached.
        long mins=Math.Max(1,delta.Ticks/TimeSpan.TicksPerMinute);
        if(mins>=1440)return "还剩 "+(mins/1440)+" 天"+((mins/60)%24==0?"":" "+((mins/60)%24)+" 小时");
        if(mins>=60)return "还剩 "+(mins/60)+" 小时"+(mins%60==0?"":" "+(mins%60)+" 分");
        return "还剩 "+mins+" 分钟";
    }
    static void ResetCard(Graphics g,int y,ResetData data,string status,DateTime nowUtc){
        const int divider=452;
        Fill(g,Color.FromArgb(23,37,51),20,y,1040,90,9);
        Line(g,Rule,divider,y+13,divider,y+77);
        using(var pen=new Pen(Mint,1.5f)){
            g.DrawEllipse(pen,38,y+13,14,14);
            g.DrawLine(pen,45,y+16,45,y+20);
            g.DrawLine(pen,45,y+20,49,y+22);
        }
        Text(g,"AI 哨兵   /   Codex 重置预测",60,y+8,209,23,13,Mint,true);
        Text(g,status,260,y+8,174,23,12,status.Contains("旧值")||status.Contains("失败")?Gold:Muted,false,StringAlignment.Far);
        ResetRecord next=data==null?null:data.Pending;
        if(next!=null&&!next.Current(nowUtc))next=null;
        string when=data==null?"暂无重置数据":Prediction(next,nowUtc);
        string countdown=Remaining(next,nowUtc);
        string detail=next==null?"":next.Scope;
        if(next!=null&&!String.IsNullOrWhiteSpace(next.Occasion))
            detail=String.IsNullOrWhiteSpace(detail)?next.Occasion:detail+"   ·   "+next.Occasion;
        if(String.IsNullOrWhiteSpace(detail))detail="以账号实际额度为准";
        Text(g,when,37,y+29,245,33,when.Length>15?18:20,data==null?Muted:Ink,true);
        Text(g,countdown,277,y+31,157,29,14,countdown=="等待确认"?Gold:Mint,true,StringAlignment.Far);
        Text(g,detail,37,y+60,398,23,12.5f,Muted);

        int n=data==null||data.History==null?0:Math.Min(3,data.History.Length);
        Text(g,n==3?"最近 3 次额度重置":"最近额度重置",474,y+8,315,23,13,Mint,true);
        Text(g,"北京时间",877,y+8,161,23,12,Muted,false,StringAlignment.Far);
        if(n==0){
            Text(g,data==null?"—":"暂无已完成记录",474,y+30,560,45,16,Muted);
            return;
        }
        for(int j=0;j<n;j++){
            ResetRecord r=data.History[j];
            int x=474+196*j;
            if(j>0)Line(g,Rule,x-15,y+36,x-15,y+76);
            string time=Beijing(r.AtUtc.Value,nowUtc);
            Text(g,time,x,y+29,176,33,time.Length>12?16:19,Ink,true,StringAlignment.Near,"Segoe UI");
            string note=String.IsNullOrWhiteSpace(r.Occasion)?r.Scope:r.Occasion;
            Text(g,String.IsNullOrWhiteSpace(note)?"已完成":note,x,y+60,174,23,12.5f,Muted);
        }
    }
}
}
