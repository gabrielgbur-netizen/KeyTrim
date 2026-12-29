using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using static KeyTrim.L;

[assembly: AssemblyTitle("KeyTrim")]
[assembly: AssemblyProduct("KeyTrim")]
[assembly: AssemblyDescription("Studio makr klawiatury i myszy")]
[assembly: AssemblyVersion("1.2.2.0")]
namespace KeyTrim
{
    static class Program
    {
        public static Stream Resource(string name)=>Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        [STAThread] public static void Main()
        {
            using(var shared=new Mutex(true,@"Local\KeyTrim_01_Editor",out bool first)) {
                if(!first){MessageBox.Show(L.T("KeyTrim jest już otwarty. Wybierz okno na pasku zadań."),"KeyTrim");return;}
                try {
                    var app=new Application { ShutdownMode=ShutdownMode.OnMainWindowClose };
                    var editor=new Editor(Library.Local());
                    app.Run(editor.Window);
                }catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"KeyTrim",MessageBoxButton.OK,MessageBoxImage.Error);}
            }
        }
    }

    sealed partial class Editor
    {
        public readonly Window Window;
        public readonly Timeline Axis=new Timeline();
        public readonly InputRouter Router;
        readonly BitmapImage logo;
        readonly Library store;
        readonly List<Macro> library;
        readonly HashSet<string> enabled=new HashSet<string>();
        readonly ListBox rows;
        readonly StackPanel strip;
        readonly ScrollViewer stripScroll;
        readonly TextBox nameBox,from,to,test;
        readonly ToggleButton toggle;
        readonly List<KeyBadge> badges=new List<KeyBadge>();
        readonly Macro sample=Macro.Sample();
        public Macro Current {get;private set;}
        readonly Stack<Revision> undo=new Stack<Revision>(),redo=new Stack<Revision>();
        List<Step> steps=new List<Step>();
        bool dirty,isSample,editingName,rangeByKey,settingRange,stripDrag,loaded;
        int rangeAnchor=-1,stripAnchor,stripLast;
        public T Get<T>(string name) where T:class => (T)Window.FindName(name);
        TextBlock Text(string name)=>Get<TextBlock>(name);
        Button Btn(string name)=>Get<Button>(name);
        void Action(string name, Action fn) => Btn(name).Click+=(s,e)=>fn();
        void Show(string name,bool value)=>Get<UIElement>(name).Visibility=value?Visibility.Visible:Visibility.Collapsed;
        public Editor(Library store,string settingsPath=null)
        {
            this.store=store;
            using(var stream=Program.Resource("Window.xaml"))Window=(Window)XamlReader.Load(stream);
            InitSettings(settingsPath);
            WindowChrome.SetWindowChrome(Window,new WindowChrome { CaptionHeight=52,ResizeBorderThickness=new Thickness(6), GlassFrameThickness=new Thickness(0), UseAeroCaptionButtons=false,CornerRadius=new CornerRadius(0) });
            WindowChrome.SetIsHitTestVisibleInChrome(Get<StackPanel>("CaptionActions"),true);
            WindowChrome.SetIsHitTestVisibleInChrome(Get<StackPanel>("Tabs"),true);
            using(var stream=Program.Resource("Logo.png")){
                logo=new BitmapImage();logo.BeginInit();logo.CacheOption=BitmapCacheOption.OnLoad;
                logo.StreamSource=stream;logo.DecodePixelWidth=128;logo.EndInit();logo.Freeze();
            }
            Get<Image>("Logo").Source=logo;Window.Icon=logo;
            var work=SystemParameters.WorkArea;
            Window.MinWidth=Math.Min(970,work.Width);Window.MinHeight=Math.Min(660,work.Height);
            Window.Width=Math.Min(1190,work.Width);Window.Height=Math.Min(804,work.Height);
            Window.SizeChanged+=(s,e)=>Resize(e.NewSize.Width,e.NewSize.Height);
            Router=new InputRouter(Window.Dispatcher) {Stop=StopCapture,Cancel=CancelTransport,Disable=DisableAll,Trigger=Hotkey};
            Window.SourceInitialized+=(s,e)=>AttachWindowBounds();
            Window.Closing+=Closing;
            Window.Closed+=(s,e)=>{timer.Stop();ClearFinished();Router.Dispose();badge?.Close();};
            library=store.Load(out int broken);
            rows=Get<ListBox>("Rows"); strip=Get<StackPanel>("Strip");stripScroll=Get<ScrollViewer>("StripScroll");
            nameBox=Get<TextBox>("NameEdit");from=Get<TextBox>("From");to=Get<TextBox>("To");test=Get<TextBox>("TestField");
            toggle=Get<ToggleButton>("Enabled");
            Get<Grid>("TimeHost").Children.Add(Axis);
            Axis.ZoomChanged=()=>{Text("ZoomValue").Text=(100*Axis.ZoomFactor).ToString("0")+"%";};
            Axis.Changed=()=>{StopPreview();if(!settingRange){rangeByKey=false;rangeAnchor=-1;rows.SelectedIndex=-1;Axis.SelectedButton=-1;}UpdateSelection();};
            Axis.Seek=StopPreview;
            Axis.ClickStep=Pick;
            InitTiming();
            InitSequence();
            Action("Minimize",()=>Window.WindowState=WindowState.Minimized);
            Action("Maximize",()=>Window.WindowState=Window.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized);
            Action("Close",Window.Close);
            Action("Help",Help);
            Action("Import",ImportRecording);Action("Export",ExportRecording);
            Action("Legal",Legal);
            Action("New",()=>CheckUnsaved(()=>{SwitchTab(false);Open(new Macro{Name=NextName()});}));
            Action("Rename",Rename);Text("MacroTitle").MouseLeftButtonDown+=(s,e)=>Rename();
            Action("Save",()=>Save(false));Action("Copy",()=>Save(true));Action("Delete",Delete);
            Action("ClearTest",()=>{test.Clear();test.Focus();});
            Action("Record",Record);Action("Play",PlaySelection);
            Action("Preview",TogglePreview);
            preview.Tick+=(s,e)=>PreviewTick();
            Action("Minus",()=>Axis.Zoom(.66));Action("Plus",()=>Axis.Zoom(1.5));Action("Fit",Axis.Fit);
            Action("SelectAll",()=>Axis.Select(0,Current.Duration));
            Action("Undo",()=>Undo(false));Action("Redo",()=>Undo(true));Action("Trim",Trim);
            Action("Assign",Assign); Action("Unbind",()=>SetBind(null));Action("AllOff",DisableAll);
            toggle.Click+=(s,e)=>ToggleEnabled();
            Action("Dismiss",Dismiss);Action("Accept",Accept);
            Get<Border>("CaptureZone").PreviewMouseDown+=CaptureButton;
            nameBox.LostKeyboardFocus+=(s,e)=>EndName(true);
            nameBox.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter||e.Key==Key.Escape){EndName(e.Key==Key.Enter);e.Handled=true;Axis.Focus();}};
            foreach(var box in new[]{from,to}) {
                box.LostKeyboardFocus+=(s,e)=>{if(box.IsModified())ApplyTimes();};
                box.PreviewKeyDown+=(s,e)=>{
                    if(e.Key==Key.Enter){ApplyTimes();Axis.Focus();e.Handled=true;}
                    if(e.Key==Key.Escape){UpdateSelection();Axis.Focus();e.Handled=true;}
                };
            }
            test.TextChanged+=(s,e)=>Show("TestHint",test.Text.Length==0);
            test.GotKeyboardFocus+=(s,e)=>Router.TestFocus=true;
            test.LostKeyboardFocus+=(s,e)=>Router.TestFocus=false;
            rows.ItemContainerGenerator.StatusChanged+=(s,e)=>{if(rows.ItemContainerGenerator.Status==GeneratorStatus.ContainersGenerated)Window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(BadgesInRows));};
            rows.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((s,e)=>BadgesInRows()));
            rows.PreviewMouseLeftButtonDown+=(s,e)=>{
                var item=ItemsControl.ContainerFromElement(rows,e.OriginalSource as DependencyObject) as ListBoxItem;
                if(item?.DataContext is Step step) {
                    if(e.ClickCount==2&&step.Hit.Down)ShowTiming(step.Index,false);
                    else Pick(step.Index,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                    e.Handled=true;
                }
            };
            strip.PreviewMouseLeftButtonDown+=StripDown;
            strip.MouseMove+=StripMove;
            strip.MouseLeftButtonUp+=(s,e)=>{stripDrag=false;strip.ReleaseMouseCapture();};
            strip.LostMouseCapture+=(s,e)=>stripDrag=false;
            stripScroll.PreviewMouseWheel+=(s,e)=>{stripScroll.ScrollToHorizontalOffset(stripScroll.HorizontalOffset-e.Delta*.65);e.Handled=true;};
            Window.PreviewKeyDown+=OnKeyDown;Window.PreviewKeyUp+=OnKeyUp;
            timer.Tick+=Tick;
            Resize(Window.Width,Window.Height);
            loaded=true;
            OpenDefault();
            if(broken>0)Notice(L.T("Pominięto nieczytelne nagrania (")+broken+L.T("). Pliki zostały zachowane."),true);
        }

        void Resize(double w,double h)
        {
            double scale=Math.Min(1,Math.Min(w/970,h/660));
            if(scale>0) {
                var frame=Get<Border>("Frame");
                frame.LayoutTransform=scale<1?new ScaleTransform(scale,scale):Transform.Identity;
                WindowChrome.GetWindowChrome(Window).CaptionHeight=52*scale;
                w/=scale;h/=scale;
            }
            bool narrow=w<1080,shorter=h<(precise?790:742);
            Get<ColumnDefinition>("SideWidth").Width=new GridLength(narrow?199:226);
            Get<ColumnDefinition>("BindWidth").Width=new GridLength(narrow?223:263);
            Get<Grid>("Workspace").Margin=new Thickness(narrow?15:24,0,narrow?15:24,0);
            Get<Grid>("SequenceArea").Margin=Get<Grid>("Workspace").Margin;
            Get<RowDefinition>("TimeRow").Height=new GridLength(shorter?(precise&&h<700?227:247):Math.Min(345,286+Math.Max(0,h-804)*.29));
            Get<RowDefinition>("TopRow").Height=new GridLength(shorter?76:94);
            Text("MacroTitle").MaxWidth=Math.Max(130,Math.Min(500,w-(narrow?785:845)));
            Text("BindKey").MaxWidth=narrow?102:140;
            Text("BindKey").FontSize=narrow?12:13;
            Show("Gesture",w>=1030);
            Show("PlayHint",h>=(precise?760:705));
            Show("BindHint",!precise||h>=704);
            Get<RowDefinition>("BindTop").Height=new GridLength(shorter?43:53);
            if(loaded)Axis.InvalidateVisual();
        }
        void Notice(string msg,bool error=false) {
            var t=Text("Status");t.Text=msg;t.ToolTip=msg;
            t.Foreground=Ink.B(error?"#FF939E":"#B4B6C2");
            if(combining)SequenceNotice(msg,error);
            Get<System.Windows.Shapes.Ellipse>("NoticeDot").Fill=Ink.B(error?"#FF626F":Ink.Lime);
        }
        public void Open(Macro m,bool changed=false)
        {
            isSample=ReferenceEquals(sample,m);
            Current=m.Copy();dirty=changed;undo.Clear();redo.Clear();Refresh();
            Notice(isSample?L.T("Przykład  ·  Przeciągnij od „c” do ostatniego „c”, a następnie kliknij „Przytnij”."):Current.Events.Count==0?L.T("Kliknij „Nagraj”. Start po {0} s. F8 kończy nagranie.",options.RecordSeconds):L.T("Wybierz zakres na osi lub kliknij pierwszą i z Shiftem ostatnią akcję."));
        }
        void OpenDefault()=>Open(library.Count>0?library[0]:options.HideSample?new Macro{Name=NextName()}:sample);
        void Header()
        {
            bool saved=Current.Id!=null,any=Current.Events.Count>0;
            Text("MacroTitle").Text=Current.Name;Text("MacroTitle").ToolTip=Current.Name;
            Show("TagBox",dirty||!saved);
            Text("TagText").Text=dirty?L.T("Niezapisane"):isSample?L.T("Przykład"):L.T("Nowe");
            Text("TagText").Foreground=Ink.B(dirty?"#FFE187":"#C8CBD6");
            Text("Stats").Text=any?Fmt.Sec(Current.Duration)+L.T("    ·    Klawisze  ")+steps.Count(s=>s.Hit.IsKey)+L.T("    ·    Kliknięcia  ")+steps.Count(s=>s.Hit.Kind==Kind.MouseDown):L.T("Gotowe do nagrania");
            Text("Duration").Text=Fmt.Time(Current.Duration);Text("EventCount").Text=steps.Count.ToString();
            Show("Copy",saved);Show("Delete",saved||isSample);Btn("Save").IsEnabled=any && (!saved||dirty);
            if(!combining)Btn("Export").IsEnabled=any;
            Btn("Undo").IsEnabled=undo.Count>0;Btn("Redo").IsEnabled=redo.Count>0;
            BindPanel();LibraryPanel();
        }
        void Refresh(bool keepView=false,Hit focus=null)
        {
            StopPreview();steps=Editing.Describe(Current);rows.ItemsSource=steps;rows.SelectedIndex=-1;
            if(steps.Count!=0)rows.ScrollIntoView(steps[0]);
            Axis.Set(steps,Current.Duration,keepView);rangeAnchor=-1;rangeByKey=false;
            int newIndex=focus==null?-1:steps.FindIndex(s=>s.Hit==focus);
            BuildStrip(newIndex);Header();UpdateSelection();
            Btn("Precision").IsEnabled=steps.Any(s=>s.Hit.Down);
            if(precise)BindTiming(newIndex);
        }
        void UpdateSelection()
        {
            from.Text=Fmt.Time(Axis.A);to.Text=Fmt.Time(Axis.B);from.Tag=from.Text;to.Tag=to.Text;
            var any=steps.Count>0;from.IsEnabled=to.IsEnabled=any;
            Text("Selection").Text=Fmt.Sec(Axis.B-Axis.A);
            bool part=Axis.A>0||Axis.B<Current.Duration;
            Btn("SelectAll").IsEnabled=part;
            Btn("Trim").IsEnabled=part&&any;Btn("Play").IsEnabled=Btn("Preview").IsEnabled=any;
            Text("PlayLabel").Text=part?L.T("Odtwórz fragment"):L.T("Odtwórz");
            foreach(var badge in badges) {
                bool on=badge.Step.Start>=Axis.A&&badge.Step.Start<=Axis.B && part;
                if(on!=badge.Highlight){badge.Highlight=on;badge.InvalidateVisual();}
            }
        }
        void ApplyTimes()
        {
            if(Fmt.Parse(from.Text,out int a)&&Fmt.Parse(to.Text,out int b)&&a<=b && b<=Current.Duration)Axis.Select(a,b);
            else {UpdateSelection();Notice(L.T("Podaj początek i koniec w granicach nagrania. Możesz wpisać np. 1,25."),true);}
        }
        void Pick(int index,bool extend)
        {
            if(index<0||index>=steps.Count)return;
            Axis.SelectedButton=index;
            if(!extend||rangeAnchor<0)rangeAnchor=index;
            if(precise&&steps[index].Hit.Down&&!extend) {
                StopPreview();BindTiming(index);rows.SelectedIndex=index;rows.ScrollIntoView(steps[index]);
                Axis.Head=steps[index].Start;Axis.Reveal(Axis.Head);Notice(steps[index].Hint);
                return;
            }
            Editing.Range(steps,rangeAnchor,index,Current.Duration,out int a,out int b);
            settingRange=rangeByKey=true;Axis.Select(a,b);settingRange=false;
            rows.SelectedIndex=index;rows.ScrollIntoView(steps[index]);
            if(!stripDrag) {
                var badge=badges.FirstOrDefault(bd=>bd.Step.Index==index);
                if(badge!=null)badge.BringIntoView();
                else if(steps[index].Hit.IsKey)BuildStrip(index);
            }
            var st=steps[index];Notice(st.Hint);
        }
        void BuildStrip(int center=-1)
        {
            badges.Clear();strip.Children.Clear();stripScroll.ScrollToLeftEnd();
            var keys=steps.Where(s=>s.Hit.Kind!=Kind.Move).ToList();
            int skip=center<0?0:Math.Max(0,keys.FindIndex(v=>v.Index==center)-8);
            foreach(var s in keys.Skip(skip).Take(500)) {
                var badge=new KeyBadge {Step=s,Height=29,Width=s.IsMouse?27:Math.Max(30,Math.Min(90,16+s.Symbol.Length*7)),Margin=new Thickness(0,0,6,0),ToolTip=s.Hint,Cursor=Cursors.Hand};
                badges.Add(badge);strip.Children.Add(badge);
            }
            if(keys.Count==0 || skip+500<keys.Count)strip.Children.Add(new TextBlock{Text=keys.Count==0?(steps.Count==0?L.T("Nagraj pierwszą sekwencję"):L.T("Ruch kursora na ścieżce myszy")):L.T("Więcej akcji w tabeli"),FontSize=12,Foreground=Ink.B(Ink.Muted),Margin=new Thickness(2,5,0,0)});
        }
        void StripDown(object sender,MouseButtonEventArgs e)
        {
            if(!(e.OriginalSource is KeyBadge key))return;
            if(e.ClickCount==2&&key.Step.Hit.Down) {ShowTiming(key.Step.Index,false);e.Handled=true;return;}
            stripDrag=true;stripAnchor=stripLast=key.Step.Index;strip.CaptureMouse();
            Pick(stripAnchor,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));e.Handled=true;
        }
        void StripMove(object sender,MouseEventArgs e)
        {
            if(!stripDrag||badges.Count==0)return;
            double x=e.GetPosition(strip).X;
            var key=badges.FirstOrDefault(b=>b.TranslatePoint(new Point(b.ActualWidth+3,0),strip).X>=x)??badges.Last();
            if(key.Step.Index!=stripLast) {stripLast=key.Step.Index;Pick(stripLast,true);key.BringIntoView();}
        }
        static void SetBadge(ContentControl c)
        {
            if(c.DataContext is Step s && (!(c.Content is KeyBadge k)||k.Step!=s)) {
                c.Content=new KeyBadge {Step=s,Small=true,Height=23,Width=s.IsMouse?26:31,Highlight=true,ToolTip=s.Hint};
            }
        }
        static void Visit(DependencyObject o)
        {
            if(o is ContentControl host && host.Tag as string=="KeyHost"){SetBadge(host);return;}
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++)Visit(VisualTreeHelper.GetChild(o,i));
        }
        void BadgesInRows(){Visit(rows);}
        Macro Selected() => Editing.Slice(Current,Axis.A,Axis.B,!rangeByKey);
        void Trim()
        {
            if(!Btn("Trim").IsEnabled)return;
            var next=Selected();
            if(next.Events.Count==0){Notice(L.T("W tym fragmencie nie ma żadnych akcji."),true);return;}
            undo.Push(Snapshot());redo.Clear();Current=next;Changed();
            Refresh();Notice(L.T("Zachowano zaznaczony fragment. Ctrl + Z cofa przycięcie."));
        }
        void Undo(bool forward)
        {
            var source=forward?redo:undo;var target=forward?undo:redo;
            if(source.Count==0)return;
            Axis.AbortEdit();target.Push(Snapshot());
            var prev=source.Pop();Current.Events=prev.Events;Current.Duration=prev.Duration;Current.Origin=prev.Origin;Current.Plan=prev.Plan;Changed();Refresh();
            Axis.A=prev.Start;Axis.B=prev.End;Axis.Head=prev.Cursor;
            Axis.RestoreView(prev.Span,prev.Offset);
            rangeByKey=prev.ByKey;rangeAnchor=prev.Anchor;
            if(prev.Row>=0&&prev.Row<steps.Count){
                rows.SelectedIndex=prev.Row;rows.ScrollIntoView(steps[prev.Row]);BindTiming(prev.Row);
            }
            UpdateSelection();
            Notice(forward?T("Ponowiono zmianę."):T("Cofnięto zmianę."));
        }
        void Changed()
        {
            dirty=true;isSample=false;
            if(Current.Id!=null && enabled.Remove(Current.Id))Sync();
        }
        void Rename()
        {
            if(editingName)return;editingName=true;
            nameBox.Text=Current.Name;Show("TitleGroup",false);Show("NameEdit",true);
            nameBox.Focus();nameBox.SelectAll();
        }
        void EndName(bool commit) {
            if(!editingName)return;editingName=false;string name=nameBox.Text.Trim();
            if(commit && name.Length>0 && Current.Name!=name){Current.Name=name;Changed();Header();}
            Show("NameEdit",false);Show("TitleGroup",true);
        }
    }
    static class BoxCheck {public static bool IsModified(this TextBox box)=>box.Text!=(box.Tag as string);}
}
