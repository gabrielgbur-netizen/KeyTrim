using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using static KeyTrim.L;

namespace KeyTrim
{
    [DataContract]
    sealed class SequencePart
    {
        [DataMember] public string Source;
        [DataMember] public int Count;
    }

    // The recipe is optional. Playback always uses the independent, editable
    // snapshot of the events, even when a source has since been deleted.
    [DataContract]
    sealed class SequencePlan
    {
        public const int MaxEvents=250000,MaxRepeat=9999,MaxPause=3600000;
        [DataMember] public List<SequencePart> Parts=new List<SequencePart>();
        [DataMember] public int Pause;
        public static string Key(Macro m)=>m.Id??"sample";
        public string Check(Dictionary<string,Macro> sources,out int duration,out int count)
        {
            duration=0;count=0;
            if(Parts.Count==0)return T("Dodaj co najmniej jedno nagranie.");
            if(Pause<0||Pause>MaxPause)return T("Wpisz przerwę od 0 do 3 600 000 ms.");
            long ms=0,events=0;
            foreach(var p in Parts) {
                if(p.Source==null||!sources.TryGetValue(p.Source,out var m)||m.Events.Count==0)
                    return T("Brakuje nagrania. Wybierz inne lub usuń ten wiersz.");
                if(p.Count<1||p.Count>MaxRepeat)return T("Wpisz od 1 do 9999 powtórzeń.");
                if(m.Duration<0||m.Duration>Retiming.Limit)return T("Nieprawidłowy czas nagrania.");
                events+=(long)m.Events.Count*p.Count;
                ms+=(long)m.Duration*p.Count;
                count+=p.Count;
                if(events>MaxEvents||ms+(long)(count-1)*Pause>Retiming.Limit)
                    return T("Skróć sekwencję. Limit wynosi 10 godzin lub 250 000 zdarzeń.");
            }
            duration=(int)(ms+(long)(count-1)*Pause);
            return null;
        }
        public Macro Build(string name,Dictionary<string,Macro> sources)
        {
            var reason=Check(sources,out var duration,out var count);
            if(reason!=null)throw new InvalidOperationException(reason);
            var result=new Macro{Name=name,Duration=duration,Plan=this};
            int offset=0,done=0;
            foreach(var part in Parts) {
                var clip=sources[part.Source];
                // Close any held keys or mouse buttons before the next iteration.
                var copy=Editing.Slice(clip,0,clip.Duration);
                if(result.Origin==null)result.Origin=PointerOrigin.For(copy);
                for(int i=0;i<part.Count;i++) {
                    if(done++!=0)offset+=Pause;
                    foreach(var h in copy.Events)result.Events.Add(h.At(h.T+offset));
                    offset+=clip.Duration;
                }
            }
            return result;
        }
    }
}
