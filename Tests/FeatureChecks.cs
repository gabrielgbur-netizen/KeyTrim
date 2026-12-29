using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static KeyTrim.Checks;

namespace KeyTrim
{
    sealed partial class Editor
    {
        static void Picture(FrameworkElement element,int w,int h,string name){
            element.Measure(new Size(w,h));element.Arrange(new Rect(0,0,w,h));element.UpdateLayout();
            var img=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);img.Render(element);
            using(var target=File.Create("build/"+name+".png")){
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(img));encoder.Save(target);
            }
        }
        void FeatureChecks(Macro mixed)
        {
            Open(sample);Render(1190,804,"edited");
            var r=Axis.BoundsAt(1);
            Point center=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
            Check(Axis.GripAt(center,out var step)==Grip.Body&&step==steps[1],"drag body target");
            Check(Axis.GripAt(new Point(r.Left+1,center.Y),out _)==Grip.Left&&Axis.GripAt(new Point(r.Right-1,center.Y),out _)==Grip.Right,"both change-duration handles");
            Check(Axis.GapAt(Axis.GapBounds(1).TopLeft+new Vector(4,4))==1,"clickable gap label");
            Point Shift(Point p,int ms)=>new Point(p.X+Axis.Pixel(ms)-Axis.Pixel(0),p.Y);
            Axis.BeginEdit(step,Grip.Body,center);Axis.DragTo(Shift(center,80));Axis.FinishEdit();
            Check(steps[1].Start==464&&steps[1].Hold==113&&steps[2].Start==611,"drag moves a press without changing others");
            Undo(false);Render(1190,804,"before-drag");
            Axis.BeginEdit(steps[1],Grip.Right,center);Axis.DragTo(Shift(center,70));Axis.FinishEdit();
            Check(steps[1].Start==384&&steps[1].Hold==183,"stretch end");
            Undo(false);Render(1190,804,"before-drag");
            Axis.BeginEdit(steps[1],Grip.Left,center);Axis.DragTo(Shift(center,-55));Axis.FinishEdit();
            Check(steps[1].Start==329&&steps[1].Hold==168,"stretch beginning");
            Undo(false);Render(1190,804,"before-drag");
            Axis.BeginEdit(steps[1],Grip.Body,center);Axis.DragTo(Shift(center,65));Axis.AbortEdit();
            Check(steps[1].Start==384&&!Axis.HasEdit,"cancel drag");
            ShowTiming(1,true);
            Check(TimeField("RestMs").Text=="105"&&TimeField("DelayMs").Text=="232"&&TimeField("HoldMs").Text=="113","precise gap and interval");
            TimeField("RestMs").Text="250";Check(Btn("ApplyTiming").IsEnabled,"valid gap entry");
            ApplyExact();
            Check(steps[1].Start==529&&steps[1].Hold==113&&steps[2].Start==756&&Current.Duration==2845,"250 ms gap with ripple");
            TimeField("HoldMs").Text="300";ApplyExact();
            Check(steps[1].Hold==300&&steps[2].Start==756,"hold in milliseconds");
            Jump(1);Check(TimeField("RestMs").Text=="-73","negative gap means overlap");
            TimeField("DelayMs").Text="440";ApplyExact();
            Check(steps[2].Delay==440&&steps[2].Start==969,"exact interval");
            TimeField("StartMs").Text="bad";Check(!Btn("ApplyTiming").IsEnabled,"invalid time not committed");
            Undo(false);Undo(false);Undo(false);
            Check(steps[1].Start==384&&Current.Duration==2700,"undo all retiming");
            ShowTiming(1,true);Render(1190,804,"precision");
            HideTiming();Open(sample);
            Check(Axis.SnapTime(1320,false)==1324&&Axis.SnapTime(1332,false)==1324&&Axis.SnapTime(1332,false,true)==1332,"magnet snaps from both sides with bypass");
            Check(Axis.SnapTime(2490,true)==2497&&Axis.SnapTime(1322,true)==1323,"right marker includes release, not next press");
            Btn("Snap").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Axis.SnapTime(1320,false)==1320&&!Preferences.Load(configPath).Snap,"magnet preference off persists");
            Btn("Snap").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var h=new Hit{Kind=Kind.KeyDown,T=5,Code=90};var repeated=new Macro{Duration=400,Events=new List<Hit>{h,h.At(55),h.Release(105),h.At(200),h.Release(300)}};
            var change=new Retiming(Editing.Describe(repeated),0);change.Drag(Grip.Right,200);
            var fixedRepeat=change.Apply(repeated,out _);
            Check(change.End==200&&fixedRepeat.Events[1].T==103&&Editing.Describe(fixedRepeat).Count==2,"repeat rescaling preserves release before next down");
            Check(change.SetExact(5,210,false,400)!=null,"reject overlap with same key");
            Open(mixed,true);Render(1190,804,"mouse-hold");
            var mr=Axis.BoundsAt(1);var mp=new Point(mr.Left+mr.Width/2,mr.Top+mr.Height/2);
            Check(Axis.GripAt(mp,out var press)==Grip.Body&&press.IsMouse,"mouse block target");
            Axis.BeginEdit(press,Grip.Right,mp);Axis.DragTo(Shift(mp,150));Axis.FinishEdit();
            Check(steps[1].Hold==1520&&steps[1].Hit.X==240,"drag mouse hold only changes time");
            ShowTiming(1,false);Render(1190,804,"mouse-precise");
            Check(TimeField("HoldMs").Text=="1520","mouse hold in precision bar");
            HideTiming();
            var old=new PointerOrigin{X=-200,Y=180};var now=new PointerOrigin{X=651,Y=77};mixed.Origin=old;
            var prefs=new Preferences{Motion=true,ReturnCursor=true};
            Check(ReturnTarget(mixed,prefs,()=>now)==old,"recorded mouse start preserved");
            prefs.BeforePlay=true;
            Check(ReturnTarget(mixed,prefs,()=>now)==now&&ReturnTarget(sample,prefs,()=>now)==null,"alternative cursor origin and keyboard-only no-op");
            prefs.Motion=false;Check(ReturnTarget(mixed,prefs,()=>now)==null,"no restoration when motion disabled");
            var turn=Get<ToggleButton>("ReturnCursor");var move=Get<ToggleButton>("Motion");
            turn.IsChecked=true;turn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            move.IsChecked=false;move.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!turn.IsEnabled&&turn.IsChecked==false&&!Preferences.Load(configPath).ReturnCursor,"motion toggle disables return");
            move.IsChecked=true;move.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Check(turn.IsEnabled,"motion toggle re-enables return");
            Open(sample);Delete();Check(dialog,"demo deletion confirmation");Accept();
            Check(options.HideSample&&!isSample&&Current.Events.Count==0&&Preferences.Load(configPath).HideSample,"remove default demo permanently");
            SettingsDialog();Get<ToggleButton>("ExampleVisible").IsChecked=true;Accept();Open(sample);
            Check(!options.HideSample&&Sources().Contains(sample),"restore example from settings");
            ShowTiming(1,true);
            foreach(int index in new[]{1,2,3,0}){
                SettingsDialog();Get<ComboBox>("AppLanguage").SelectedIndex=index;
                Get<ComboBox>("PlayDelay").SelectedIndex=2;
                Get<ComboBox>("RecordDelay").SelectedIndex=1;
                Get<ComboBox>("ReturnChoice").SelectedIndex=1;
                Accept();Render(1190,804,"lang-"+L.Code);
                Check(L.Index==index&&Preferences.Load(configPath).Language==L.Code&&options.PlaySeconds==3&&Current.Name==L.T("Powitanie")&&steps[1].Hold==113&&timingIndex==1,"settings and precise selection "+L.Code);
                SettingsDialog();Render(970,660,"settings-"+L.Code);Dismiss();
            }
            HideTiming();Open(sample);
            var a=Editing.Slice(sample,1324,2497,false);a.Name="Powitanie";a.Id=Guid.NewGuid().ToString("N");a.Bind=new Shortcut{Code=119};var b=mixed.Copy();b.Id=Guid.NewGuid().ToString("N");b.Name="Przeciągnięcie";
            library.Add(a);library.Add(b);Open(a);SwitchTab(true);AddClip(b);
            clips[0].Number.Text="10";clips[1].Number.Text="5";ClipPause.Text="50";ClipName.Text="Moja sekwencja";
            var seq=Compose();
            Check(seq!=null&&seq.Duration==a.Duration*10+5*b.Duration+14*50&&seq.Events.Count==10*a.Events.Count+5*b.Events.Count&&seq.Bind==null&&seq.Id==null,"join 10 and 5 at exact intervals");
            Check(seq.Events[10*a.Events.Count].T==10*(a.Duration+50)+b.Events[0].T&&seq.Origin.X==old.X,"second macro begins at correct time with mouse origin");
            var log=new List<Hit>();Replay.Run(seq,CancellationToken.None,log.Add,_=>{});
            Check(log.SequenceEqual(seq.Events)&&log.Zip(log.Skip(1),(x,y)=>x.T<=y.T).All(p=>p),"all joined inputs in recorded order");
            Render(1190,804,"sequence");Render(970,660,"sequence-small");
            ShiftClip(1,-1);Check(Compose().Events[0].Code==87,"reorder clips");ShiftClip(0,1);
            clips[0].Number.Text="0";Check(!Btn("SaveSequence").IsEnabled&&!Btn("PlaySequence").IsEnabled,"block zero repeats");
            clips[0].Number.Text="10";ClipPause.Text="3600001";Check(!Btn("PlaySequence").IsEnabled,"reject out-of-range pause");ClipPause.Text="50";
            SaveSequence();var saved=store.Load(out int broken).First(m=>m.Id==Current.Id);
            Check(!combining&&saved.Plan.Parts[0].Count==10&&saved.Events.Count==seq.Events.Count&&saved.Origin.X==old.X&&broken==0,"save combined macro and recipe");
            var dest=Path.Combine(Path.GetDirectoryName(configPath),"share.keytrim");
            saved.Bind=new Shortcut{Code=89};
            SharedRecording.Export(dest,saved);
            Macro read;
            using(var data=File.OpenRead(dest))read=SharedRecording.Read(data);
            Check(read.Name==saved.Name&&read.Id==null&&read.Bind==null&&read.Plan==null&&read.Events.Count==seq.Events.Count&&read.Duration==seq.Duration&&read.Origin.X==old.X,"portable file omits bindings and source references");
            Check(!File.ReadAllText(dest).Contains(a.Id),"no private library IDs");
            var bad=read.Copy();bad.Events.RemoveAt(0);bool rejected=false;
            try{using(var buffer=new MemoryStream())SharedRecording.Write(buffer,bad);}catch(InvalidDataException){rejected=true;}
            Check(rejected,"reject stray release");
            OpenImported(read);
            Check(dirty&&dialog&&Current.Id==null&&Current.Bind==null&&!Router.Busy&&!Router.Waiting,"import requires review and never auto-plays");
            Dismiss();store.Delete(saved.Id);library.Clear();
            var live=new PlaybackRibbon();live.Paint(0,1500);
            Check(live.Snapshot().Length==0,"overlay reveals no future keys");
            var k0=new Hit{T=30,Kind=Kind.KeyDown,Code=17};var k1=new Hit{T=180,Kind=Kind.KeyDown,Code=67};
            live.Sent(k0);live.Sent(k0.At(100));live.Sent(k1);live.Sent(k1.Release(245));live.Sent(k0.Release(385));
            live.Sent(new Hit{Kind=Kind.Move,T=420});live.Sent(new Hit{Kind=Kind.MouseDown,Code=1,T=560});
            live.Paint(750,1500);
            var seen=live.Snapshot();
            Check(seen.Length==3&&seen[0].Hold(750)==355&&seen[1].Delay==150&&seen[2].Hold(750)==190,"overlay hold, concurrent keys and live mouse duration");
            live.Sent(new Hit{Kind=Kind.MouseUp,Code=1,T=780});
            live.Sent(new Hit{Kind=Kind.KeyDown,Code=65,T=815});
            Check(live.Snapshot().Length==4&&live.Snapshot()[0].Press==k0,"four presses preserve the first icon");
            live.Sent(new Hit{Kind=Kind.KeyDown,Code=66,T=980});
            Check(live.Snapshot().Length==4&&live.Snapshot()[0].Press==k1&&live.Snapshot()[3].Press.Code==66,"fifth press removes first icon before fade-in");
            live.Sent(new Hit{Kind=Kind.KeyUp,Code=65,T=1180});
            live.Paint(1280,1500);
            Thread.Sleep(340);
            Picture(live,PlaybackRibbon.WidthDip,PlaybackRibbon.HeightDip,"strip");
            var overlay=new RenderTargetBitmap(PlaybackRibbon.WidthDip,PlaybackRibbon.HeightDip,96,96,PixelFormats.Pbgra32);
            overlay.Render(live);
            byte[] alpha=new byte[PlaybackRibbon.WidthDip*PlaybackRibbon.HeightDip*4];
            overlay.CopyPixels(alpha,4*PlaybackRibbon.WidthDip,0);
            int fill=0;for(int q=3;q<alpha.Length;q+=4)if(alpha[q]!=0)fill++;
            Check(fill>500&&fill<PlaybackRibbon.WidthDip*PlaybackRibbon.HeightDip*.6&&alpha[3]==0&&alpha[alpha.Length-1]==0,"transparent outside icon and clock strokes");
            var preview=new StackPanel();
            foreach(var color in new[]{"#1A1B1F","#393940","#F6F7F9"})
                preview.Children.Add(new Border{Background=Ink.B(color),Padding=new Thickness(18,9,18,9),
                    Child=new Image{Source=overlay,Width=PlaybackRibbon.WidthDip,Height=PlaybackRibbon.HeightDip}});
            Picture(preview,PlaybackRibbon.WidthDip+36,3*(PlaybackRibbon.HeightDip+18),"contrast");
            options.PlaySeconds=2;options.ReturnCursor=false;ApplySettings();Open(sample);
        }
    }
}
