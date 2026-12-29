using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace KeyTrim
{
    static class Checks
    {
        public static int Total;
        public static void Check(bool success, string name) {
            if(!success)throw new Exception("TEST FAILED - "+name);
            Console.WriteLine("OK "+name);Total++;
        }
        static void Logic()
        {
            var m=Macro.Sample();
            var steps=Editing.Describe(m);
            Check(steps.Count==9&&steps[1].Delay==232&&steps[2].Hold==117,"delays and durations");
            Editing.Range(steps,8,4,m.Duration,out int a,out int b);
            var cut=Editing.Slice(m,a,b,false);
            Check(string.Concat(cut.Events.Select(h=>h.Text))=="czesc"&&cut.Events[0].T==0,"select czesc backwards");
            Check(cut.Events.Count==10&&cut.Duration==1173&&cut.Events[2].T==226,"trim preserves intervals");
            var c=new Capture(true,300);
            Action<Kind,int,int> add=(k,t,code)=>c.Add(new Hit{Kind=k,Code=code,X=t,Y=100},300+t);
            add(Kind.KeyUp,0,66);add(Kind.KeyDown,25,65);add(Kind.KeyDown,525,65);add(Kind.KeyDown,575,65);
            add(Kind.MouseDown,625,1);add(Kind.Move,650,0);add(Kind.Move,655,0);add(Kind.Move,690,0);
            add(Kind.Wheel,900,-120);add(Kind.KeyUp,2025,65);add(Kind.MouseUp,2625,1);
            var recorded=c.Finish(2700);
            var parsed=Editing.Describe(recorded);
            Check(parsed.Count==4&&parsed[0].Hold==2000&&parsed[0].Count==3&&parsed[1].Hold==2000,"2-second key and mouse hold with repeat");
            Check(parsed[2].Count==2&&parsed[2].Hold==40&&parsed[3].Hit.Code==-120,"cursor sampling and wheel");
            Check(recorded.Events[0].Text!=null&&recorded.Events[0].Text.Length==1,"Windows keyboard layout");
            var inner=Editing.Slice(recorded,1000,1500);
            Check(inner.Events.Count==4&&Editing.Describe(inner).All(s=>s.Hold==500),"held key and button cross both cut boundaries");
            var carry=new Macro {Duration=1500};
            var ctrl=new Hit{Kind=Kind.KeyDown,Code=162,T=10};
            var key=new Hit{Kind=Kind.KeyDown,Code=67,T=500};
            carry.Events.AddRange(new[]{ctrl,key,key.Release(750),ctrl.Release(1400)});
            var cc=Editing.Slice(carry,500,630,false);
            Check(cc.Events.Count==4&&cc.Events[0].Code==162&&cc.Events[3].T==130&&cc.Events[3].Up,"modifier carried into trimmed shortcut");
            var shortCapture=new Capture(false,0);
            shortCapture.Add(new Hit{Kind=Kind.MouseDown,Code=4,X=40,Y=60},5);
            shortCapture.Add(new Hit{Kind=Kind.Move,X=80,Y=62},12);
            var held=shortCapture.Finish(2005);
            Check(held.Events.Count==2&&held.Events[1].Up&&held.Events[1].Code==4&&held.Events[1].T==2005,"auto-release and ignore movement");
            var calls=new List<Hit>();var delays=new List<int>();
            Replay.Run(recorded,CancellationToken.None,calls.Add,delays.Add);
            Check(calls.SequenceEqual(recorded.Events)&&delays.Take(calls.Count).SequenceEqual(calls.Select(h=>h.T))&&delays.Last()==2700,"playback preserves every event and delay");
            calls.Clear();var cancel=new CancellationTokenSource();
            try {Replay.Run(recorded,cancel.Token,calls.Add,t=>{if(t==690)cancel.Cancel();});}catch(OperationCanceledException){}
            Check(calls.Last().Kind==Kind.KeyUp&&calls[calls.Count-2].Kind==Kind.MouseUp,"cancel releases mouse and key");
            Check(Marshal.SizeOf<Native.Input>()==(IntPtr.Size==8?40:28),"Win32 input memory layout");
            Check(Replay.Encode(held.Events[0]).u.mouse.flags==0xC081&&Replay.Encode(held.Events[1]).u.mouse.flags==0xC101,"extended mouse down and up");
            Check(Replay.Encode(new Hit{Kind=Kind.KeyUp,Code=39,Ext=true}).u.key.flags==3,"extended key release");
            Check(Fmt.Parse("01:02.880",out var ms)&&ms==62880&&Fmt.Parse("2,5",out ms)&&ms==2500&&!Fmt.Parse("-1",out ms)&&!Fmt.Parse("99:88",out ms),"time entry, decimal comma and dot");
            var clock=new Stopwatch();var timings=new List<long>();
            Replay.Play(new Macro{Duration=270,Events=new List<Hit>{key.At(5),key.Release(245)}},CancellationToken.None,clock,h=>timings.Add(clock.ElapsedMilliseconds)).GetAwaiter().GetResult();
            Console.WriteLine("Measured "+(timings[1]-timings[0])+" ms");
            Check(timings[1]-timings[0]>=190&&timings[1]-timings[0]<340,"real scheduler hold");
            var store=new Library(Path.Combine("build","test-"+Guid.NewGuid().ToString("N")));
            m.Id=Guid.NewGuid().ToString("N");m.Bind=new Shortcut{Code=118,Mods=Keys.Ctrl};
            store.Save(m);m.Name="Test";store.Save(m);var back=store.Load(out int broken);
            Check(broken==0&&back.Count==1&&back[0].Name=="Test"&&back[0].Bind.Same(m.Bind)&&back[0].Events[0].Text=="h","protected local save, replace, load");
            store.Delete(m.Id);Check(store.Load(out _).Count==0,"delete test recording");
        }
        [STAThread] public static int Main(string[] args)
        {
            try {
                CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("pl-PL");
                Logic();
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                var tmp=Path.Combine("build","editor-"+Guid.NewGuid().ToString("N"));
                var editor=new Editor(new Library(tmp),Path.Combine(tmp,"preferences.ini"));
                if(args.Contains("window"))editor.CheckDisplays();
                else if(args.Contains("timeline"))editor.CheckLargeTimeline();
                else editor.Verify(args);
                app.Shutdown();
                Console.WriteLine("Passed "+Total);return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }

    sealed partial class Editor
    {
        void Render(int w,int h,string name)
        {
            Resize(w,h);
            var root=(FrameworkElement)Window.Content;
            void Update(){
                root.Measure(new Size(w,h));
                root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
                Window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
            }
            Update();BadgesInRows();Update();
            var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bitmap.Render(root);
            using(var output=File.Create("build/"+name+".png")){
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));encoder.Save(output);
            }
        }
        public void Verify(string[] args)
        {
            Render(1190,804,"main");
            Checks.Check(Current.Name=="Powitanie" && badges.Count==9&&steps.Count==9,"UI startup and key strip");
            Pick(4,false);Pick(8,true);Render(1190,804,"selection");
            Checks.Check(Axis.A==1324&&Axis.B==2497&&Btn("Trim").IsEnabled,"UI click and Shift range");
            Trim();Checks.Check(Current.Duration==1173&&steps.Count==5,"UI trim");
            Undo(false);Checks.Check(steps.Count==9,"undo trim");
            Undo(true);Checks.Check(steps.Count==5,"redo trim");
            Assign();Candidate(new Shortcut{Code=117,Mods=Keys.Ctrl});Accept();
            Checks.Check(Current.Bind.ToString()=="Ctrl + F6"&&Current.Id==null,"assign shortcut to unsaved macro");
            Checks.Check(Save(false)&&library.Count==1&&Current.Id!=null,"save edited sample as new");
            Render(970,660,"compact");
            var mixed=new Macro{Name="Klawisz i przeciągnięcie",Duration=4700};
            var k=new Hit{Kind=Kind.KeyDown,Code=87,T=250,Text="w"};
            var mouse=new Hit{Kind=Kind.MouseDown,Code=1,T=610,X=240,Y=320};
            mixed.Events.AddRange(new[]{k,mouse,new Hit{Kind=Kind.Move,T=650,X=242,Y=330},new Hit{Kind=Kind.Move,T=716,X=252,Y=315},mouse.Release(1980),k.Release(2450),
                new Hit{Kind=Kind.Wheel,Code=-120,T=2560,X=440,Y=440},
                new Hit{Kind=Kind.MouseDown,Code=2,T=3280,X=340,Y=420},new Hit{Kind=Kind.MouseUp,Code=2,T=3650,X=340,Y=420},
                new Hit{Kind=Kind.MouseDown,Code=3,T=3870,X=340,Y=420},new Hit{Kind=Kind.MouseUp,Code=3,T=4440,X=340,Y=420}});
            Open(mixed,true);Axis.Select(120,3950);Render(1190,804,"mixed");
            Checks.Check(steps[0].Length=="2,200 s"&&steps[1].Length=="1,370 s","hold seconds visible");
            Axis.Zoom(3,350);Checks.Check(Axis.IsZoomed&&Math.Abs(Axis.ZoomFactor-3)<.01,"zoom");
            Open(library[0]);Assign();Render(1190,804,"assign");Dismiss();
            Delete();Accept();Checks.Check(library.Count==0&&Current.Name=="Powitanie","delete and show example");
            Open(new Macro {Name="Nowe nagranie"});Render(970,660,"empty");
            Checks.Check(!Btn("Play").IsEnabled&&!Btn("Save").IsEnabled,"empty editor");
            FeatureChecks(mixed);
            if(args.Contains("hooks")) {
                var demo=Macro.Sample();demo.Bind=new Shortcut{Code=135,Mods=Keys.Ctrl|Keys.Shift};
                Router.Active=new[]{demo};Router.Sync();Router.Dispose();
                Checks.Check(true,"register and unregister temporary F24 shortcut");
            }
            if(args.Contains("interactive"))UiCheck();
        }
    }
}
