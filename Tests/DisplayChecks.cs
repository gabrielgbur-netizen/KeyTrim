using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Screen=System.Windows.Forms.Screen;

namespace KeyTrim
{
    sealed partial class Editor
    {
        public void CheckLargeTimeline()
        {
            var m=new Macro{Name="Test",Duration=1500000};
            for(int i=0;i<30000;i++) {
                var hit=new Hit{Kind=Kind.KeyDown,Code=65+(i%26),T=i*50};
                m.Events.Add(hit);m.Events.Add(hit.Release(hit.T+30));
            }
            var sequence=Editing.Describe(m);
            var view=new Timeline();
            view.Set(sequence,m.Duration);view.Playing=true;
            var rect=new Rect(0,0,2284,237);
            view.Measure(rect.Size);view.Arrange(rect);
            void Measure(string name,int frames)
            {
                var sw=System.Diagnostics.Stopwatch.StartNew();
                for(int i=0;i<frames;i++){
                    view.Head=(int)view.ViewStart+15*i;
                    view.InvalidateVisual();view.Measure(rect.Size);view.Arrange(rect);view.UpdateLayout();
                }
                Console.WriteLine(name+" | "+(sw.Elapsed.TotalMilliseconds/frames).ToString("F2")+" ms/frame");
            }
            Measure("overview",8);
            view.RestoreView(8000,1488000);
            Measure("zoom",24);
            Checks.Check(view.BoundsAt(29761).Width>4,"zoom retains exact key hit targets");
            var h=new Hit{T=250,Code=1,Kind=Kind.MouseDown};
            m.Events.Insert(1,h);m.Events.Add(h.Release(m.Duration));
            m.Events=m.Events.OrderBy(e=>e.T).ToList();
            sequence=Editing.Describe(m);view.Set(sequence,m.Duration);view.RestoreView(8000,1488000);
            view.Measure(rect.Size);view.Arrange(rect);view.UpdateLayout();
            Checks.Check(view.BoundsAt(sequence.FindIndex(s=>s.Hit==h)).Width>2000,"zoom retains long overlapping holds");
        }
        void CaptureLayout(string name) {
            var root=(FrameworkElement)Window.Content;
            var dpi=VisualTreeHelper.GetDpi(root);
            int w=(int)Math.Round(root.ActualWidth*dpi.DpiScaleX),h=(int)Math.Round(root.ActualHeight*dpi.DpiScaleY);
            var shot=new RenderTargetBitmap(w,h,96*dpi.DpiScaleX,96*dpi.DpiScaleY,PixelFormats.Pbgra32);
            shot.Render(root);
            using(var output=File.Create("build/"+name+".png")){
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(shot));encoder.Save(output);
            }
        }
        public void CheckDisplays(){
            Window.Title="KeyTrim · Test rozmiaru";
            Window.WindowStartupLocation=WindowStartupLocation.Manual;
            Window.ShowActivated=false;Window.ShowInTaskbar=false;
            options.Language="en";options.HideSample=true;ApplySettings();OpenDefault();
            var displays=Screen.AllScreens.OrderByDescending(s=>s.Primary).ToArray();
            int bad=0;
            try {
                for(int index=0;index<displays.Length;index++){
                    var area=displays[index].WorkingArea;
                    var scale=VisualTreeHelper.GetDpi(Window);
                    if(!Window.IsVisible)Window.Show();
                    Window.WindowState=WindowState.Normal;Pump(80);
                    Window.Width=Math.Min(1180,area.Width/scale.DpiScaleX-40);
                    Window.Height=Math.Min(734,area.Height/scale.DpiScaleY-40);
                    Window.Left=area.Left/scale.DpiScaleX+20;
                    Window.Top=area.Top/scale.DpiScaleY+20;
                    Pump(100);
                    var before=Window.RestoreBounds;
                    Btn("Maximize").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(275);
                    void VerifyArea(string stage){
                        Native.GetWindowRect(Router.Editor,out var pos);
                        var visible=(FrameworkElement)Get<Border>("Frame").Child;
                        var tl=visible.PointToScreen(new Point());
                        var br=visible.PointToScreen(new Point(visible.ActualWidth,visible.ActualHeight));
                        var status=Text("Status");
                        var bottom=status.PointToScreen(new Point(0,status.ActualHeight));
                        var testBottom=test.PointToScreen(new Point(0,test.ActualHeight));
                        Console.WriteLine("{0} screen={1} work={2} window=({3},{4})..({5},{6}) content=({7},{8})..({9},{10}) statusBottom={11} testBottom={12}",stage,index,area,pos.l,pos.t,pos.r,pos.b,tl.X,tl.Y,br.X,br.Y,bottom.Y,testBottom.Y);
                        bool fits=Window.WindowState==WindowState.Maximized&&Math.Abs(tl.X-area.Left)<=3&&Math.Abs(tl.Y-area.Top)<=3&&Math.Abs(br.X-area.Right)<=3&&Math.Abs(br.Y-area.Bottom)<=3&&bottom.Y<=area.Bottom&&testBottom.Y<=area.Bottom;
                        if(!fits)bad++;else Checks.Check(true,stage+" fits work area "+index);
                    }
                    VerifyArea("Maximize");CaptureLayout("screen-"+index);
                    Window.WindowState=WindowState.Minimized;Pump(100);
                    Window.WindowState=WindowState.Maximized;Pump(250);VerifyArea("Resume");
                    Btn("Maximize").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(120);
                    var after=Window.RestoreBounds;
                    bool restored=Window.WindowState==WindowState.Normal&&Math.Abs(before.Left-after.Left)<3&&Math.Abs(before.Top-after.Top)<3&&Math.Abs(before.Width-after.Width)<3&&Math.Abs(before.Height-after.Height)<3;
                    if(!restored){Console.WriteLine("Restore mismatch: before="+before+" after="+after);bad++;}else Checks.Check(true,"normal restored "+index);
                }
            }finally{allowClose=true;Window.Close();}
            Checks.Check(bad==0&&displays.Length>0,"all display bounds and restore checks");
        }
    }
}
