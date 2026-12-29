using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace KeyTrim
{
    // A borderless WPF window otherwise maximizes over the Windows taskbar.
    // Read the current monitor for each WM_GETMINMAXINFO, including restores.
    sealed partial class Editor
    {
        const int WmGetMinMaxInfo=0x0024;
        const uint NearestMonitor=2;
        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo
        {
            public int Size;
            public Native.Rect Screen,Work;
            public uint Flags;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct SizeLimits
        {
            public Native.Point Reserved,MaxSize,MaxPosition,MinTrack,MaxTrack;
        }
        [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);

        void AttachWindowBounds()
        {
            Router.Editor=new WindowInteropHelper(Window).Handle;
            HwndSource.FromHwnd(Router.Editor)?.AddHook(WindowMessage);
        }
        IntPtr WindowMessage(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled)
        {
            if(message!=WmGetMinMaxInfo||lp==IntPtr.Zero)return IntPtr.Zero;
            var monitor=MonitorFromWindow(hwnd,NearestMonitor);
            var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
            if(monitor==IntPtr.Zero||!GetMonitorInfo(monitor,ref info))return IntPtr.Zero;
            int width=info.Work.r-info.Work.l,height=info.Work.b-info.Work.t;
            if(width<=0||height<=0)return IntPtr.Zero;
            var limits=Marshal.PtrToStructure<SizeLimits>(lp);
            // Position is monitor-relative, size is in physical pixels.
            limits.MaxPosition.x=info.Work.l-info.Screen.l;
            limits.MaxPosition.y=info.Work.t-info.Screen.t;
            limits.MaxSize.x=width;limits.MaxSize.y=height;
            var dpi=VisualTreeHelper.GetDpi(Window);
            limits.MinTrack.x=Math.Min(width,(int)Math.Ceiling(Window.MinWidth*dpi.DpiScaleX));
            limits.MinTrack.y=Math.Min(height,(int)Math.Ceiling(Window.MinHeight*dpi.DpiScaleY));
            Marshal.StructureToPtr(limits,lp,false);
            handled=true;
            return IntPtr.Zero;
        }
    }
}
