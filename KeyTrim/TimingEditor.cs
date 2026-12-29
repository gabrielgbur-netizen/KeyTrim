using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using static KeyTrim.L;

namespace KeyTrim
{
    sealed partial class Editor
    {
        sealed class Revision
        {
            public List<Hit> Events;
            public PointerOrigin Origin;
            public SequencePlan Plan;
            public int Duration,Row,Start,End,Cursor,Anchor;
            public double Span,Offset;
            public bool ByKey;
        }
        Revision Snapshot()=> new Revision {
            Events=Current.Events,Origin=Current.Origin,Plan=Current.Plan,Duration=Current.Duration,Start=Axis.A,End=Axis.B,Cursor=Axis.Head,
            Span=Axis.IsZoomed?Axis.VisibleMs:0,Offset=Axis.ViewStart,ByKey=rangeByKey,Anchor=rangeAnchor,
            Row=precise?timingIndex:rows.SelectedIndex
        };
        bool precise,updatingFields;
        int timingIndex=-1;
        string timeSource="StartMs";
        TextBox[] times;
        Retiming draft;
        TextBox TimeField(string name)=>Get<TextBox>(name);
        void InitTiming()
        {
            times=new[]{"StartMs","DelayMs","RestMs","HoldMs"}.Select(TimeField).ToArray();
            foreach(var field in times) {
                field.TextChanged+=(s,e)=>ParseTiming(field);
                field.GotKeyboardFocus+=(s,e)=>field.SelectAll();
                field.PreviewMouseLeftButtonDown+=(s,e)=>{
                    if(!field.IsKeyboardFocusWithin){field.Focus();field.SelectAll();e.Handled=true;}
                };
                field.PreviewKeyDown+=(s,e)=>{
                    if(e.Key==Key.Enter){ApplyExact();e.Handled=true;}
                    if(e.Key==Key.Escape){BindTiming(timingIndex);Axis.Focus();Notice(T("Anulowano edycję."));e.Handled=true;}
                    if(e.Key==Key.Up||e.Key==Key.Down) {
                        if(int.TryParse(field.Text,out var n)) {
                            n+=(e.Key==Key.Up?1:-1)*(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?10:1);
                            field.Text=Math.Max(field.Name=="RestMs"?-Retiming.Limit:0,n).ToString();
                            field.SelectAll();
                        }
                        e.Handled=true;
                    }
                };
            }
            Action("Precision",()=>{if(precise)HideTiming();else ShowTiming(rows.SelectedIndex,false);});
            Action("CloseTiming",HideTiming);
            Action("ApplyTiming",ApplyExact);
            Action("BackStep",()=>Jump(-1));Action("NextStep",()=>Jump(1));
            Axis.EditExact=ShowTiming;
            Axis.Edited=ApplyRetiming;
            Axis.OnDragUpdate=ed=>{
                if(ed==null){BindTiming(timingIndex);Notice(T("Anulowano edycję."));return;}
                if(precise)DisplayTimes(ed);
                Notice(T("Początek {0} ms   ·   Odstęp {1} ms   ·   Trzymanie {2} ms   ·   Esc anuluje",ed.Start,ed.Gap,ed.Hold));
            };
            Window.Deactivated+=(s,e)=>Axis.AbortEdit();
        }
        void LayoutTiming()
        {
            Show("PreciseBar",precise);
            Get<RowDefinition>("TimingRow").Height=new GridLength(precise?82:17);
            Btn("Precision").Background=Ink.B(precise?"#333E1C":"#262930");
            Btn("Precision").Foreground=Ink.B(precise?Ink.Lime:"#CFD1D8");
            Btn("Precision").BorderBrush=Ink.B(precise?"#768B32":"#393B45");
            Resize(Window.ActualWidth>0?Window.ActualWidth:Window.Width,Window.ActualHeight>0?Window.ActualHeight:Window.Height);
        }
        int FindButton(int start,int direction)
        {
            for(int i=start;i>=0&&i<steps.Count;i+=direction)if(steps[i].Hit.Down)return i;
            return -1;
        }
        void ShowTiming(int index,bool rest)
        {
            StopPreview();
            if(index<0||index>=steps.Count||!steps[index].Hit.Down){
                index=steps.FindIndex(s=>s.Hit.Down && s.End>=Axis.Head);
                if(index<0)index=steps.FindLastIndex(s=>s.Hit.Down);
            }
            if(index<0)return;
            precise=true;LayoutTiming();BindTiming(index);
            rows.SelectedIndex=index;rows.ScrollIntoView(steps[index]);
            Axis.Reveal(steps[index].Start);
            var focus=TimeField(rest?"RestMs":"StartMs");focus.Focus();focus.SelectAll();
            Notice(rest?T("Przerwa od zwolnienia poprzedniego przycisku. Enter zatwierdza."):T("Początek przesuwa jeden przycisk. Odstęp i przerwa przesuwają też następne akcje."));
        }
        void Jump(int direction)
        {
            if(Btn("ApplyTiming").IsEnabled)ApplyExact();
            int next=FindButton(timingIndex+direction,direction);
            if(next>=0)ShowTiming(next,false);
        }
        void HideTiming()
        {
            precise=false;timingIndex=-1;draft=null;Axis.ActivePress=-1;LayoutTiming();Axis.InvalidateVisual();
            Axis.Focus();Notice(T("Przeciągnij środek przycisku lub jego krawędź. Kliknij liczbę ms, aby zmienić przerwę."));
        }
        void BindTiming(int index)
        {
            if(!precise)return;
            if(index<0||index>=steps.Count||!steps[index].Hit.Down)index=FindButton(0,1);
            if(index<0){HideTiming();return;}
            timingIndex=index;timeSource="StartMs";draft=null;
            Axis.ActivePress=timingIndex;Axis.InvalidateVisual();
            Btn("BackStep").IsEnabled=FindButton(index-1,-1)>=0;
            Btn("NextStep").IsEnabled=FindButton(index+1,1)>=0;
            DisplayTimes(new Retiming(steps,index));
            Btn("ApplyTiming").IsEnabled=false;
        }
        void DisplayTimes(Retiming edit,TextBox except=null)
        {
            updatingFields=true;
            var name=Text("TimingName");
            name.Text=edit.Step.Title;name.ToolTip=name.Text;
            name.Foreground=Ink.B(edit.Step.IsMouse?Ink.Purple:Ink.Lime);
            int[] values={edit.Start,edit.Gap,edit.Rest,edit.Hold};
            for(int i=0;i<times.Length;i++) {
                if(times[i]!=except)times[i].Text=values[i].ToString(CultureInfo.InvariantCulture);
                times[i].BorderBrush=Ink.B("#3B3E45");
            }
            updatingFields=false;
        }
        void ParseTiming(TextBox field)
        {
            if(updatingFields||!precise||timingIndex<0||timingIndex>=steps.Count)return;
            if(field.Name!="HoldMs") timeSource=field.Name;
            draft=null;Btn("ApplyTiming").IsEnabled=false;
            var input=TimeField(timeSource);
            var hold=TimeField("HoldMs");
            int value,ms;
            if(!int.TryParse(input.Text,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value)||
                Math.Abs((long)value)>Retiming.Limit||(timeSource!="RestMs"&&value<0)) {
                input.BorderBrush=Ink.B("#FF7588");Notice(T("Wpisz czas w pełnych milisekundach."),true);return;
            }
            if(!int.TryParse(hold.Text,NumberStyles.None,CultureInfo.InvariantCulture,out ms)||ms>Retiming.Limit) {
                hold.BorderBrush=Ink.B("#FF7588");Notice(T("Czas trzymania musi być liczbą od 0 do 36 000 000 ms."),true);return;
            }
            var candidate=new Retiming(steps,timingIndex);
            int start=value;
            if(timeSource=="DelayMs")start+=candidate.Previous;
            if(timeSource=="RestMs")start+=candidate.PreviousButton?.End??0;
            var error=candidate.SetExact(start,ms,timeSource!="StartMs",Current.Duration,timeSource=="RestMs");
            if(error!=null){field.BorderBrush=Ink.B("#FF7588");Notice(error,true);return;}
            draft=candidate;DisplayTimes(candidate,field);
            Btn("ApplyTiming").IsEnabled=draft.Modified;
            Notice(draft.Ripple?T("Zmieni się też czas kolejnych akcji. Enter zatwierdza, Esc anuluje."):T("Enter zatwierdza, Esc anuluje. Strzałki zmieniają czas o 1 ms, z Shiftem o 10 ms."));
        }
        void ApplyExact()
        {
            if(draft==null||!draft.Modified)return;
            var pending=draft;draft=null;ApplyRetiming(pending);Axis.Focus();
        }
        void ApplyRetiming(Retiming change)
        {
            if(!change.Modified||dialog||Router.Busy||Router.Waiting||Router.Recording!=null)return;
            var before=Snapshot();
            bool whole=before.Start==0 && before.End==before.Duration;
            bool single=rangeByKey&&rangeAnchor==change.Step.Index && rows.SelectedIndex==change.Step.Index;
            Macro updated;
            Hit first;
            try {updated=change.Apply(Current,out first);}
            catch(InvalidOperationException ex){Notice(ex.Message,true);BindTiming(timingIndex);return;}
            undo.Push(before);redo.Clear();Current=updated;Changed();
            Refresh(true,first);
            int index=steps.FindIndex(s=>s.Hit==first);
            if(index<0)return;
            var s=steps[index];
            if(!whole&&single) {
                Axis.A=s.Start;Axis.B=s.End;rangeByKey=true;rangeAnchor=index;
            }else if(!whole) {
                Axis.A=Math.Min(before.Start,Current.Duration);
                Axis.B=before.End==before.Duration?Current.Duration:Math.Min(before.End,Current.Duration);
            }
            rows.SelectedIndex=index;rows.ScrollIntoView(s);
            Axis.SelectedButton=index;
            Axis.Head=s.Start;
            if(Axis.IsZoomed && change.Start==change.Step.Start && change.End!=change.Step.End)Axis.Reveal(s.End);
            else Axis.Reveal(s.Start);
            UpdateSelection();BindTiming(index);
            Notice(T("{0}   ·   Początek {1} ms   ·   Trzymanie {2} ms   ·   Ctrl + Z cofa zmianę",s.Title,s.Start,s.Hold));
        }
    }
}
