using System;
using System.Collections.Generic;
using System.Linq;

namespace KeyTrim
{
    enum Grip { None, Body, Left, Right }

    // One edit describes exactly one physical press, including typematic events.
    // The preview never mutates the macro. Only Apply builds a new event list.
    sealed class Retiming
    {
        public const int Limit=36000000;
        public readonly Step Step;
        readonly IList<Step> steps;
        public readonly int MinStart, MaxEnd;
        public int Start {get; private set;}
        public int End {get; private set;}
        public int Hold=>End-Start;
        public bool Ripple {get;private set;}
        public bool Modified=>Step.Start!=Start||Step.End!=End;
        public int Previous=>Step.Index==0 ? 0 : steps[Step.Index-1].Start;
        public readonly Step PreviousButton;
        public int Rest=>Start-(PreviousButton?.End??0);
        public int Gap {
            get {
                if(Ripple)return Start-Previous;
                // Locate the insertion point after a move, with a stable tie break.
                int lo=0,hi=steps.Count;
                while(lo<hi){
                    int j=(lo+hi)/2;
                    if(steps[j].Start<Start || (steps[j].Start==Start && j<Step.Index))lo=j+1;
                    else hi=j;
                }
                int i=lo-1;
                if(i==Step.Index)i--;
                return Start-(i>=0?steps[i].Start:0);
            }
        }
        public Retiming(IList<Step> list,int index)
        {
            steps=list; Step=list[index];
            if(!Step.Hit.Down)throw new ArgumentException(L.T("Wybierz klawisz lub przycisk myszy."));
            Start=Step.Start;End=Step.End;MaxEnd=Limit;
            for(int j=index-1;j>=0;j--) {
                if(!list[j].Hit.Down || list[j].IsMouse!=Step.IsMouse)continue;
                if(PreviousButton==null)PreviousButton=list[j];
                if(list[j].Hit.Id==Step.Hit.Id){MinStart=list[j].End;break;}
            }
            for(int j=index+1;j<list.Count;j++)
                if(list[j].Hit.Down && list[j].Hit.Id==Step.Hit.Id){MaxEnd=list[j].Start;break;}
        }
        static int Within(long t,int min,int max)=>(int)Math.Min(max,Math.Max(min,t));
        public void Drag(Grip grip,int delta)
        {
            Ripple=false;Start=Step.Start;End=Step.End;
            int minimum=Math.Min(1,Step.Hold);
            if(grip==Grip.Body) {
                Start=Within((long)Step.Start+delta,MinStart,MaxEnd-Step.Hold);
                End=Start+Step.Hold;
            } else if(grip==Grip.Left) Start=Within((long)Step.Start+delta,MinStart,End-minimum);
            else if(grip==Grip.Right) End=Within((long)Step.End+delta,Start+minimum,MaxEnd);
        }
        // Editing the interval moves all later presses as a group. Editing the
        // absolute start moves only the selected press, even across other keys.
        public string SetExact(int start,int hold,bool byGap,int duration,bool rest=false)
        {
            if(start<0||hold<0||start>Limit||hold>Limit-start)return L.T("Podaj poprawny czas od 0 do 36 000 000 ms.");
            int delta=start-Step.Start;
            byGap=byGap&&delta!=0;
            if(byGap && start<(rest?PreviousButton?.Start??0:Previous))return L.T("Początek wypada przed poprzednim przyciskiem.");
            if(byGap && duration+delta>Limit)return L.T("Po przesunięciu nagranie przekroczyłoby 10 godzin.");
            if(start<MinStart)return L.T("Ten sam przycisk jest już wciśnięty do ")+MinStart+" ms.";
            int upper=MaxEnd==Limit?Limit:MaxEnd+(byGap?delta:0);
            if(start+hold>upper)return L.T("Kolejne wciśnięcie tego przycisku zaczyna się w ")+upper+" ms.";
            // A negative interval delta must not slide another button under its
            // own preceding hold. Ties are valid: release precedes the new press.
            if(byGap && delta<0) {
                var ends=new Dictionary<int,int>();
                for(int i=0;i<Step.Index;i++)if(steps[i].Hit.Down)ends[steps[i].Hit.Id]=steps[i].End;
                for(int j=Step.Index+1;j<steps.Count&&ends.Count!=0;j++) {
                    var next=steps[j];
                    if(!next.Hit.Down||!ends.TryGetValue(next.Hit.Id,out int end))continue;
                    if(end>next.Start+delta) return L.T("Za krótki odstęp. Dwa wciśnięcia „")+next.Title+L.T("” nałożyłyby się.");
                    ends.Remove(next.Hit.Id);
                }
            }
            Start=start;End=start+hold;Ripple=byGap;return null;
        }
        public Macro Apply(Macro source,out Hit newDown)
        {
            if(!Modified){newDown=Step.Hit;return source;}
            int delta=Start-Step.Start;
            var result=source.Copy();
            result.Plan=null;
            var events=result.Events;
            newDown=null;
            bool found=false,closed=false;
            var openBefore=new HashSet<int>();
            for(int i=0;i<events.Count;i++) {
                Hit h=events[i];
                if(!found) {
                    if(h!=Step.Hit) {
                        if(Ripple){if(h.Down)openBefore.Add(h.Id);else if(h.Up)openBefore.Remove(h.Id);}
                        continue;
                    }
                    found=true;
                    newDown=events[i]=h.At(Start);
                    continue;
                }
                if(!closed && h.Id==Step.Hit.Id && (h.Down||h.Up)) {
                    if(h.Up) {events[i]=h.At(End);closed=true;}
                    else {
                        // Keep repeat positions proportional when stretching. The
                        // original number of repeat key-downs stays unchanged.
                        int relative=Step.Hold==0?0:(int)Math.Round((h.T-Step.Start)*(double)Hold/Step.Hold);
                        events[i]=h.At(Start+relative);
                    }
                } else if(Ripple) {
                    if((h.Down||h.Up)&&openBefore.Contains(h.Id)){
                        if(h.Up)openBefore.Remove(h.Id);
                    } else events[i]=h.At(h.T+delta);
                }
            }
            if(!found||!closed)throw new InvalidOperationException(L.T("Brak pasującego zwolnienia przycisku."));
            // OrderBy is stable. This matters when a key is released and pressed
            // again on the same millisecond, and for zero-length taps.
            result.Events=events.OrderBy(h=>h.T).ToList();
            int last=result.Events[result.Events.Count-1].T;
            int before=source.Events[source.Events.Count-1].T;
            int length=source.Duration+(Ripple?delta:0);
            if(before==source.Duration)length=last;
            result.Duration=Math.Max(last,length);
            return result;
        }
    }
}
