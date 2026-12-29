using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using static KeyTrim.L;

namespace KeyTrim
{
    sealed partial class Editor
    {
        Preferences options;
        string configPath;
        Action translate;
        void InitSettings(string path)
        {
            configPath=path;options=Preferences.Load(path);Use(options.Language);
            translate=L.Bind(Window);
            Get<ComboBox>("AppLanguage").ItemsSource=L.Names;
            foreach(string k in new[]{"RecordDelay","PlayDelay"})
                Get<ComboBox>(k).ItemsSource=Preferences.Delays.Select(d=>d+" s").ToArray();
            Action("Settings",SettingsDialog);
            Get<ToggleButton>("Motion").Click+=(s,e)=>{options.Motion=Get<ToggleButton>("Motion").IsChecked==true;CursorOptions();Persist();};
            Get<ToggleButton>("ReturnCursor").Click+=(s,e)=>{options.ReturnCursor=Get<ToggleButton>("ReturnCursor").IsChecked==true;Persist();};
            Get<ToggleButton>("SettingsMotion").Click+=(s,e)=>{
                var choice=Get<ComboBox>("ReturnChoice");
                choice.IsEnabled=Get<ToggleButton>("SettingsMotion").IsChecked==true;
                if(!choice.IsEnabled)choice.SelectedIndex=0;
            };
            Action("Snap",()=>{options.Snap=!options.Snap;SetSnap();Persist();});
            ApplySettings();
        }
        void SetSnap()
        {
            Axis.SnapEnabled=options.Snap;
            var b=Btn("Snap");
            b.Foreground=Ink.B(options.Snap?Ink.Lime:"#A5A9B6");
            b.Background=Ink.B(options.Snap?"#333E1C":"#202127");
            b.BorderBrush=Ink.B(options.Snap?"#68772B":"#373944");
            b.ToolTip=(options.Snap?T("Asysta cięcia włączona"):T("Asysta cięcia wyłączona"))+"\n"+T("Przyciąga cięcie do krawędzi przycisku. Alt chwilowo wyłącza asystę.");
        }
        void CursorOptions()
        {
            if(!options.Motion)options.ReturnCursor=false;
            var control=Get<ToggleButton>("ReturnCursor");
            control.IsEnabled=options.Motion;control.IsChecked=options.ReturnCursor;
            Get<Grid>("ReturnRow").Opacity=options.Motion?1:.46;
            Text("ReturnLabel").Text=!options.Motion?T("Włącz ruch kursora"):options.BeforePlay?T("Przed odtworzeniem"):T("Początek nagrania");
        }
        void ApplySettings()
        {
            Use(options.Language);translate();
            sample.Name=T("Powitanie");
            Get<ToggleButton>("Motion").IsChecked=options.Motion;
            CursorOptions();SetSnap();
            Text("PlayHint").Text=T("Start za {0} s   ·   Esc zatrzymuje",options.PlaySeconds);
            Btn("Play").ToolTip=T("Uruchom w aktywnym oknie po {0} s. Esc zatrzymuje odtwarzanie.",options.PlaySeconds);
            Btn("Undo").ToolTip=T("Cofnij zmianę   Ctrl + Z");
            Btn("Redo").ToolTip=T("Ponów zmianę   Ctrl + Y");
        }
        bool Persist()
        {
            try {options.Save(configPath);return true;}
            catch(Exception e){Notice(T("Nie udało się zapisać ustawień. ")+e.Message,true);return false;}
        }
        void SettingsDialog()
        {
            if(dialog||Router.Busy||Router.Waiting||Router.Recording!=null)return;
            Ask(T("Ustawienia"),T("Ustawienia dotyczą tego konta Windows."),T("Zapisz"),SaveSettings);
            Get<ComboBox>("AppLanguage").SelectedIndex=L.Index;
            Get<ComboBox>("RecordDelay").SelectedIndex=Array.IndexOf(Preferences.Delays,options.RecordSeconds);
            Get<ComboBox>("PlayDelay").SelectedIndex=Array.IndexOf(Preferences.Delays,options.PlaySeconds);
            Get<ToggleButton>("SettingsMotion").IsChecked=options.Motion;
            Get<ToggleButton>("ExampleVisible").IsChecked=!options.HideSample;
            Get<ComboBox>("ReturnChoice").ItemsSource=new[]{T("Wyłączony"),T("Początek nagrania"),T("Pozycja sprzed odtwarzania")};
            Get<ComboBox>("ReturnChoice").SelectedIndex=options.ReturnCursor?(options.BeforePlay?2:1):0;
            Get<ComboBox>("ReturnChoice").IsEnabled=options.Motion;
            Show("SettingsArea",true);
        }
        void SaveSettings()
        {
            var snap=Snapshot();
            bool localeChanged=Get<ComboBox>("AppLanguage").SelectedIndex!=L.Index;
            options.Language=L.Codes[Get<ComboBox>("AppLanguage").SelectedIndex];
            options.RecordSeconds=Preferences.Delays[Get<ComboBox>("RecordDelay").SelectedIndex];
            options.PlaySeconds=Preferences.Delays[Get<ComboBox>("PlayDelay").SelectedIndex];
            options.Motion=Get<ToggleButton>("SettingsMotion").IsChecked==true;
            int position=Get<ComboBox>("ReturnChoice").SelectedIndex;
            options.ReturnCursor=position>0;
            if(position>0)options.BeforePlay=position==2;
            options.HideSample=Get<ToggleButton>("ExampleVisible").IsChecked!=true;
            ApplySettings();
            if(options.HideSample&&isSample)OpenDefault();
            else if(localeChanged){
                if(isSample)Current.Name=sample.Name;
                Refresh(true);
                Axis.A=snap.Start;Axis.B=snap.End;Axis.Head=snap.Cursor;Axis.RestoreView(snap.Span,snap.Offset);
                rangeByKey=snap.ByKey;rangeAnchor=snap.Anchor;
                if(snap.Row>=0){rows.SelectedIndex=snap.Row;rows.ScrollIntoView(steps[snap.Row]);BindTiming(snap.Row);}
                UpdateSelection();
            }
            LibraryPanel();
            if(combining)DrawClips();
            if(Persist())Notice(T("Zapisano ustawienia."));
        }
    }
}
