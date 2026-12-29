using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using static KeyTrim.L;

namespace KeyTrim
{
    sealed partial class Editor
    {
        readonly DispatcherTimer timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(33)};
        readonly DispatcherTimer preview=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(20)};
        readonly Stopwatch previewClock=new Stopwatch();
        int previewBase,previewIndex;
        void TogglePreview()
        {
            if(Axis.Playing){StopPreview();Notice(L.T("Podgląd wstrzymany. Spacja wznawia podgląd."));return;}
            if(steps.Count==0||Router.Busy||Router.Waiting||Router.Recording!=null)return;
            if(Axis.Head>=Axis.B||Axis.Head<Axis.A)Axis.Head=Axis.A;
            previewBase=Axis.Head;previewIndex=steps.FindLastIndex(s=>s.Start<=previewBase);
            Axis.Playing=true;previewClock.Restart();
            Text("PreviewText").Text=L.T("Pauza");Get<System.Windows.Shapes.Path>("PreviewIcon").Data=Geometry.Parse("M1 0 V10 M7 0 V10");
            Notice(L.T("Podgląd na osi. Klawisze i kliknięcia nie są wysyłane do innych okien."));
            preview.Start();PreviewTick();
        }
        void PreviewTick()
        {
            Axis.Head=Math.Min(Axis.B,previewBase+(int)previewClock.ElapsedMilliseconds);
            Axis.Reveal(Axis.Head);
            while(previewIndex+1<steps.Count&&steps[previewIndex+1].Start<=Axis.Head)previewIndex++;
            if(previewIndex>=0 && rows.SelectedIndex!=previewIndex && steps[previewIndex].End>=Axis.A) {
                rows.SelectedIndex=previewIndex;rows.ScrollIntoView(steps[previewIndex]);
                badges.FirstOrDefault(b=>b.Step.Index==previewIndex)?.BringIntoView();
            }
            if(Axis.Head>=Axis.B){StopPreview();Notice(L.T("Koniec podglądu. „Odtwórz” uruchamia zaznaczenie w wybranym oknie."));}
        }
        void StopPreview()
        {
            if(!Axis.Playing)return;
            preview.Stop();Axis.Playing=false;Axis.InvalidateVisual();
            Text("PreviewText").Text=L.T("Podgląd");Get<System.Windows.Shapes.Path>("PreviewIcon").Data=Geometry.Parse("M0 0 L8 5 L0 10 Z");
        }
        readonly Stopwatch countdown=new Stopwatch(),playClock=new Stopwatch();
        Window badge;
        PlaybackRibbon ribbon;
        Window finishedBadge;
        readonly DispatcherTimer fadeTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
        readonly Stopwatch finishClock=new Stopwatch();
        void ClearFinished()
        {
            fadeTimer.Stop();fadeTimer.Tick-=FinishFrame;
            if(finishedBadge!=null){finishedBadge.Close();finishedBadge=null;}
        }
        void FinishFrame(object sender,EventArgs args)
        {
            double elapsed=finishClock.Elapsed.TotalMilliseconds;
            if(finishedBadge==null||elapsed>=680){ClearFinished();return;}
            ((PlaybackRibbon)finishedBadge.Content).InvalidateVisual();
            if(elapsed>470)finishedBadge.Opacity=Math.Max(.01,(680-elapsed)/210);
        }
        void RetireRibbon()
        {
            ClearFinished();
            finishedBadge=badge;badge=null;
            finishClock.Restart();fadeTimer.Tick+=FinishFrame;fadeTimer.Start();
        }
        TextBlock counter,caption;
        Button stop;
        string recordHint=>T("Nagrywanie   ·   F8 kończy");
        bool startRecord,autoMinimized,playingByKey,closingBadge;
        WindowState prior;
        CancellationTokenSource cancellation;
        Macro pending;
        int playBase;
        bool listeningForUnlock;
        void MakeBadge(bool recording)
        {
            ClearFinished();
            badge=new Window {
                Title="KeyTrim", Width=recording?396:336,Height=54, ShowInTaskbar=false,
                ResizeMode=ResizeMode.NoResize,WindowStyle=WindowStyle.None, ShowActivated=false,
                Background=Brushes.Transparent, AllowsTransparency=true,Topmost=true,
                WindowStartupLocation=WindowStartupLocation.Manual,Icon=logo, IsHitTestVisible=recording
            };
            var rect=SystemParameters.WorkArea;badge.Left=recording?rect.Right-badge.Width-14:rect.Left+14;badge.Top=rect.Top+13;
            var grid=new Grid {Margin=new Thickness(9,0,10,0)};
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(35)});
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            var image=new Image{Source=logo,Width=31,Height=31};RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);grid.Children.Add(image);
            var col=new StackPanel{Margin=new Thickness(9,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            caption=new TextBlock {Foreground=Ink.B(recording?"#FF8290":Ink.Lime),FontWeight=FontWeights.SemiBold,FontSize=12};
            counter=new TextBlock {Foreground=Ink.B(Ink.Text),FontFamily=new FontFamily("Consolas"),FontSize=14,Margin=new Thickness(0,2,0,0)};
            col.Children.Add(caption);col.Children.Add(counter);Grid.SetColumn(col,1);grid.Children.Add(col);
            if(recording) {
                stop=new Button{Content=L.T("Anuluj"),Height=33,Padding=new Thickness(13,0,13,0),Foreground=Ink.B("#21080E"),Background=Ink.B("#FF6979"),Style=(Style)Window.FindResource(typeof(Button)),BorderThickness=new Thickness(0)};
                stop.Click+=(s,e)=>{if(Router.Recording!=null)StopCapture();else CancelTransport();};Grid.SetColumn(stop,2);grid.Children.Add(stop);
            } else {
                var esc=new TextBlock {Text="Esc   Stop",Foreground=Ink.B(Ink.Muted),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(7,0,7,0)};
                Grid.SetColumn(esc,2);grid.Children.Add(esc);
            }
            ribbon=recording?null:new PlaybackRibbon();
            badge.Content=new Border {BorderBrush=Ink.B(recording?"#BF5665":"#41454C"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Background=Ink.B("#F2191B21"),Child=grid};
            badge.SourceInitialized+=(s,e)=>{
                var h=new WindowInteropHelper(badge).Handle;
                Native.SetWindowLong(h,-20,Native.GetWindowLong(h,-20)|0x08000000|0x80|(recording?0:0x20));
                Router.Overlay=h;
            };
            badge.Closing+=(s,e)=>{
                if(closingBadge||s!=badge)return;
                e.Cancel=true;Window.Dispatcher.BeginInvoke(new Action(()=>{if(Router.Recording!=null)StopCapture();else CancelTransport();}));
            };
            badge.Show();
        }
        void DropBadge()
        {
            if(badge!=null) {
                closingBadge=true;badge.Close();badge=null;closingBadge=false;
            }
            Router.Overlay=IntPtr.Zero;
            ribbon=null;
        }
        void Record()
        {
            if(dialog||Router.Busy||Router.Waiting||Router.Recording!=null)return;
            CheckUnsaved(()=>Ask(L.T("Nowe nagranie"),T("Za {0} s KeyTrim zacznie nagrywać klawiaturę i mysz także w innych oknach. Na ekranie zostanie widoczny licznik.\n\nNie wpisuj haseł ani prywatnych danych. F8 kończy nagranie. Dopiero przycisk Zapisz zapisze je na dysku.",options.RecordSeconds),L.T("Rozpocznij"),()=>Prepare(true,null)));
        }
        void PlaySelection()
        {
            if(Router.Busy||Router.Waiting||Router.Recording!=null||dialog)return;
            var m=Selected();
            if(m.Events.Count==0){Notice(L.T("Zaznacz fragment zawierający akcje."),true);return;}
            playBase=Axis.A;Prepare(false,m);
        }
        void Prepare(bool record,Macro macro,bool sequence=false)
        {
            StopPreview();
            playingSequence=sequence;
            startRecord=record;pending=macro;playingByKey=false;Router.Waiting=true;
            if(!Sync()){Router.Waiting=false;return;}
            prior=Window.WindowState;autoMinimized=true;
            Get<Grid>("Body").IsEnabled=false;
            Window.WindowState=WindowState.Minimized;
            MakeBadge(record);
            countdown.Restart();timer.Start();Tick(null,EventArgs.Empty);
        }
        void Tick(object sender,EventArgs e)
        {
            if(Router.Waiting) {
                int left=1000*(startRecord?options.RecordSeconds:options.PlaySeconds)-(int)countdown.ElapsedMilliseconds;
                if(left>0) {
                    caption.Text=startRecord?L.T("KeyTrim   ·   Nie wpisuj haseł"):L.T("KeyTrim   ·   Wybierz okno");
                    counter.Text=(startRecord?L.T("Nagrywanie za "):L.T("Odtwarzanie za "))+(left/1000.0).ToString("0.0")+" s";return;
                }
                Router.Waiting=false;
                if(startRecord) {
                    Router.Recording=new Capture(Get<System.Windows.Controls.Primitives.ToggleButton>("Motion").IsChecked==true,Environment.TickCount);
                    if(!Sync()){ResetTransport(true);return;}
                    caption.Text=recordHint;stop.Content="■   Stop   F8";
                    ListenForLock(true);
                }else{BeginPlaying(pending);return;}
            }
            if(Router.Recording!=null) {
                var c=Router.Recording;
                if(c.Elapsed>=1800000 || c.Output.Events.Count>=250000 || badge==null||!badge.IsVisible||badge.WindowState==WindowState.Minimized) {
                    StopCapture();Notice(L.T("Nagrywanie automatycznie zatrzymane. Możesz edytować zarejestrowany fragment."));return;
                }
                counter.Text=Fmt.Time(c.Elapsed)+"  ·  KeyTrim";
            } else if(Router.Busy && badge!=null && pending!=null) {
                int ms=(int)Math.Min(playClock.ElapsedMilliseconds,pending.Duration);
                ribbon?.Paint(ms,pending.Duration);
                if(!playingByKey&&!playingSequence && Window.WindowState!=WindowState.Minimized) {Axis.Head=playBase+ms;Axis.Reveal(Axis.Head);}
            }
        }
        void ListenForLock(bool add)
        {
            if(listeningForUnlock==add)return;
            listeningForUnlock=add;
            if(add) {
                Microsoft.Win32.SystemEvents.SessionSwitch+=SessionChanged;
                Microsoft.Win32.SystemEvents.PowerModeChanged+=PowerChanged;
            }else{
                Microsoft.Win32.SystemEvents.SessionSwitch-=SessionChanged;
                Microsoft.Win32.SystemEvents.PowerModeChanged-=PowerChanged;
            }
        }
        void SessionChanged(object sender,Microsoft.Win32.SessionSwitchEventArgs e)
        {
            if(e.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock || e.Reason==Microsoft.Win32.SessionSwitchReason.SessionLogoff)
                Window.Dispatcher.BeginInvoke(new Action(Interrupt));
        }
        void PowerChanged(object sender,Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            if(e.Mode==Microsoft.Win32.PowerModes.Suspend)Window.Dispatcher.BeginInvoke(new Action(Interrupt));
        }
        void Interrupt(){if(Router.Recording!=null)StopCapture();else CancelTransport();}
        void StopCapture()
        {
            var c=Router.Recording;if(c==null)return;
            int elapsed=c.Elapsed;Router.Recording=null;ResetTransport(true);
            var m=c.Finish(elapsed);
            if(m.Events.Count==0){Notice(L.T("Brak akcji. Poprzednie makro pozostaje otwarte."));return;}
            m.Name=Current.Id==null&&!isSample&&Current.Events.Count==0?Current.Name:NextName();
            Open(m,true);
        }
        void CancelTransport()
        {
            if(Router.Waiting){Router.Waiting=false;ResetTransport(true);Notice(L.T("Anulowano odliczanie."));}
            else if(Router.Busy)cancellation?.Cancel();
        }
        void ResetTransport(bool restore)
        {
            timer.Stop();ListenForLock(false);DropBadge();
            Router.Waiting=Router.Busy=false;Router.Recording=null;
            Sync();
            Get<Grid>("Body").IsEnabled=true;
            if(restore&&autoMinimized) {
                Window.WindowState=prior==WindowState.Maximized?WindowState.Maximized:WindowState.Normal;
                Window.Activate();Native.SetForegroundWindow(Router.Editor);
            }
            autoMinimized=false;pending=null;playingSequence=false;
        }
        async void Hotkey(Macro m)
        {
            if(Router.Busy||Router.Waiting||Router.Recording!=null||dialog||!enabled.Contains(m.Id))return;
            StopPreview();
            Router.Busy=true;playingByKey=true;autoMinimized=false;playingSequence=false;
            cancellation=new CancellationTokenSource();
            var token=cancellation.Token;
            var clock=Stopwatch.StartNew();
            while(Native.Mods()!=0 && !token.IsCancellationRequested && clock.ElapsedMilliseconds<2500)await Task.Delay(10);
            if(token.IsCancellationRequested||Native.Mods()!=0||!enabled.Contains(m.Id)||dialog) {
                ResetTransport(false);cancellation.Dispose();cancellation=null;return;
            }
            if(Native.GetForegroundWindow()==Router.Editor && (!Router.TestFocus||m.Events.Any(h=>!h.IsKey))) {
                ResetTransport(false);cancellation.Dispose();cancellation=null;
                Notice(L.T("Pole testowe służy do makr klawiatury. Makra myszy uruchamiaj poza edytorem."));return;
            }
            MakeBadge(false);BeginPlaying(m);
        }
        async void BeginPlaying(Macro macro)
        {
            Router.Busy=true;pending=macro;
            if(!playingByKey)cancellation=new CancellationTokenSource();
            var token=cancellation.Token;
            ListenForLock(true);
            var live=ribbon;
            badge.Height=PlaybackRibbon.HeightDip;badge.Width=PlaybackRibbon.WidthDip;
            badge.Content=live;live.Paint(0,macro.Duration);
            playClock.Reset();timer.Start();
            bool wasHotkey=playingByKey;
            string message=L.T("Odtworzono „")+macro.Name+"”.";bool error=false;
            try {
                bool testing=wasHotkey && Router.TestFocus && Native.GetForegroundWindow()==Router.Editor;
                var returnTo=ReturnTarget(macro,options,PointerOrigin.Read);
                await Replay.Play(macro,token,playClock,h=>{
                    if(testing && !h.Up && (!Router.TestFocus || Native.GetForegroundWindow()!=Router.Editor))
                        throw new OperationCanceledException();
                    Replay.Send(h);
                    live.Sent(h);
                });
                token.ThrowIfCancellationRequested();
                if(returnTo!=null)Replay.Send(returnTo.Move());
                if(!wasHotkey&&!playingSequence){Axis.Head=playBase+macro.Duration;Axis.InvalidateVisual();}
                timer.Stop();live.Paint(macro.Duration,macro.Duration);
                RetireRibbon();
            } catch(OperationCanceledException){message=L.T("Zatrzymano odtwarzanie.");}
            catch(Exception e){error=true;message=e.GetBaseException().Message;}
            finally {
                ResetTransport(!wasHotkey);
                cancellation.Dispose();cancellation=null;
                Notice(message,error);
            }
        }
        internal static PointerOrigin ReturnTarget(Macro m,Preferences preferences,Func<PointerOrigin> current)
        {
            if(!preferences.Motion||!preferences.ReturnCursor)return null;
            var origin=PointerOrigin.For(m);
            if(origin==null)return null;
            return preferences.BeforePlay?current():origin;
        }
    }
}
