using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LocalQuota {
// All content is custom-drawn. No browser, links, remote graphics or scripts.
internal static partial class Board {
    internal const int Width=1080, PageSize=10, Step=49, Left=163, Cell=128;
    internal static int Pages(RadarData data){return data==null?1:Math.Max(1,(data.Rows.Length+PageSize-1)/PageSize);}
    static int RowTop(RadarData data){return Pages(data)>1?96:76;}
    internal static int Height(bool radar,bool ip,RadarData data,bool reset,bool week=false){
        return (radar?RowTop(data)+(data==null?2:Math.Min(PageSize,data.Rows.Length))*Step:50)+(ip?96:17)+(reset?ResetHeight:0)+(week?UsageHeight:0);
    }
    internal static readonly Rectangle RefreshBox=new Rectangle(943,9,116,32);
    internal static bool RefreshHit(Point point,Size size,int designHeight){
        if(size.Width<=0||size.Height<=0||point.X<0||point.Y<0)return false;
        return RefreshBox.Contains((int)((long)point.X*Width/size.Width),(int)((long)point.Y*designHeight/size.Height));
    }
    internal static Rectangle Place(Rectangle work,Rectangle anchor,int height,float dpi){
        float zoom=Math.Min(Math.Max(1,dpi/96f),Math.Min((work.Width-14f)/Width,(work.Height-14f)/height));
        int w=Math.Max(1,(int)(Width*zoom)),h=Math.Max(1,(int)(height*zoom));
        int x=Math.Max(work.Left+4,Math.Min(work.Right-w-4,anchor.Left+anchor.Width/2-w/2));
        int y=(anchor.Top+anchor.Height/2>work.Top+work.Height/2)?anchor.Top-h-6:anchor.Bottom+6;
        return new Rectangle(x,Math.Max(work.Top+4,Math.Min(work.Bottom-h-4,y)),w,h);
    }
    static readonly Color Ink=Color.FromArgb(237,245,250), Muted=Color.FromArgb(167,187,200),
        Mint=Color.FromArgb(103,234,199),Base=Color.FromArgb(13,22,32),Rule=Color.FromArgb(46,63,77),
        Low=Color.FromArgb(36,63,94),Blue=Color.FromArgb(24,110,143),Teal=Color.FromArgb(31,166,146),
        Lime=Color.FromArgb(159,218,104),Gold=Color.FromArgb(250,222,103);
    static Color Mix(Color a,Color b,double k){
        k=Math.Min(1,Math.Max(0,k));
        return Color.FromArgb((int)(a.R*(1-k)+b.R*k),(int)(a.G*(1-k)+b.G*k),(int)(a.B*(1-k)+b.B*k));
    }
    internal static Color Heat(double s){
        if(s<90)return Mix(Low,Blue,(s-50)/40);
        if(s<115)return Mix(Blue,Teal,(s-90)/25);
        if(s<136)return Mix(Teal,Lime,(s-115)/21);
        return Mix(Lime,Gold,(s-136)/14);
    }
    static void Fill(Graphics g,Color c,float x,float y,float w,float h,float r){
        if(w<.5f)return;
        using(var brush=new SolidBrush(c))
        using(var path=Themes.Frame(x,y,w,h,Math.Min(w/2,r)))g.FillPath(brush,path);
    }
    static void Line(Graphics g,Color color,float x,float y,float x2,float y2){
        using(var pen=new Pen(color))g.DrawLine(pen,x,y,x2,y2);
    }
    static void Text(Graphics g,string s,float x,float y,float w,float h,float px,Color c,bool bold=false,
                     StringAlignment align=StringAlignment.Near,string family="Microsoft YaHei UI"){
        using(var brush=new SolidBrush(c))
        using(var font=new Font(family,px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var f=new StringFormat(StringFormat.GenericTypographic)){
            f.FormatFlags=StringFormatFlags.NoWrap;
            f.Trimming=StringTrimming.EllipsisCharacter;
            f.LineAlignment=StringAlignment.Center;
            f.Alignment=align;
            g.DrawString(s,font,brush,new RectangleF(x,y,w,h),f);
        }
    }
    static string Number(double number){return number.ToString("0.00",CultureInfo.InvariantCulture);}
    static string Compact(double value){
        if(value>999)return value.ToString("0.#",CultureInfo.InvariantCulture);
        return value.ToString("0.##",CultureInfo.InvariantCulture);
    }
    static void PaintCell(Graphics g,int x,int y,RadarValue v){
        if(v==null){
            Fill(g,Color.FromArgb(20,33,45),x,y,Cell-5,Step-5,5);
            Line(g,Color.FromArgb(75,99,116),x+53,y+22,x+70,y+22);return;
        }
        Color bg=Heat(v.Score), fg=v.Score<104?Color.White:Color.FromArgb(8,29,34);
        Fill(g,bg,x,y,Cell-5,Step-5,5);
        Line(g,Color.FromArgb(55,fg),x+65,y+6,x+65,y+38);
        Text(g,Number(v.Score),x+1,y,63,43,16.7f,fg,true,StringAlignment.Center,"Segoe UI");
        Text(g,v.Cost.HasValue?"$"+Number(v.Cost.Value):"—",x+66,y+3,56,18,12,fg,true,StringAlignment.Center,"Segoe UI");
        Text(g,v.Minutes.HasValue?Compact(v.Minutes.Value)+"m":"—",x+66,y+21,56,18,11.6f,fg,false,StringAlignment.Center,"Segoe UI");
    }
    internal static string DisplayIP(IpData ip,bool mask){
        if(ip==null)return "—";
        if(!mask)return ip.Address;
        return ip.IsIPv6?"IPv6  ·  已隐藏":"•••.•••.•••.•••";
    }
    static void Network(Graphics g,int y,IpData ip,string status,Appearance pref){
        bool mask=pref.MaskIp;
        Fill(g,Color.FromArgb(23,37,51),20,y,1040,78,9);
        Line(g,Rule,489,y+15,489,y+63); Line(g,Rule,720,y+15,720,y+63);
        string place=mask||ip==null||String.IsNullOrEmpty(ip.CountryCode)?"":"  ·  "+IpRegionHistory.Name(ip.CountryCode);
        int dx=pref.ShowIpLamp?17:0;
        if(pref.ShowIpLamp)using(var b=new SolidBrush(Face.IpColor(Face.IpState(pref))))g.FillEllipse(b,37,y+17,9,9);
        Text(g,"IPPure  /  出口 IP"+place,37+dx,y+10,195,22,13,Mint,true);
        if(pref.ShowIpLamp&&!mask&&!String.IsNullOrEmpty(pref.RegionSummary))
            Text(g,pref.RegionSummary,245,y+10,135,22,12,pref.IpAlert?Gold:Muted);
        Text(g,status,360,y+10,108,22,12,Muted,false,StringAlignment.Far);
        string address=DisplayIP(ip,mask);
        Text(g,address,37,y+30,440,37,address.Length>30?16.5f:21,Ink,true,StringAlignment.Near,"Consolas");
        Text(g,"风险分",513,y+10,186,22,13,Muted);
        bool hasRisk=ip!=null&&ip.Risk.HasValue;
        Text(g,hasRisk?Compact(ip.Risk.Value)+" / 100":ip!=null&&ip.IsIPv6?"IPv6 暂不评分":"暂无评分",
              513,y+31,193,34,hasRisk?20:15,Ink,true);
        Text(g,"纯净度（换算）",744,y+10,300,22,13,Muted);
        Color accent=hasRisk?(ip.Purity.Value>=75?Mint:ip.Purity.Value>=45?Gold:Color.FromArgb(255,154,139)):Muted;
        Text(g,hasRisk?Compact(ip.Purity.Value):"—",744,y+31,78,34,21,accent,true);
        Fill(g,Rule,821,y+46,211,7,3);
        if(hasRisk)Fill(g,accent,821,y+46,(float)(211*ip.Purity.Value/100),7,3);
    }
    static void DrawRefresh(Graphics g,RefreshInfo info,bool over,bool down){
        var box=RefreshBox;
        bool enabled=info==null||info.Enabled;
        var bg=enabled?(down?Color.FromArgb(63,189,161):over?Color.FromArgb(139,250,217):Mint):Rule;
        var fg=enabled?Base:Muted;
        Fill(g,bg,box.X,box.Y,box.Width,box.Height,7);
        int cx=box.X+20,cy=box.Y+16;
        using(var pen=new Pen(fg,1.8f)){
            pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;
            g.DrawArc(pen,cx-6,cy-6,12,12,15,304);
            g.DrawLines(pen,new[]{new Point(cx+5,cy-8),new Point(cx+5,cy-3),new Point(cx,cy-3)});
        }
        string word=enabled?"立即刷新":info.Busy?"刷新中":info.Cooldown+" 秒";
        Text(g,word,box.X+32,box.Y,box.Width-40,box.Height,14,fg,true,StringAlignment.Center);
    }
    internal static int UsageY(int height,Appearance p){
        return height-(p.Ip?91:12)-(p.Reset?ResetHeight:0)-UsageHeight;
    }
    internal static void Draw(Graphics g,Size size,Appearance options,RadarData data,string stamp,IpData ip,string ipStamp,
                              string activity,bool active,int page,RefreshInfo info=null,bool over=false,bool down=false,
                              ResetData reset=null,string resetStatus="",DateTime? nowUtc=null,Point? cell=null){
        int h=Height(options.Radar,options.Ip,data,options.Reset,options.Week);
        var old=g.Save();
        try{
            g.Clear(Base);
            g.ScaleTransform(size.Width/(float)Width,size.Height/(float)h);
            g.SmoothingMode=SmoothingMode.AntiAlias; g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
            using(var border=new Pen(Rule,2))
            using(var outline=Themes.Frame(1,1,Width-2,h-2,13))g.DrawPath(border,outline);
            int top=RowTop(data);
            for(int i=0;i<4;i++)Fill(g,i==3?Mint:Color.FromArgb(80+45*i,Mint),21+i*6,30-i*5,4,7+i*5,2);
            Text(g,options.Radar?"CodexRadar   模型测评":options.Week?"刻度   用量概览":"刻度   网络概览",57,7,225,35,20,Ink,true);
            if(options.Radar){
                string when=data!=null&&data.AsOfUtc.HasValue?data.AsOfUtc.Value.ToLocalTime().ToString("MM/dd HH:mm")+"    ·    ":"";
                Line(g,Rule,293,16,293,34);
                Text(g,when+stamp,310,9,270,32,12.5f,Muted);
            }
            if(options.Dot){
                if(active&&options.Bright)using(var glow=new SolidBrush(Color.FromArgb(68,Mint)))g.FillEllipse(glow,596,17,16,16);
                using(var b=new SolidBrush(!active?Muted:options.Bright?Mint:Color.FromArgb(24,103,85)))g.FillEllipse(b,599,20,10,10);
                Text(g,activity,615,9,100,32,13,active?Mint:Muted,true);
            }
            string status=info==null?"":info.Quota;
            Text(g,status,720,9,205,32,13,info!=null&&info.Error?Gold:Ink,false,StringAlignment.Far);
            DrawRefresh(g,info,over,down);
            if(options.Radar){
                if(Pages(data)>1){
                    Text(g,"第 "+(page+1)+" / "+Pages(data)+" 页",811,44,113,23,13,Mint,false,StringAlignment.Far);
                    Text(g,"上一页      下一页",937,44,123,23,13,Mint,true,StringAlignment.Far);
                }
                Text(g,"模型  /  均分",22,top-29,141,26,12.6f,Muted,true);
                for(int j=0;j<RadarData.Efforts.Length;j++)
                    Text(g,RadarData.Efforts[j],Left+Cell*j,top-29,Cell-5,26,12,Muted,true,StringAlignment.Center,"Segoe UI");
                if(data==null){
                    Fill(g,Color.FromArgb(20,33,45),20,top,1040,90,7);
                    Text(g,"暂未获取测评数据    ·    "+stamp,20,top,1040,90,16,Muted,false,StringAlignment.Center);
                }else{
                    for(int i=0;i<PageSize && i+page*PageSize<data.Rows.Length;i++){
                        var row=data.Rows[i+page*PageSize]; int y=top+i*Step;
                        Text(g,row.Name,22,y,137,24,15,Ink,true,StringAlignment.Near,"Segoe UI");
                        Text(g,row.Average.HasValue?Number(row.Average.Value):"—",22,y+21,136,21,14,Mint,true,StringAlignment.Near,"Segoe UI");
                        for(int j=0;j<7;j++)PaintCell(g,Left+j*Cell,y,row.Cells[j]);
                        Line(g,Rule,22,y+46,150,y+46);
                    }
                }
            }
            if(options.Week)UsageCard(g,UsageY(h,options),options.WeekData,options.WeekStatus,cell??new Point(-1,-1),(nowUtc??DateTime.UtcNow).ToLocalTime());
            if(options.Reset)ResetCard(g,h-(options.Ip?91:12)-ResetHeight,reset,resetStatus,nowUtc??DateTime.UtcNow);
            if(options.Ip)Network(g,h-91,ip,ipStamp,options);
        }finally{g.Restore(old);}
    }
}
internal sealed class HoverPanel : Form {
    readonly Appearance pref;
    readonly MonitorFeeds feeds;
    readonly ActivityMeter activity;
    int page;
    readonly Action refresh;
    readonly Func<RefreshInfo> readStatus;
    bool hot,pressed;
    Point cell=new Point(-1,-1);
    internal HoverPanel(Appearance p,MonitorFeeds data,ActivityMeter meter,Action refresh=null,Func<RefreshInfo> info=null){
        this.refresh=refresh;readStatus=info;
        pref=p;feeds=data;activity=meter;
        Text="刻度 · 悬停详情";ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        TopMost=true;DoubleBuffered=true;BackColor=Color.FromArgb(13,22,32);
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{
        get{var cp=base.CreateParams;cp.ExStyle|=0x08000080;return cp;}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        base.WndProc(ref m);
    }
    internal void Reposition(Rectangle anchor,float dpi){
        int height=Board.Height(pref.Radar,pref.Ip,feeds.Radar.Data,pref.Reset,pref.Week);
        var frame=Board.Place(Screen.FromRectangle(anchor).WorkingArea,anchor,height,dpi);
        if(frame!=Bounds){
            Bounds=frame;
            var old=Region;
            using(var shape=Themes.Frame(0,0,Width,Height,13*Width/(float)Board.Width))Region=new Region(shape);
            if(old!=null)old.Dispose();
        }
        if(!Visible){page=0;Show();}
    }
    void Turn(int direction){
        int last=Board.Pages(feeds.Radar.Data)-1;
        page=Math.Max(0,Math.Min(last,page+direction));Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e){Turn(e.Delta>0?-1:1);}
    int DesignHeight {get{return Board.Height(pref.Radar,pref.Ip,feeds.Radar.Data,pref.Reset,pref.Week);}}
    bool Hit(Point pt){return Board.RefreshHit(pt,ClientSize,DesignHeight);}
    bool Ready(){return refresh!=null && (readStatus==null||readStatus().Enabled);}
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(pref.Week&&ClientSize.Width>0&&ClientSize.Height>0){
            int h=DesignHeight;
            var point=new Point(e.X*Board.Width/ClientSize.Width,e.Y*h/ClientSize.Height);
            var selected=Board.UsageHit(point,Board.UsageY(h,pref));
            if(selected!=cell){cell=selected;Invalidate();}
        }
        bool hit=Hit(e.Location);
        if(hot!=hit){hot=hit;Invalidate();}
        Cursor=hit&&Ready()?Cursors.Hand:Cursors.Default;
    }
    protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);cell=new Point(-1,-1);hot=false;pressed=false;Cursor=Cursors.Default;Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        pressed=e.Button==MouseButtons.Left&&Hit(e.Location)&&Ready();
        if(pressed)Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        bool armed=pressed;pressed=false;
        if(armed)Invalidate();
        if(e.Button!=MouseButtons.Left||ClientSize.Width<=0||ClientSize.Height<=0)return;
        if(Hit(e.Location)){
            if(armed&&Ready()){refresh();Cursor=Cursors.Default;Invalidate();}
            return;
        }
        float x=e.X*Board.Width/(float)ClientSize.Width,y=e.Y*DesignHeight/(float)ClientSize.Height;
        if(!armed&&Board.Pages(feeds.Radar.Data)>1&&y>=42&&y<69&&x>935)Turn(x<1007?-1:1);
    }
    protected override void OnPaint(PaintEventArgs e){
        page=Math.Min(page,Board.Pages(feeds.Radar.Data)-1);
        var now=DateTime.UtcNow;
        bool active=activity.Active(now);
        string state=active?"用量增加":activity.Available(now)?(activity.Comparable?"用量未增加":"等待对比"):"等待采样";
        RefreshInfo info=readStatus==null?null:readStatus();
        if(hot)Cursor=info!=null&&info.Enabled?Cursors.Hand:Cursors.Default;
        Board.Draw(e.Graphics,ClientSize,pref,feeds.Radar.Data,feeds.Radar.Status(),feeds.Ip.Data,feeds.Ip.Status(),state,active,page,info,hot,pressed,
            feeds.Reset.Data,feeds.Reset.Status(true),now,cell);
    }
}
// A short-lived timer is armed by WM_MOUSEMOVE. There is no global mouse hook or idle cursor polling.
internal sealed class HoverController : IDisposable {
    readonly Appearance pref;
    readonly ActivityMeter activity;
    readonly MonitorFeeds feeds;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Timer check=new Timer{Interval=65};
    HoverPanel panel;
    IntPtr target;
    long enter,leave=-1,lastMinute=-1;
    Rectangle tray;
    float trayDpi;
    readonly Action refresh;
    readonly Func<RefreshInfo> readStatus;
    internal HoverController(Appearance p,MonitorFeeds data,ActivityMeter meter,Action refresh=null,Func<RefreshInfo> info=null){
        this.refresh=refresh;readStatus=info;
        pref=p;feeds=data;activity=meter;
        check.Tick+=delegate{try{Tick();}catch{Close();}};
    }
    internal void Arm(IntPtr hwnd){
        if(!pref.Radar&&!pref.Ip&&!pref.Reset&&!pref.Week)return;
        if(check.Enabled && target==hwnd)return;
        if(hwnd==IntPtr.Zero){
            var c=Cursor.Position;
            trayDpi=Math.Max(96,Shell.GetDpiForWindow(Shell.Taskbar()));
            int r=(int)(16*trayDpi/96);
            tray=new Rectangle(c.X-r,c.Y-r,2*r,2*r);
        }
        target=hwnd;enter=clock.ElapsedMilliseconds;leave=-1;check.Start();
    }
    void Tick(){
        var point=Cursor.Position;
        CheckPointer(clock.ElapsedMilliseconds,point,Shell.WindowFromPoint(new Shell.Pt{X=point.X,Y=point.Y}));
    }
    internal void CheckPointer(long time,Point point,IntPtr at){
        Rectangle anchor=tray;
        float dpi=trayDpi;
        if(target!=IntPtr.Zero){
            if(!Shell.IsWindowVisible(target)){Close();return;}
            var box=Shell.Box(target);
            anchor=new Rectangle(box.L,box.T,box.W,box.H);
            dpi=Math.Max(96,Shell.GetDpiForWindow(target));
        }
        bool inside=anchor.Contains(point)&&(target==IntPtr.Zero||at==target);
        bool open=panel!=null && panel.Visible;
        if(!inside&&!(open&&panel.Bounds.Contains(point)&&at==panel.Handle)){
            if(leave<0)leave=time;
            if(!open || time-leave>=320)Close();
            return;
        }
        leave=-1;
        if(!open&&time-enter<300)return;
        if(panel==null||panel.IsDisposed)panel=new HoverPanel(pref,feeds,activity,refresh,readStatus);
        panel.Reposition(anchor,dpi);
        // Advance the countdown while visible, without a web request or an extra timer.
        if(pref.Reset&&feeds.Reset.Data!=null&&feeds.Reset.Data.Pending!=null){
            long minute=DateTime.UtcNow.Ticks/TimeSpan.TicksPerMinute;
            if(lastMinute!=minute){lastMinute=minute;panel.Invalidate();}
        }
    }
    internal void Pulse(){
        if(panel==null||!panel.Visible)return;
        float sx=panel.ClientSize.Width/(float)Board.Width;
        float sy=panel.ClientSize.Height/(float)Board.Height(pref.Radar,pref.Ip,feeds.Radar.Data,pref.Reset,pref.Week);
        if(pref.Consuming)panel.Invalidate(Rectangle.Ceiling(new RectangleF(590*sx,12*sy,30*sx,26*sy)));
        if(pref.IpAlert)panel.Invalidate(Rectangle.Ceiling(new RectangleF(30*sx,panel.ClientSize.Height-80*sy,23*sx,20*sy)));
    }
    internal void Update(){if(panel!=null && panel.Visible)panel.Invalidate();}
    internal void Close(){
        check.Stop();target=IntPtr.Zero;
        if(panel!=null){var gone=panel;panel=null;gone.Dispose();}
    }
    public void Dispose(){Close();check.Dispose();}
}
}
