using System;
using System.Collections.Generic;
using System.Globalization;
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
        sealed class Clip
        {
            public string Source;
            public string Count="1";
            public TextBlock Time;
            public TextBox Number;
        }
        bool combining,initializedClips,playingSequence,renderingClips;
        string loadedPlan;
        readonly List<Clip> clips=new List<Clip>();
        readonly string[] clipColors={Ink.Lime,Ink.Purple,"#6DDDE4","#FFBD79"};
        TextBox ClipName=>Get<TextBox>("ClipName");
        TextBox ClipPause=>Get<TextBox>("ClipPause");
        IEnumerable<Macro> Sources(){
            foreach(var m in library)yield return m;
            if(!options.HideSample)yield return sample;
        }
        void InitSequence()
        {
            Action("CreateTab",()=>SwitchTab(false));
            Action("CombineTab",()=>SwitchTab(true));
            Action("AddClip",()=>AddClip());
            Action("ClearClips",()=>{
                if(clips.Count==0)return;
                Ask(T("Wyczyścić kolejkę?"),T("Zapisane makra pozostaną w bibliotece."),T("Wyczyść"),()=>{
                    clips.Clear();ClipPause.Text="0";ClipName.Text=NextSequenceName();DrawClips();
                });
            });
            Action("SaveSequence",SaveSequence);
            Action("PlaySequence",PlaySequence);
            ClipPause.TextChanged+=(s,e)=>UpdateSequence();
            ClipName.TextChanged+=(s,e)=>UpdateSequence();
            ColorTabs();
        }
        void ColorTabs()
        {
            foreach(var b in new[]{Btn("CreateTab"),Btn("CombineTab")}){
                bool active=(b.Name=="CombineTab")==combining;
                b.Background=Ink.B(active?"#2D341D":"#16171C");
                b.Foreground=Ink.B(active?Ink.Lime:"#BBC0CC");
                b.BorderBrush=Ink.B(active?"#4E592D":"#16171C");
            }
        }
        string NextSequenceName(){
            int i=1;
            while(library.Any(m=>m.Name==T("Sekwencja {0}",i)))i++;
            return T("Sekwencja {0}",i);
        }
        void SwitchTab(bool combine)
        {
            if(dialog||Router.Busy||Router.Waiting||Router.Recording!=null||combine==combining)return;
            StopPreview();Axis.AbortEdit();EndName(true);Keyboard.ClearFocus();
            combining=combine;ColorTabs();
            Show("Workspace",!combine);Show("SequenceArea",combine);
            LibraryPanel();
            if(!combine){Btn("Export").IsEnabled=Current.Events.Count>0;Axis.InvalidateVisual();Axis.Focus();return;}
            if(Current.Plan?.Parts!=null&&Current.Id!=null&&loadedPlan!=Current.Id) {
                renderingClips=true;
                loadedPlan=Current.Id;
                clips.Clear();
                foreach(var p in Current.Plan.Parts)clips.Add(new Clip{Source=p.Source,Count=p.Count.ToString()});
                ClipName.Text=NextSequenceName();ClipPause.Text=Current.Plan.Pause.ToString();initializedClips=true;
                renderingClips=false;
            }else if(!initializedClips){
                initializedClips=true;ClipName.Text=NextSequenceName();
                var m=library.FirstOrDefault(x=>x.Id==Current.Id)??library.FirstOrDefault();
                if(m!=null)clips.Add(new Clip{Source=m.Id});
            }
            DrawClips();
        }
        void SequenceNotice(string s,bool error=false)
        {
            var label=Text("ClipNote");label.Text=s;label.ToolTip=s;
            label.Foreground=Ink.B(error?"#FF939E":"#B4B6C2");
            Get<System.Windows.Shapes.Ellipse>("ClipDot").Fill=Ink.B(error?"#FF626F":Ink.Lime);
        }
        void AddClip(Macro choice=null)
        {
            var item=choice??Sources().FirstOrDefault(m=>!clips.Any(c=>c.Source==SequencePlan.Key(m)))??Sources().FirstOrDefault();
            if(item==null)return;
            clips.Add(new Clip{Source=SequencePlan.Key(item)});
            DrawClips();Get<ScrollViewer>("ClipScroll").ScrollToBottom();
        }
        void ShiftClip(int index,int direction)
        {
            var item=clips[index];int next=index+direction;
            if(next<0||next>=clips.Count)return;
            clips.RemoveAt(index);clips.Insert(next,item);DrawClips();
            item.Number.BringIntoView();
        }
        static int ValueOf(string v)=>int.TryParse(v,NumberStyles.None,CultureInfo.InvariantCulture,out int n)?n:-1;
        SequencePlan MakePlan()=>new SequencePlan{Pause=ValueOf(ClipPause.Text),
            Parts=clips.Select(c=>new SequencePart{Source=c.Source,Count=ValueOf(c.Count)}).ToList()};
        void DrawClips()
        {
            renderingClips=true;
            var panel=Get<StackPanel>("ClipList");panel.Children.Clear();
            var items=Sources().ToArray();
            var names=items.Select(m=>m.Name+"   ·   "+Fmt.Sec(m.Duration)).ToArray();
            Btn("AddClip").IsEnabled=items.Length>0;
            Btn("ClearClips").IsEnabled=clips.Count>0;
            Text("ClipCount").Text=clips.Count.ToString();
            Show("NoClips",clips.Count==0);
            Text("NoClips").Text=items.Length==0?T("Najpierw nagraj i zapisz makro w zakładce Tworzenie."):T("Dodaj nagranie przyciskiem „+ Dodaj makro” lub kliknij je w bibliotece.");
            for(int i=0;i<clips.Count;i++){
                int k=i;var clip=clips[i];
                var row=new Grid{Margin=new Thickness(17,0,22,0),Height=63};
                foreach(int w in new[]{40,0,145,111,105})row.ColumnDefinitions.Add(new ColumnDefinition{Width=w==0?new GridLength(1,GridUnitType.Star):new GridLength(w)});
                void Place(UIElement ui,int column){Grid.SetColumn(ui,column);row.Children.Add(ui);}
                var accent=clipColors[i%clipColors.Length];
                Place(new TextBlock{Text=(i+1).ToString("00"),FontFamily=new FontFamily("Consolas"),FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=Ink.B(accent),VerticalAlignment=VerticalAlignment.Center},0);
                var select=new ComboBox{ItemsSource=names,SelectedIndex=Array.FindIndex(items,m=>SequencePlan.Key(m)==clip.Source),VerticalAlignment=VerticalAlignment.Center};
                select.SelectionChanged+=(sender,e)=>{
                    if(select.SelectedIndex<0||renderingClips)return;
                    clip.Source=SequencePlan.Key(items[select.SelectedIndex]);UpdateSequence();
                };
                Place(select,1);
                var number=clip.Number=new TextBox{Text=clip.Count,TextAlignment=TextAlignment.Center,MaxLength=4,Width=55,Height=34,Padding=new Thickness(3,0,3,0),FontFamily=new FontFamily("Consolas"),FontSize=14,ToolTip=T("Wpisz od 1 do 9999 powtórzeń.")};
                number.TextChanged+=(sender,e)=>{clip.Count=number.Text;UpdateSequence();};
                void Adjust(int d){number.Text=Math.Min(SequencePlan.MaxRepeat,Math.Max(1,ValueOf(number.Text)+d)).ToString();}
                number.PreviewKeyDown+=(sender,e)=>{if(e.Key==Key.Up||e.Key==Key.Down){Adjust(e.Key==Key.Up?1:-1);e.Handled=true;}};
                Button Mini(string symbol,string tooltip,Action callback,bool enabled=true){
                    var b=new Button{Content=symbol,FontSize=17,Style=(Style)Window.FindResource("IconBtn"),ToolTip=T(tooltip),IsEnabled=enabled};
                    b.Click+=(sender,e)=>callback();return b;
                }
                var count=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                count.Children.Add(Mini("−","Mniej powtórzeń",()=>Adjust(-1)));count.Children.Add(number);count.Children.Add(Mini("+","Więcej powtórzeń",()=>Adjust(1)));
                Place(count,2);
                clip.Time=new TextBlock{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,FontFamily=new FontFamily("Consolas"),FontSize=13,Foreground=Ink.B("#CBCDD7")};
                Place(clip.Time,3);
                var edit=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
                edit.Children.Add(Mini("↑","Przenieś wyżej",()=>ShiftClip(k,-1),k>0));
                edit.Children.Add(Mini("↓","Przenieś niżej",()=>ShiftClip(k,1),k<clips.Count-1));
                var del=Mini("×","Usuń z kolejki",()=>{clips.RemoveAt(k);DrawClips();});del.Foreground=Ink.B("#FA94A0");edit.Children.Add(del);
                Place(edit,4);
                panel.Children.Add(new Border{BorderBrush=Ink.B("#2C2E36"),BorderThickness=new Thickness(0,0,0,1),Child=row});
            }
            renderingClips=false;UpdateSequence();
        }
        void UpdateSequence()
        {
            if(!combining||renderingClips)return;
            var sources=Sources().ToDictionary(SequencePlan.Key);
            var plan=MakePlan();var reason=plan.Check(sources,out int duration,out int times);
            var track=Get<Grid>("ClipTrack");track.ColumnDefinitions.Clear();track.Children.Clear();
            ClipPause.BorderBrush=Ink.B(plan.Pause>=0&&plan.Pause<=SequencePlan.MaxPause?"#34363E":"#FA7280");
            for(int i=0;i<clips.Count;i++){
                var clip=clips[i];var p=plan.Parts[i];
                if(clip.Time==null)continue;
                bool valid=p.Count>0&&p.Count<=SequencePlan.MaxRepeat;
                clip.Number.BorderBrush=Ink.B(valid?"#34363E":"#FA7280");
                if(!valid||!sources.TryGetValue(p.Source,out var m)){clip.Time.Text="—";continue;}
                long total=(long)m.Duration*p.Count;
                clip.Time.Text=total>Retiming.Limit?"—":Fmt.Time((int)total);
                if(reason!=null)continue;
                var color=clipColors[i%clipColors.Length];
                track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(Math.Max(1,total),GridUnitType.Star)});
                string title=m.Name+"  ×"+p.Count;
                var block=new Border{Margin=new Thickness(0,0,2,0),Background=Ink.B("#24"+color.Substring(1)),BorderBrush=Ink.B("#90"+color.Substring(1)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),ClipToBounds=true,ToolTip=title+"  ·  "+clip.Time.Text,
                    Child=new TextBlock{Text=title,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(9,0,8,0),FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=Ink.B(color)}};
                Grid.SetColumn(block,i);track.Children.Add(block);
            }
            if(reason!=null)track.Children.Add(new Border{Background=Ink.B("#121318"),CornerRadius=new CornerRadius(6)});
            Text("ClipTotal").Text=reason==null?T("Odtworzenia  ·  {0}",times):"—";
            Text("SequenceTime").Text=reason==null?Fmt.Time(duration):"00:00.000";
            Btn("PlaySequence").IsEnabled=reason==null;
            Btn("Export").IsEnabled=reason==null;
            if(reason==null&&string.IsNullOrWhiteSpace(ClipName.Text))reason=T("Wpisz nazwę nowego makra.");
            Btn("SaveSequence").IsEnabled=reason==null;
            SequenceNotice(reason??T("Każdy wiersz zostanie wykonany po kolei. Zapis utworzy osobne makro."),reason!=null&&clips.Count!=0);
        }
        Macro Compose()
        {
            var plan=MakePlan();
            try{return plan.Build(ClipName.Text.Trim(),Sources().ToDictionary(SequencePlan.Key));}
            catch(Exception e){SequenceNotice(e.GetBaseException().Message,true);return null;}
        }
        void SaveSequence()
        {
            if(!combining||!Btn("SaveSequence").IsEnabled||dialog||Router.Waiting||Router.Busy)return;
            var result=Compose();if(result==null)return;
            string proposed=result.Name;
            int seq=2;
            while(library.Any(m=>m.Name==result.Name))result.Name=proposed.Substring(0,Math.Min(45,proposed.Length))+" ("+(seq++)+")";
            result.Id=Guid.NewGuid().ToString("N");
            try{store.Save(result);}catch(Exception e){SequenceNotice(T("Błąd zapisu. ")+e.Message,true);return;}
            library.Insert(0,result);loadedPlan=result.Id;ClipName.Text=NextSequenceName();
            if(dirty&&Current.Events.Count>0){
                LibraryPanel();DrawClips();Notice(T("Zapisano „")+result.Name+T("” na tym komputerze."));return;
            }
            SwitchTab(false);Open(result);Notice(T("Zapisano „")+result.Name+T("” na tym komputerze."));
        }
        void PlaySequence()
        {
            if(!combining||!Btn("PlaySequence").IsEnabled||dialog||Router.Waiting||Router.Busy)return;
            var macro=Compose();if(macro==null)return;
            Prepare(false,macro,true);
        }
    }
}
