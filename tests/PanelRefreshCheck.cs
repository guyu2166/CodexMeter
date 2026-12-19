using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using LocalQuota;
using Pref=LocalQuota.Appearance;

// Offline. The form is never shown. Mouse events are confined to this test instance.
internal static class PanelRefreshCheck {
    static int checks;
    static void Check(bool ok,string name){
        if(!ok)throw new InvalidOperationException(name);
        ++checks;
    }

    static Point Center(Size size,int height){
        Rectangle b=Board.RefreshBox;
        return new Point((int)Math.Round((b.Left+b.Width*.5)*size.Width/Board.Width),
                         (int)Math.Round((b.Top+b.Height*.5)*size.Height/height));
    }

    static void CompactLayout(){
        foreach(bool radar in new[]{false,true})foreach(bool ip in new[]{false,true})
        foreach(bool reset in new[]{false,true})foreach(bool week in new[]{false,true})
        foreach(int rows in new[]{0,1,2,7,9,10,11}){
            if(!radar&&!ip&&!reset&&!week)continue;
            RadarData table=rows==0?null:new RadarData{Rows=new RadarRow[rows]};
            int full=(radar?(rows>10?96:76)+(rows==0?2:Math.Min(rows,10))*49:50)
                         +(ip?96:17)+(reset?100:0)+(week?232:0);
            var pref=new Pref{Week=week,Ip=ip,Reset=reset,Radar=radar};
            int h=Board.Height(radar,ip,table,reset,week);
            Check(Board.FullHeight(radar,ip,table,reset,week)==full,"baseline");
            Check(Board.Width==756&&Math.Abs(h-.85*full)<=.51,"native size");
            foreach(var area in new[]{new Rectangle(0,0,1920,1040),new Rectangle(-1366,0,1366,720),new Rectangle(0,0,2560,1400)})
            foreach(int dpi in new[]{96,120,144,192}){
                float z=Math.Min(dpi/96f,Math.Min((area.Width-14f)/1080,(area.Height-14f)/full));
                var result=Board.Place(area,new Rectangle(area.Right-260,area.Bottom,235,36),h,dpi,full);
                Check(area.Contains(result),"contained on screen");
                Check(Math.Abs(result.Width-.70*(int)(1080*z))<=.51,"actual width");
                Check(Math.Abs(result.Height-.85*(int)(full*z))<=.51,"actual height");
                Check(Board.RefreshHit(Center(result.Size,h),result.Size,h),"working refresh at compact size");
                if(week){
                    int y=Board.UsageY(h,pref);
                    Point pixel=new Point((100+7)*result.Width/Board.Width,(y+51+7)*result.Height/h);
                    var point=new Point(pixel.X*Board.Width/result.Width,pixel.Y*h/result.Height);
                    Check(Board.UsageHit(point,y)==new Point(0,0),"working heatmap at compact size");
                }
            }
        }
    }

    static void Geometry(){
        Rectangle b=Board.RefreshBox;
        int h=Board.Height(true,true,null,true);
        Size normal=new Size(Board.Width,h);
        Check(b.Width>0&&b.Height>0&&b.Top>=0&&b.Left>Board.Width*3/4&&b.Right<=Board.Width,
              "button in upper right");
        Check(!b.IntersectsWith(Board.PageBox),"no overlap with page controls");
        Check(Board.RefreshHit(b.Location,normal,h),"left and top included");
        Check(Board.RefreshHit(new Point(b.Right-1,b.Bottom-1),normal,h),"last interior pixel");
        Check(!Board.RefreshHit(new Point(b.Right,b.Top),normal,h),"right edge excluded");
        Check(!Board.RefreshHit(new Point(b.Left,b.Bottom),normal,h),"bottom edge excluded");
        Check(!Board.RefreshHit(new Point(-1,-1),normal,h),"negative position");
        Check(!Board.RefreshHit(new Point(Board.PageBox.Right-12,Board.PageBox.Top+9),normal,h),"next page not refresh");

        var samples=new[]{null,new RadarData{Rows=new RadarRow[9]},new RadarData{Rows=new RadarRow[12]}};
        foreach(var table in samples)foreach(bool radar in new[]{true,false})foreach(bool ip in new[]{true,false})foreach(bool reset in new[]{false,true}){
            if(!radar&&!ip&&!reset)continue;
            h=Board.Height(radar,ip,table,reset);
            foreach(int dpi in new[]{72,96,120,144,168,192}){
                var s=new Size(Board.Width*dpi/96,h*dpi/96);
                Point c=Center(s,h);
                Check(Board.RefreshHit(c,s,h),"scaled center");
                Check(!Board.RefreshHit(new Point((b.Left-4)*s.Width/Board.Width,c.Y),s,h),"scaled left miss");
                Check(!Board.RefreshHit(new Point((b.Right+4)*s.Width/Board.Width,c.Y),s,h),"scaled right miss");
                Check(!Board.RefreshHit(new Point(c.X,(b.Top-4)*s.Height/h),s,h),"scaled upper miss");
                Check(!Board.RefreshHit(new Point(c.X,(b.Bottom+4)*s.Height/h),s,h),"scaled lower miss");
            }
            // During a live data transition the panel can temporarily have its old height.
            var resized=new Size(Board.Width,h*2);
            Check(Board.RefreshHit(Center(resized,h),resized,h),"height scaled independently");
        }
    }

    static void Mouse(HoverPanel panel,bool down,Point at,MouseButtons button){
        var method=typeof(HoverPanel).GetMethod(down?"OnMouseDown":"OnMouseUp",
            BindingFlags.Instance|BindingFlags.NonPublic);
        method.Invoke(panel,new object[]{new MouseEventArgs(button,1,at.X,at.Y,0)});
    }
    static void Click(HoverPanel panel,Point start,Point end,MouseButtons button=MouseButtons.Left){
        Mouse(panel,true,start,button);
        Mouse(panel,false,end,button);
    }

    static void Gestures(bool radar,bool ip,int dpi,bool reset=true){
        int calls=0;
        var settings=new Pref{Radar=radar,Ip=ip,Reset=reset};
        var feeds=new MonitorFeeds(
            delegate{throw new InvalidOperationException("Unexpected radar request");},
            delegate{throw new InvalidOperationException("Unexpected IP request");});
        var state=new RefreshInfo{Quota="模拟额度",Busy=false,Cooldown=0};
        using(var panel=new HoverPanel(settings,feeds,new ActivityMeter(),delegate{calls++;},delegate{return state;})){
            int h=Board.Height(radar,ip,null,reset);
            panel.ClientSize=new Size(Board.Width*dpi/96,h*dpi/96);
            Point button=Center(panel.ClientSize,h),other=new Point(panel.ClientSize.Width/2,button.Y);
            Mouse(panel,false,button,MouseButtons.Left);
            Click(panel,button,button,MouseButtons.Right);
            Click(panel,other,button);
            Click(panel,button,other);
            Mouse(panel,false,button,MouseButtons.Left);
            Check(calls==0,"unpaired, right and drag gestures ignored");

            Mouse(panel,true,button,MouseButtons.Left);
            Check(calls==0,"no refresh until release");
            Mouse(panel,false,button,MouseButtons.Left);
            Mouse(panel,false,button,MouseButtons.Left);
            Check(calls==1,"one refresh for one left click");

            state.Busy=true;
            Click(panel,button,button);
            Check(calls==1,"busy blocks click");
            state.Busy=false;
            state.Cooldown=1;
            Click(panel,button,button);
            Check(calls==1,"last cooldown second blocks click");

            state.Cooldown=0;
            Mouse(panel,true,button,MouseButtons.Left);
            state.Busy=true;
            Mouse(panel,false,button,MouseButtons.Left);
            Check(calls==1,"request started while held");
            state.Busy=false;
            state.Error=true;
            Click(panel,button,button);
            Check(calls==2,"retry after quota failure");
            Check(!panel.Visible,"form kept hidden");
        }
    }

    [STAThread] static int Main(){
        try{
            CompactLayout();Geometry();
            foreach(int dpi in new[]{96,120,144,192}){
                Gestures(true,true,dpi);
                Gestures(false,true,dpi);
                Gestures(true,false,dpi);
                Gestures(false,false,dpi);
                Gestures(true,true,dpi,false);
            }
            Console.WriteLine("Panel refresh checks: {0} passed",checks);
            return 0;
        }catch(Exception e){
            Console.Error.WriteLine("PanelRefreshCheck failed after {0} checks: {1}",checks,e.GetBaseException().Message);
            return 1;
        }
    }
}
