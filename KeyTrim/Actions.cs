using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static KeyTrim.L;

namespace KeyTrim
{
    sealed partial class Editor
    {
        bool dialog,binding,allowClose;
        Action accepted;
        Shortcut candidate;
        int modCandidate;
        void LibraryPanel()
        {
            var list=Get<StackPanel>("LibraryList");list.Children.Clear();
            Text("Count").Text=library.Count.ToString();
            if(combining) {
                foreach(var m in Sources())list.Children.Add(Tile(m,false,false));
                return;
            }
            if(Current.Id==null&&!isSample)list.Children.Add(Tile(Current,true,true));
            foreach(var m in library)list.Children.Add(Tile(Current.Id==m.Id?Current:m,Current.Id==m.Id,false));
            if(!options.HideSample&&(library.Count>0 || !isSample)) {
                list.Children.Add(new Border {Background=Ink.B(Ink.Line),Height=1,Margin=new Thickness(4,12,4,16)});
            }
            if(!options.HideSample)list.Children.Add(Tile(sample,isSample,false));
            if(library.Count==0 && isSample)list.Children.Add(new TextBlock {Text=L.T("Po zapisaniu makra znajdziesz je tutaj."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(6,10,6,0),Foreground=Ink.B("#90939F"),FontSize=12,LineHeight=18});
        }
        Button Tile(Macro m,bool current,bool draft)
        {
            bool example=ReferenceEquals(sample,m);bool on=m.Id!=null&&enabled.Contains(m.Id);
            var b=new Button{ Height=64,HorizontalContentAlignment=HorizontalAlignment.Stretch,Background=Ink.B(current?"#25291D":"#191A21"),
                BorderBrush=Ink.B(current?"#555F30":"#292B34"),BorderThickness=new Thickness(1),Margin=new Thickness(0,0,0,7),
                Padding=new Thickness(10,6,10,6),ToolTip=m.Name+(m.Bind==null?"":"   ·   "+m.Bind)};
            var grid=new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(35)});
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            if(on)grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(12)});
            var waveform=new System.Windows.Shapes.Path { Data=Geometry.Parse("M2 9 V15 M7 5 V19 M12 2 V22 M17 6 V18 M22 9 V15"),
                Stroke=Ink.B(current||on?Ink.Lime:"#A5A9B6"),StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
                VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
            grid.Children.Add(waveform);
            var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            info.Children.Add(new TextBlock{Text=m.Name,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=Ink.B(current?Ink.Lime:Ink.Text)});
            string desc=example?L.T("Przykład"):draft?L.T("Szkic"):m.Bind!=null?m.Bind.ToString():L.T("Bez skrótu");
            info.Children.Add(new TextBlock{Text=Fmt.Sec(m.Duration)+"  ·  "+desc,TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=FontWeights.Normal,FontSize=11,Foreground=Ink.B("#AFB2BC"),Margin=new Thickness(0,3,0,0)});
            Grid.SetColumn(info,1);grid.Children.Add(info);
            if(on){var led=new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=Ink.B(Ink.Lime)};Grid.SetColumn(led,2);grid.Children.Add(led);}
            b.Content=grid;
            b.Click+=(s,e)=>{if(combining)AddClip(m);else if(!current)CheckUnsaved(()=>Open(m));};
            return b;
        }
        string NextName()
        {
            int id=1;while(library.Any(m=>m.Name==L.T("Makro ")+id))id++;
            return L.T("Makro ")+id;
        }
        void CheckUnsaved(Action next)
        {
            EndName(true);
            if(dirty&&Current.Events.Count>0)Ask(L.T("Odrzucić zmiany?"),L.T("Makro „")+Current.Name+L.T("” ma niezapisane zmiany. Wybierz „Anuluj”, jeśli chcesz je najpierw zapisać."),L.T("Odrzuć zmiany"),next);
            else next();
        }
        bool Save(bool duplicate)
        {
            EndName(true);if(Current.Events.Count==0)return false;
            var m=Current.Copy();
            if(duplicate){m.Name=(m.Name.Length>47?m.Name.Substring(0,47):m.Name)+L.T(" — kopia");m.Bind=null;}
            if(m.Id==null||duplicate)m.Id=Guid.NewGuid().ToString("N");
            try{store.Save(m);}
            catch(Exception e){Notice(L.T("Błąd zapisu. ")+e.GetBaseException().Message,true);return false;}
            library.RemoveAll(x=>x.Id==m.Id);library.Insert(0,m);
            Current=m.Copy();dirty=isSample=false;Sync();Header();
            Notice(L.T("Zapisano „")+Current.Name+L.T("” na tym komputerze."));return true;
        }
        void Delete()
        {
            if(isSample){
                Ask(T("Usunąć przykład?"),T("Makro „Powitanie” zniknie z biblioteki. Możesz je przywrócić w ustawieniach."),T("Usuń"),()=>{
                    options.HideSample=true;
                    if(!Persist()){options.HideSample=false;return;}
                    OpenDefault();Notice(T("Usunięto makro."));
                });return;
            }
            if(Current.Id==null)return;
            Ask(L.T("Usunąć makro?"),L.T("Nagranie „")+Current.Name+L.T("” i jego skrót zostaną usunięte z tego komputera."),L.T("Usuń"),()=>{
                try {store.Delete(Current.Id);}catch(Exception e){Notice(L.T("Błąd usuwania. ")+e.GetBaseException().Message,true);return;}
                enabled.Remove(Current.Id);library.RemoveAll(x=>x.Id==Current.Id);Sync();
                OpenDefault();Notice(L.T("Usunięto makro."));
            });
        }
        void BindPanel()
        {
            bool on=Current.Id!=null&&enabled.Contains(Current.Id), has=Current.Bind!=null;
            toggle.IsChecked=on;toggle.IsEnabled=Current.Events.Count>0;
            Btn("Assign").IsEnabled=Current.Events.Count>0;
            Show("Unbind",has);
            Text("BindKey").Text=has?Current.Bind.ToString():L.T("Przypisz skrót");
            Btn("Assign").ToolTip=has?Current.Bind+L.T("   ·   Kliknij, aby zmienić"):L.T("Ustaw klawisz lub przycisk myszy");
            Text("BindHint").Text=on?L.T("Aktywny również po zminimalizowaniu. Wyzwala całe zapisane makro."):
                !has?L.T("Wybierz klawisz lub przycisk myszy i włącz skrót przełącznikiem."):
                dirty||Current.Id==null?L.T("Zapisz makro i włącz skrót przełącznikiem."):L.T("Włącz przełącznik, aby używać skrótu w innych oknach.");
            Text("StateText").Text=enabled.Count==0?L.T("Skróty wyłączone"):L.T("Aktywne skróty  ·  ")+enabled.Count;
            Get<System.Windows.Shapes.Ellipse>("StateLed").Fill=Ink.B(enabled.Count==0?"#868A99":Ink.Lime);
        }
        bool Sync()
        {
            Router.Active=library.Where(m=>enabled.Contains(m.Id)&&m.Bind!=null).ToArray();
            try{Router.Sync();return true;}catch(Exception ex){
                enabled.Clear();Router.Dispose();Notice(L.T("Nie można włączyć obsługi skrótów. ")+ex.Message,true);return false;
            }
        }
        void DisableAll()
        {
            if(Router.Recording!=null||Router.Waiting)return;
            if(enabled.Count==0){Notice(L.T("Ustaw skrót w panelu po prawej i włącz przełącznik."));return;}
            enabled.Clear();Sync();Header();Notice(L.T("Wyłączono wszystkie skróty."));
        }
        void ToggleEnabled()
        {
            bool turnOn=toggle.IsChecked==true;toggle.IsChecked=false;
            if(!turnOn) {enabled.Remove(Current.Id);Sync();Header();Notice(L.T("Skrót wyłączony."));return;}
            if(Current.Bind==null){Assign();return;}
            var conflict=library.FirstOrDefault(m=>enabled.Contains(m.Id)&&Current.Bind.Same(m.Bind)&&m.Id!=Current.Id);
            if(conflict!=null){Notice(L.T("Ten skrót jest aktywny w makrze „")+conflict.Name+"”.",true);return;}
            Action activate=()=>{
                if((dirty||Current.Id==null)&&!Save(false))return;
                enabled.Add(Current.Id);if(Sync())Notice(L.T("Skrót aktywny. Ctrl + Shift + F12 wyłącza wszystkie skróty."));
                Header();
            };
            bool save=dirty||Current.Id==null;
            bool primary=Current.Bind.Mouse&&Current.Bind.Code<=2;
            if(primary||save)Ask(L.T("Włączyć skrót ")+Current.Bind+"?",(save?L.T("KeyTrim zapisze makro „")+Current.Name+L.T("” i włączy skrót. "):"")+
               (primary?L.T("Ten przycisk poza edytorem uruchomi makro zamiast zwykłego kliknięcia. Ctrl + Shift + F12 wyłącza skróty."):L.T("Skrót działa poza edytorem i w polu testowym, gdy aplikacja jest otwarta.")),save?L.T("Zapisz i włącz"):L.T("Włącz"),activate);
            else activate();
        }
        void SetBind(Shortcut value)
        {
            if(value!=null && value.Same(Current.Bind))return;
            bool immediate=Current.Id!=null&&!dirty;
            Changed();Current.Bind=value;
            if(immediate&&!Save(false)){Header();return;}
            Header();Notice(value==null?L.T("Usunięto skrót."):L.T("Przypisano ")+value+L.T(". Włącz skrót przełącznikiem po prawej."));
        }
        void Ask(string title,string body,string ok,Action act,bool cancel=true)
        {
            StopPreview();
            dialog=Router.Dialog=true;binding=false;
            accepted=act;Text("DialogTitle").Text=title;Text("DialogBody").Text=body;
            Btn("Accept").Content=ok;Btn("Accept").IsEnabled=true;
            Get<ScrollViewer>("DialogScroll").ScrollToTop();Show("Legal",false);Show("SettingsArea",false);
            Show("CaptureZone",false);Show("Dismiss",cancel);Show("Shade",true);
            Get<Grid>("Body").IsHitTestVisible=false;Get<Grid>("Body").Focusable=false;
            KeyboardNavigation.SetTabNavigation(Get<Grid>("Body"),KeyboardNavigationMode.None);Btn("Accept").Focus();
        }
        void Dismiss()
        {
            binding=dialog=Router.Dialog=false;accepted=null;candidate=null;modCandidate=0;
            Show("Shade",false);Get<Grid>("Body").IsHitTestVisible=true;
            KeyboardNavigation.SetTabNavigation(Get<Grid>("Body"),KeyboardNavigationMode.Continue);Axis.Focus();
        }
        void Accept()
        {
            if(!Btn("Accept").IsEnabled)return;
            var callback=accepted;var chosen=candidate;bool assign=binding;
            Dismiss();
            if(assign)SetBind(chosen);else callback?.Invoke();
        }
        void Assign()
        {
            Ask(L.T("Przypisz skrót"),L.T("Naciśnij klawisz lub kombinację, np. Ctrl + F6. Aby wybrać przycisk myszy, kliknij nim wewnątrz ramki."),L.T("Przypisz"),null);
            binding=true;candidate=null;modCandidate=0;Show("CaptureZone",true);
            Btn("Accept").IsEnabled=false;Text("CaptureText").Text=L.T("Czekam na klawisz lub kliknięcie…");
            Get<Border>("CaptureZone").Focus();
        }
        void Candidate(Shortcut b)
        {
            modCandidate=0;
            if(!b.Mouse && b.Code==123&&b.Mods==(Keys.Ctrl|Keys.Shift)){
                candidate=null;Btn("Accept").IsEnabled=false;Text("CaptureText").Text=L.T("Skrót awaryjny. Wybierz inny.");return;
            }
            candidate=b;Text("CaptureText").Text=b.ToString();Btn("Accept").IsEnabled=true;
        }
        void CaptureButton(object sender,MouseButtonEventArgs e)
        {
            if(!binding)return;
            int k=e.ChangedButton==MouseButton.Left?1:e.ChangedButton==MouseButton.Right?2:e.ChangedButton==MouseButton.Middle?3:e.ChangedButton==MouseButton.XButton1?4:5;
            Candidate(new Shortcut{Mouse=true,Code=k,Mods=Native.Mods()});e.Handled=true;
        }
        void OnKeyUp(object sender,KeyEventArgs e)
        {
            if(!binding)return;
            int code=KeyInterop.VirtualKeyFromKey(e.Key==Key.System?e.SystemKey:e.Key);
            if(code==modCandidate && modCandidate!=0)Candidate(new Shortcut{Code=code});
            e.Handled=true;
        }
        void OnKeyDown(object sender,KeyEventArgs e)
        {
            var key=e.Key==Key.System?e.SystemKey:e.Key;
            if(Axis.HasEdit){
                if(key==Key.Escape)Axis.AbortEdit();
                e.Handled=true;return;
            }
            if(binding) {
                e.Handled=true;
                if(e.IsRepeat)return;
                int code=KeyInterop.VirtualKeyFromKey(key);
                if(code==0)return;
                if(Keys.Mod(code)!=0){modCandidate=code;Text("CaptureText").Text=Keys.Name(code)+" + …";return;}
                Candidate(new Shortcut{Code=code,Mods=Native.Mods()});return;
            }
            if(dialog) { if(key==Key.Escape && !(e.OriginalSource is ComboBox cb&&cb.IsDropDownOpen)){Dismiss();e.Handled=true;}return; }
            if(Router.Recording!=null||Router.Busy||Router.Waiting)return;
            if(e.IsRepeat)return;
            if(Keyboard.Modifiers==ModifierKeys.Control && key==Key.Tab){SwitchTab(!combining);e.Handled=true;return;}
            if(combining){
                if(Keyboard.Modifiers==ModifierKeys.Control && key==Key.S){SaveSequence();e.Handled=true;}
                else if(key==Key.F1){Help();e.Handled=true;}
                return;
            }
            if(e.OriginalSource is TextBox)return;
            if(Keyboard.Modifiers==ModifierKeys.Control) {
                if(key==Key.S)Save(false);
                else if(key==Key.N)CheckUnsaved(()=>Open(new Macro{Name=NextName()}));
                else if(key==Key.Z)Undo(false);
                else if(key==Key.Y)Undo(true);
                else if(key==Key.A)Axis.Select(0,Current.Duration);
                else return;
            }else if(Keyboard.Modifiers==ModifierKeys.None) {
                if(key==Key.F8)Record();
                else if(key==Key.Space)TogglePreview();
                else if(key==Key.F2)Rename();
                else if(key==Key.F1)Help();
                else if(key==Key.I)Axis.Select(Axis.Head,Math.Max(Axis.Head,Axis.B));
                else if(key==Key.O)Axis.Select(Math.Min(Axis.A,Axis.Head),Axis.Head);
                else if(key==Key.Escape)Axis.Select(0,Current.Duration);
                else return;
            } else return;
            e.Handled=true;
        }
        void Help()
        {
            if(dialog||Router.Busy||Router.Waiting||Router.Recording!=null)return;
            Ask(L.T("KeyTrim  ·  Jak zacząć?"),
                L.T("1. Kliknij Nagraj, potwierdź i wybierz okno. Nagrywanie działa po zminimalizowaniu. Nie wpisuj haseł. F8 kończy nagranie.")+"\n\n"+
                L.T("2. Przeciągnij środek bloku na osi, aby zmienić początek, albo krawędź, aby zmienić trzymanie. Kółko przybliża, Shift z kółkiem przewija.")+"\n\n"+
                L.T("3. Dwuklik otwiera tryb precyzyjny. Odstęp liczy się od początku poprzedniej akcji. Przerwa na osi liczy się od puszczenia poprzedniego przycisku na tej ścieżce. Kliknij liczbę ms, wpisz czas i naciśnij Enter.")+"\n\n"+
                L.T("4. Przeciągnij po pasku klawiszy i kliknij Przytnij. Ctrl + Z cofa zmianę. Spacja pokazuje podgląd. Odtwórz wykonuje rzeczywiste akcje. Esc przerywa.")+"\n\n"+
                L.T("5. Zapisz, przypisz skrót i włącz go. Puść skrót, aby uruchomić całe makro. Ctrl + Shift + F12 wyłącza wszystkie skróty. Po restarcie włącz je ponownie."),
                L.T("Rozumiem"),null,false);
            Show("Legal",true);
        }
        void Legal()
        {
            using(var terms=new System.IO.StreamReader(Program.Resource("LICENSE.txt")))
                Ask(L.T("Licencja i prywatność"),L.Rules()+"\n\n"+terms.ReadToEnd(),L.T("Zamknij"),null,false);
        }
        void Closing(object sender,CancelEventArgs e)
        {
            if(allowClose)return;
            if(Router.Recording!=null){e.Cancel=true;StopCapture();return;}
            if(Router.Waiting||Router.Busy){e.Cancel=true;CancelTransport();return;}
            if(dialog){Dismiss();e.Cancel=true;return;}
            EndName(true);
            if(dirty&&Current.Events.Count>0) {
                e.Cancel=true;CheckUnsaved(()=>{allowClose=true;Window.Close();});
            }
        }
    }
}
