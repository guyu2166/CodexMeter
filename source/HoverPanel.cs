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
    // Reflow at the compact size, keeping fonts and icons proportional on both axes.
    internal const int Width=756, PageSize=10, Left=114, Cell=90;
    internal static int Pages(RadarData data){return data==null?1:Math.Max(1,(data.Rows.Length+PageSize-1)/PageSize);}
    static int RowTop(RadarData data){return Pages(data)>1?82:65;}
    static int RowY(int row){return (row*4165+50)/100;}
    internal static int FullHeight(bool radar,bool ip,RadarData data,bool reset,bool week=false){
        int count=data==null?2:Math.Min(PageSize,data.Rows.Length);
        return (radar?(Pages(data)>1?96:76)+count*49:50)+(ip?96:17)+(reset?100:0)+(week?232:0);
    }
    internal static int Height(bool radar,bool ip,RadarData data,bool reset,bool week=false){
        return (FullHeight(radar,ip,data,reset,week)*85+50)/100;
    }
    internal static readonly Rectangle RefreshBox=new Rectangle(644,7,100,29);
    internal static readonly Rectangle PageBox=new Rectangle(635,37,109,20);
    internal static bool RefreshHit(Point point,Size size,int designHeight){
        if(size.Width<=0||size.Height<=0||point.X<0||point.Y<0)return false;
        return RefreshBox.Contains((int)((long)point.X*Width/size.Width),(int)((long)point.Y*designHeight/size.Height));
    }
    internal static Rectangle Place(Rectangle work,Rectangle anchor,int height,float dpi,int fullHeight=0){
        // Use the previous on-screen footprint as the baseline even when a short screen capped its zoom.
        if(fullHeight<=0)fullHeight=(int)Math.Round(height/.85);
        float zoom=Math.Min(Math.Max(1,dpi/96f),Math.Min((work.Width-14f)/1080f,(work.Height-14f)/fullHeight));
        int w=Math.Max(1,((int)(1080*zoom)*70+50)/100);
        int h=Math.Max(1,((int)(fullHeight*zoom)*85+50)/100);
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
            Fill(g,Color.FromArgb(20,33,45),x,y,86,37,5);
            Line(g,Color.FromArgb(75,99,116),x+36,y+18,x+50,y+18);return;
        }
        Color bg=Heat(v.Score), fg=v.Score<104?Color.White:Color.FromArgb(8,29,34);
        Fill(g,bg,x,y,86,37,5);
        Line(g,Color.FromArgb(55,fg),x+46,y+5,x+46,y+32);
        Text(g,Number(v.Score),x,y,46,37,13.1f,fg,true,StringAlignment.Center,"Segoe UI");
        string cost=v.Cost.HasValue?"$"+Number(v.Cost.Value):"—";
        string time=v.Minutes.HasValue?Compact(v.Minutes.Value)+"m":"—";
        Text(g,cost,x+47,y+1,39,17,cost.Length>6?9:10.6f,fg,true,StringAlignment.Center,"Segoe UI");
        Text(g,time,x+47,y+18,39,17,time.Length>6?9.4f:10.5f,fg,false,StringAlignment.Center,"Segoe UI");
    }
    internal static string DisplayIP(IpData ip,bool mask){
        if(ip==null)return "—";
        if(!mask)return ip.Address;
        return ip.IsIPv6?"IPv6  ·  已隐藏":"•••.•••.•••.•••";
    }
    internal static Color PurityColor(double? value){
        if(!value.HasValue)return Muted;
        return value.Value>=90?Color.FromArgb(86,226,144):
               value.Value>=60?Gold:Color.FromArgb(255,101,109);
    }
    static void Network(Graphics g,int y,IpData ip,string status,Appearance pref){
        bool mask=pref.MaskIp;
        Fill(g,Color.FromArgb(23,37,51),12,y,732,66,8);
        Line(g,Rule,372,y+12,372,y+54); Line(g,Rule,514,y+12,514,y+54);
        string place=mask||ip==null||String.IsNullOrEmpty(ip.CountryCode)?"":" · "+IpRegionHistory.Name(ip.CountryCode);
        int dx=pref.ShowIpLamp?14:0;
        if(pref.ShowIpLamp)using(var b=new SolidBrush(Face.IpColor(Face.IpState(pref))))g.FillEllipse(b,25,y+14,8,8);
        Text(g,"IPPure / 出口 IP"+place,24+dx,y+6,150,22,12,Mint,true);
        if(pref.ShowIpLamp&&!mask&&!String.IsNullOrEmpty(pref.RegionSummary))
            Text(g,pref.RegionSummary,188,y+6,111,22,11,pref.IpAlert?Gold:Muted);
        Text(g,status,300,y+6,60,22,status.Length>7?10:11,Muted,false,StringAlignment.Far);
        string address=DisplayIP(ip,mask);
        Text(g,address,24,y+26,336,33,address.Length>30?14f:18.5f,Ink,true,StringAlignment.Near,"Consolas");
        Text(g,"风险分",388,y+6,116,22,12,Muted);
        bool hasRisk=ip!=null&&ip.Risk.HasValue;
        Text(g,hasRisk?Compact(ip.Risk.Value)+" / 100":ip!=null&&ip.IsIPv6?"IPv6 暂不评分":"暂无评分",
              388,y+26,115,33,hasRisk?17:13,Ink,true);
        Text(g,"纯净度（换算）",531,y+6,193,22,12,Muted);
        Color accent=PurityColor(ip==null?null:ip.Purity);
        Text(g,hasRisk?Compact(ip.Purity.Value):"—",531,y+26,58,33,18,accent,true);
        Fill(g,Rule,589,y+40,136,6,3);
        if(hasRisk)Fill(g,accent,589,y+40,(float)(136*ip.Purity.Value/100),6,3);
    }
    static void DrawRefresh(Graphics g,RefreshInfo info,bool over,bool down){
        var box=RefreshBox;
        bool enabled=info==null||info.Enabled;
        var bg=enabled?(down?Color.FromArgb(63,189,161):over?Color.FromArgb(139,250,217):Mint):Rule;
        var fg=enabled?Base:Muted;
        Fill(g,bg,box.X,box.Y,box.Width,box.Height,7);
        int cx=box.X+16,cy=box.Y+14;
        using(var pen=new Pen(fg,1.8f)){
            pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;
            g.DrawArc(pen,cx-6,cy-6,12,12,15,304);
            g.DrawLines(pen,new[]{new Point(cx+5,cy-8),new Point(cx+5,cy-3),new Point(cx,cy-3)});
        }
        string word=enabled?"立即刷新":info.Busy?"刷新中":info.Cooldown+" 秒";
        Text(g,word,box.X+25,box.Y,box.Width-30,box.Height,13,fg,true,StringAlignment.Center);
    }
    internal static int UsageY(int height,Appearance p){
        return height-(p.Ip?77:10)-(p.Reset?ResetHeight:0)-UsageHeight;
    }
    internal static void Draw(Graphics g,Size size,Appearance options,RadarData data,string stamp,IpData ip,string ipStamp,
                              bool active,int page,RefreshInfo info=null,bool over=false,bool down=false,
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
            for(int i=0;i<4;i++)Fill(g,i==3?Mint:Color.FromArgb(80+45*i,Mint),14+i*5,25-i*4,3.5f,6+i*4,1.6f);
            Text(g,options.Radar?"CodexRadar   模型测评":options.Week?"刻度   用量概览":options.Ip?"刻度   网络概览":"刻度   重置概览",42,4,195,34,17,Ink,true);
            if(options.Radar){
                Line(g,Rule,240,14,240,29);
                Text(g,stamp,252,6,124,31,12,stamp.Contains("旧值")?Gold:Muted);
            }
            if(options.Dot&&active){
                if(options.Bright)using(var glow=new SolidBrush(Color.FromArgb(68,Mint)))g.FillEllipse(glow,379,14,15,15);
                using(var b=new SolidBrush(options.Bright?Mint:Color.FromArgb(24,103,85)))g.FillEllipse(b,382,17,9,9);
                Text(g,"用量增加",397,6,68,31,12,Mint,true);
            }
            string status=info==null?"":info.Quota;
            Text(g,status,457,6,173,31,status.Length>16?11:12,info!=null&&info.Error?Gold:Ink,false,StringAlignment.Far);
            DrawRefresh(g,info,over,down);
            if(options.Radar){
                if(Pages(data)>1){
                    Text(g,"第 "+(page+1)+" / "+Pages(data)+" 页",537,37,90,20,11,Mint,false,StringAlignment.Far);
                    Text(g,"上一页",PageBox.X,PageBox.Y,54,20,11.5f,Mint,true,StringAlignment.Center);
                    Text(g,"下一页",PageBox.X+54,PageBox.Y,55,20,11.5f,Mint,true,StringAlignment.Center);
                }
                Text(g,"模型 / 均分",14,top-24,99,22,11.5f,Muted,true);
                for(int j=0;j<RadarData.Efforts.Length;j++)
                    Text(g,RadarData.Efforts[j],Left+Cell*j,top-24,86,22,11,Muted,true,StringAlignment.Center,"Segoe UI");
                if(data==null){
                    Fill(g,Color.FromArgb(20,33,45),12,top,732,75,7);
                    Text(g,"暂未获取测评数据",12,top,732,75,14,Muted,false,StringAlignment.Center);
                }else{
                    for(int i=0;i<PageSize && i+page*PageSize<data.Rows.Length;i++){
                        var row=data.Rows[i+page*PageSize]; int y=top+RowY(i);
                        Text(g,row.Name,14,y,98,20,12.5f,Ink,true,StringAlignment.Near,"Segoe UI");
                        Text(g,row.Average.HasValue?Number(row.Average.Value):"—",14,y+18,98,19,12,Mint,true,StringAlignment.Near,"Segoe UI");
                        for(int j=0;j<7;j++)PaintCell(g,Left+j*Cell,y,row.Cells[j]);
                        Line(g,Rule,14,y+39,104,y+39);
                    }
                }
            }
            if(options.Week)UsageCard(g,UsageY(h,options),options.WeekData,options.WeekStatus,cell??new Point(-1,-1),(nowUtc??DateTime.UtcNow).ToLocalTime());
            if(options.Reset)ResetCard(g,h-(options.Ip?77:10)-ResetHeight,reset,resetStatus,nowUtc??DateTime.UtcNow);
            if(options.Ip)Network(g,h-77,ip,ipStamp,options);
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
        var frame=Board.Place(Screen.FromRectangle(anchor).WorkingArea,anchor,height,dpi,
            Board.FullHeight(pref.Radar,pref.Ip,feeds.Radar.Data,pref.Reset,pref.Week));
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
        if(!armed&&pref.Radar&&Board.Pages(feeds.Radar.Data)>1&&Board.PageBox.Contains((int)x,(int)y))Turn(x<Board.PageBox.X+54?-1:1);
    }
    protected override void OnPaint(PaintEventArgs e){
        page=Math.Min(page,Board.Pages(feeds.Radar.Data)-1);
        var now=DateTime.UtcNow;
        bool active=activity.Active(now);
        RefreshInfo info=readStatus==null?null:readStatus();
        if(hot)Cursor=info!=null&&info.Enabled?Cursors.Hand:Cursors.Default;
        Board.Draw(e.Graphics,ClientSize,pref,feeds.Radar.Data,feeds.Radar.Status(now),feeds.Ip.Data,feeds.Ip.Status(now),active,page,info,hot,pressed,
            feeds.Reset.Data,feeds.Reset.Status(now),now,cell);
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
    long enter,leave=-1,lastSecond=-1;
    string lastLabels;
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
        // Refresh minute labels even when there is no forecast. No requests are triggered.
        long second=DateTime.UtcNow.Ticks/TimeSpan.TicksPerSecond;
        if(lastSecond!=second){
            lastSecond=second;
            var now=DateTime.UtcNow;
            string labels=feeds.Radar.Status(now)+"|"+feeds.Ip.Status(now)+"|"+feeds.Reset.Status(now);
            if(readStatus!=null)labels+="|"+readStatus().Quota;
            if(pref.Reset&&feeds.Reset.Data!=null){
                var next=feeds.Reset.Data.Pending;
                labels+="|"+Board.Prediction(next,now)+"|"+Board.Remaining(next,now);
            }
            if(lastLabels!=labels){lastLabels=labels;panel.Invalidate();}
        }
    }
    internal void Pulse(){
        if(panel==null||!panel.Visible)return;
        float sx=panel.ClientSize.Width/(float)Board.Width;
        float sy=panel.ClientSize.Height/(float)Board.Height(pref.Radar,pref.Ip,feeds.Radar.Data,pref.Reset,pref.Week);
        if(pref.Consuming)panel.Invalidate(Rectangle.Ceiling(new RectangleF(375*sx,10*sy,22*sx,23*sy)));
        if(pref.IpAlert)panel.Invalidate(Rectangle.Ceiling(new RectangleF(21*sx,panel.ClientSize.Height-67*sy,16*sx,16*sy)));
    }
    internal void Update(){if(panel!=null && panel.Visible)panel.Invalidate();}
    internal void Close(){
        check.Stop();target=IntPtr.Zero;
        if(panel!=null){var gone=panel;panel=null;gone.Dispose();}
    }
    public void Dispose(){Close();check.Dispose();}
}
}
