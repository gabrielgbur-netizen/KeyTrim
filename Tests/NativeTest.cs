using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace KeyTrim
{
    sealed partial class Editor
    {
        void Pump(int milliseconds)
        {
            var clock=Stopwatch.StartNew();
            while(clock.ElapsedMilliseconds<milliseconds) {
                Window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);Thread.Sleep(5);
            }
        }
        // Opt-in check. Only the test window can receive the short sample, and the
        // recording confirmation is cancelled while the countdown is still running.
        void UiCheck()
        {
            Open(sample);Window.Title="KeyTrim  ·  Test pola klawiatury";
            Window.Show();Window.Activate();Pump(90);
            Checks.Check(Router.Editor!=IntPtr.Zero&&Window.IsVisible,"native window loaded");
            TogglePreview();Pump(180);Checks.Check(Axis.Head>=130&&Axis.Playing,"live timeline preview");StopPreview();
            Record();Checks.Check(dialog&&Router.Recording==null,"recording requires explicit confirmation");
            Accept();Pump(150);
            Checks.Check(Window.WindowState==WindowState.Minimized&&badge.IsVisible&&Router.Waiting&&Router.Recording==null,"minimize and show countdown");
            CancelTransport();Pump(100);
            Checks.Check(Router.Recording==null&&!Router.Waiting&&badge==null&&Window.IsVisible&&Window.WindowState!=WindowState.Minimized,"cancel before capture");
            Pick(4,false);Pick(8,true);Trim();
            Candidate(new Shortcut{Code=135});SetBind(candidate);
            Save(false);
            toggle.IsChecked=true;ToggleEnabled();
            Checks.Check(enabled.Count==1&&Router.Active.Length==1,"enable F24 in test instance");
            Window.Activate();test.Focus();Keyboard.Focus(test);Pump(100);
            Checks.Check(Router.TestFocus&&Native.GetForegroundWindow()==Router.Editor&&Native.Mods()==0,"test input has focus");
            Checks.Check(!Router.Match(134,false,true,false)&&Router.Match(135,false,true,false)&&Router.Match(135,false,true,false)&&Router.Match(135,false,false,false),"exact shortcut press, repeat and release");
            Pump(910);
            if(badge!=null&&Router.Busy){
                var content=(FrameworkElement)badge.Content;
                var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(PlaybackRibbon.WidthDip,PlaybackRibbon.HeightDip,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                Checks.Check(content==ribbon&&badge.Background==System.Windows.Media.Brushes.Transparent&&ribbon.Snapshot().Length<=4,"no window fill or background frame");
                bmp.Render(content);
                using(var f=System.IO.File.Create("build/live-playback.png")){
                    var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();
                    enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));enc.Save(f);
                }
                Checks.Check(badge.Left<SystemParameters.WorkArea.Left+30&&badge.Top<SystemParameters.WorkArea.Top+30&&ribbon.Snapshot().Length>=1,"live top-left overlay after first press");
            }
            for(int i=0;i<50 && (Router.Busy || test.Text.Length<5);i++)Pump(100);
            Console.WriteLine("Field length="+test.Text.Length+" Busy="+Router.Busy+" Focus="+Router.TestFocus+" Active="+(Native.GetForegroundWindow()==Router.Editor)+" test="+Text("Status").Text+" Timer="+playClock.ElapsedMilliseconds);
            Checks.Check(!Router.Busy && test.Text.ToLowerInvariant()=="czesc","actual Win32 keyboard playback in the KeyTrim test field");
            DisableAll();Checks.Check(Router.Active.Length==0&&!Router.Match(135,false,true,false),"turn off shortcut");
            SetBind(new Shortcut{Code=5,Mouse=true});
            toggle.IsChecked=true;ToggleEnabled();
            int fires=0;Router.Trigger=m=>fires++;
            bool down=Router.Match(5,true,true,false),up=Router.Match(5,true,false,false);Pump(20);
            Checks.Check(down&&up&&fires==1,"mouse shortcut calls binding once");
            DisableAll();Delete();Accept();
            allowClose=true;Window.Close();
        }
    }
}
