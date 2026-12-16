using System;
using System.Text;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using Accessibility;
using System.Diagnostics;

namespace LocalQuota {
internal static class Shell {
 [StructLayout(LayoutKind.Sequential)]
 internal struct Rect {
   public int L,T,R,B;
   public int W {get{return R-L;}} public int H{get{return B-T;}}
   public override string ToString(){return string.Format("{0},{1} {2}x{3}",L,T,W,H);}
 }
 [StructLayout(LayoutKind.Sequential)] internal struct Pt{public int X,Y;}
 internal delegate bool Callback(IntPtr h,IntPtr data);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindow(string c,string n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindowEx(IntPtr h,IntPtr after,string c,string s);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")] internal static extern bool IsChild(IntPtr parent,IntPtr child);
 [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] internal static extern IntPtr GetParent(IntPtr h);
 [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int l,uint flags);
 [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Pt p);
 [DllImport("user32.dll")] internal static extern bool ScreenToClient(IntPtr h,ref Pt p);
 [DllImport("user32.dll")] internal static extern bool EnumChildWindows(IntPtr h,Callback f,IntPtr data);
 [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string msg);
 [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr h,int n);
 [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h,uint id,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out IAccessible obj);
 [DllImport("oleacc.dll")] static extern int AccessibleChildren(IAccessible parent,int start,int count,[Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=2)] object[] items,out int n);
 internal static string ClassName(IntPtr h){var s=new StringBuilder(180);GetClassName(h,s,s.Capacity);return s.ToString();}
 internal static Rect Box(IntPtr h){Rect b;GetWindowRect(h,out b);return b;}
 internal static IntPtr Taskbar(){return FindWindow("Shell_TrayWnd",null);}
 internal static IntPtr Descendant(IntPtr h,string cls) {
    IntPtr target=IntPtr.Zero;
    if(h!=IntPtr.Zero) EnumChildWindows(h,delegate(IntPtr x,IntPtr d){if(ClassName(x)==cls && IsWindowVisible(x)){target=x;return false;}return true;},IntPtr.Zero);
    return target;
 }
 // Test both anchor positions against the same measured free interval.
 internal static int? DockX(int listLeft,int listRight,int trayLeft,int lastButton,int width,int gap,bool afterApps) {
   if(width<=0||gap<0||listRight<=listLeft||trayLeft<=listLeft||lastButton<listLeft)return null;
   long first=(long)lastButton+gap, last=(long)Math.Min(listRight,trayLeft)-width-gap;
   if(last<first)return null;
   return (int)(afterApps?first:last);
 }
 // Geometry of task buttons only. Never request application titles, labels or values.
 internal static int LastButton(IntPtr list,bool report) {
   if(list==IntPtr.Zero)return -1;
   var outer=Box(list); IAccessible acc=null;int edge=outer.L,read=0;
   try{
     var iid=typeof(IAccessible).GUID;
     if(AccessibleObjectFromWindow(list,0xFFFFFFFC,ref iid,out acc)!=0||acc==null)return -1;
     int n=acc.accChildCount;if(n==0)return edge;
     if(n<0||n>400)return -1;
     object[] kids=new object[n];int count;
     if(AccessibleChildren(acc,0,n,kids,out count)<0)return -1;
     bool complete=count==n;
     for(int i=0;i<count;i++){
        IAccessible a=kids[i] as IAccessible;
        try{
          int x,y,w,h;(a??acc).accLocation(out x,out y,out w,out h,a==null?kids[i]:0);
          if(report) Console.WriteLine("button geom {0},{1} {2}x{3}",x,y,w,h);
          if(w>0&&h>0&&x>=outer.L-2&&x<outer.R&&y+h>outer.T&&y<outer.B){edge=Math.Max(x+w,edge);read++;}
        }catch(COMException){complete=false;}finally{if(a!=null&&Marshal.IsComObject(a))Marshal.ReleaseComObject(a);}
     }
     return read==0||!complete?-1:edge;
   }catch(Exception){return -1;}finally{if(acc!=null&&Marshal.IsComObject(acc))Marshal.ReleaseComObject(acc);}
 }
 internal static void Inspect(){
    IntPtr bar=Taskbar();if(bar==IntPtr.Zero){Console.WriteLine("NO TASKBAR");return;}
    Console.WriteLine("Shell "+Box(bar)+" DPI="+GetDpiForWindow(bar));
    EnumChildWindows(bar,delegate(IntPtr c,IntPtr d){
       if(IsWindowVisible(c)){uint id;GetWindowThreadProcessId(c,out id);
       Console.WriteLine("{0} -> {1} {2} PID {3}",ClassName(GetParent(c)),ClassName(c),Box(c),id);}
       return true;},IntPtr.Zero);
    Console.WriteLine("Last button right="+LastButton(Descendant(bar,"MSTaskListWClass"),true));
 }
}
}
