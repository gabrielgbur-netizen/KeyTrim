using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Windows.Input;

namespace KeyTrim
{
    enum Kind { KeyDown, KeyUp, MouseDown, MouseUp, Move, Wheel, Tilt }

    [DataContract]
    sealed class Hit
    {
        [DataMember] public int T;
        [DataMember] public Kind Kind;
        [DataMember] public int Code;
        [DataMember(EmitDefaultValue=false)] public int X, Y, Scan;
        [DataMember(EmitDefaultValue=false)] public bool Ext;
        [DataMember(EmitDefaultValue=false)] public string Text;
        public bool IsKey => Kind == Kind.KeyDown || Kind == Kind.KeyUp;
        public bool Down => Kind == Kind.KeyDown || Kind == Kind.MouseDown;
        public bool Up => Kind == Kind.KeyUp || Kind == Kind.MouseUp;
        public bool Modifier => IsKey && Keys.Mod(Code)!=0;
        public int Id => (IsKey ? 0 : 512) + Code;
        public Hit At(int t) { var h=(Hit)MemberwiseClone(); h.T=t; return h; }
        public Hit Release(int t) { var h=At(t); h.Kind=IsKey ? Kind.KeyUp : Kind.MouseUp; h.Text=null; return h; }
    }

    [DataContract]
    sealed class Shortcut
    {
        [DataMember] public int Code, Mods;
        [DataMember] public bool Mouse;
        public bool Same(Shortcut b) => b!=null && b.Code==Code && b.Mods==Mods && b.Mouse==Mouse;
        public override string ToString() => Keys.Prefix(Mods) + (Mouse ? Keys.Button(Code) : Keys.Name(Code));
    }

    static class Keys
    {
        public const int Ctrl=1, Alt=2, Shift=4, Win=8;
        public static int Mod(int c)
        {
            switch(c) {
                case 16: case 160: case 161: return Shift;
                case 17: case 162: case 163: return Ctrl;
                case 18: case 164: case 165: return Alt;
                case 91: case 92: return Win;
                default: return 0;
            }
        }
        public static string Prefix(int m) =>
            ((m&Ctrl)!=0?"Ctrl + ":"")+((m&Alt)!=0?"Alt + ":"")+((m&Shift)!=0?"Shift + ":"")+((m&Win)!=0?"Win + ":"");
        public static string Button(int c) => c==1?L.T("LPM"):c==2?L.T("PPM"):c==3?L.T("ŚPM"):c==4?L.T("Mysz 4"):L.T("Mysz 5");
        public static string Name(int c)
        {
            if(c>=48 && c<=90) return ((char)c).ToString();
            if(c>=96 && c<106) return "Num "+(c-96);
            if(c>=112 && c<=135) return "F"+(c-111);
            switch(c) {
                case 8:return "Backspace"; case 9:return "Tab"; case 13:return "Enter";
                case 16:case 160:return "Shift";case 161:return L.T("Prawy Shift");
                case 17:case 162:return "Ctrl";case 163:return L.T("Prawy Ctrl");
                case 18:case 164:return "Alt";case 165:return "AltGr";
                case 19:return "Pause";case 20:return "Caps Lock";case 27:return "Esc";
                case 32:return L.T("Spacja");case 33:return "PgUp";case 34:return "PgDn";
                case 35:return "End";case 36:return "Home";case 37:return "←";case 38:return "↑";
                case 39:return "→";case 40:return "↓";case 44:return "PrtSc";case 45:return "Ins";
                case 46:return "Del";case 91:return "Win";case 92:return L.T("Prawy Win");case 93:return "Menu";
                case 106:return "Num *";case 107:return "Num +";case 109:return "Num -";
                case 110:return "Num ,";case 111:return "Num /";case 144:return "Num Lock";case 145:return "Scroll Lock";
                case 186:return ";";case 187:return "=";case 188:return ",";case 189:return "-";
                case 190:return ".";case 191:return "/";case 192:return "\u0060";case 219:return "[";
                case 220:return "\\";case 221:return "]";case 222:return "'";
                default:
                    var key=KeyInterop.KeyFromVirtualKey(c);
                    return key==Key.None ? "VK "+c : key.ToString();
            }
        }
    }

    [DataContract]
    sealed class PointerOrigin
    {
        [DataMember] public int X,Y;
        public static PointerOrigin Read()
        {
            return Native.GetCursorPos(out var p)?new PointerOrigin{X=p.x,Y=p.y}:null;
        }
        public static PointerOrigin For(Macro macro)
        {
            if(macro.Origin!=null&&macro.Events.Any(h=>!h.IsKey))return macro.Origin;
            if(!macro.Events.Any(h=>h.Kind==Kind.Move))return null;
            var first=macro.Events.First(h=>!h.IsKey);
            return new PointerOrigin{X=first.X,Y=first.Y};
        }
        public Hit Move()=>new Hit{Kind=Kind.Move,X=X,Y=Y};
    }

    [DataContract]
    sealed class Macro
    {
        [DataMember] public string Id, Name;
        [DataMember] public Shortcut Bind;
        [DataMember] public int Duration;
        [DataMember(EmitDefaultValue=false)] public PointerOrigin Origin;
        [DataMember(EmitDefaultValue=false)] public SequencePlan Plan;
        [DataMember] public List<Hit> Events=new List<Hit>();
        public Macro Copy() => new Macro { Id=Id, Name=Name, Bind=Bind, Duration=Duration, Origin=Origin, Plan=Plan, Events=new List<Hit>(Events) };
        public static Macro Sample()
        {
            var m=new Macro {Name=L.T("Powitanie"),Duration=2700};
            string chars="hej czesc";
            int[] at={152,384,611,896,1324,1550,1794,2080,2352};
            int[] lengths={127,113,117,158,124,141,126,133,145};
            for(int i=0;i<chars.Length;i++) {
                var h=new Hit { Kind=Kind.KeyDown, Code=char.ToUpperInvariant(chars[i]), T=at[i], Text=chars[i].ToString() };
                m.Events.Add(h);m.Events.Add(h.Release(h.T+lengths[i]));
            }
            return m;
        }
    }

    sealed class Step
    {
        public Hit Hit;
        public int Start => Hit.T;
        public int End, Delay, Index, Count=1;
        public int Hold => Math.Max(0,End-Start);
        public string Title {get;set;}
        public string Symbol, Detail, Action;
        public bool IsMouse => !Hit.IsKey;
        public string Gap => Delay+" ms";
        public string Time => Fmt.Time(Start);
        public string Length => Hold==0&&!Hit.Down ? "—" : (Hold/1000.0).ToString("0.000",L.Culture)+" s";
        public string Hint => Title+"   ·   "+Time+"   ·   "+Gap+L.T(" odstępu")+(Hold>0?"   ·   "+Length+(Hit.Down?L.T(" trzymania"):L.T(" ruchu")):"")+(string.IsNullOrEmpty(Detail)?"":"   ·   "+Detail);
    }

    static class Fmt
    {
        public static string Time(int ms) => string.Format("{0:00}:{1:00}.{2:000}",ms/60000,ms/1000%60,ms%1000);
        public static string Sec(int ms) => (ms/1000.0).ToString("0.00",L.Culture)+" s";
        public static bool Parse(string text, out int ms)
        {
            ms=0; var parts=text.Trim().Replace(',','.').Split(':');
            int mins=0; decimal s;
            if(parts.Length>2 || (parts.Length==2 && !int.TryParse(parts[0],NumberStyles.None,CultureInfo.InvariantCulture,out mins))) return false;
            if(!decimal.TryParse(parts[parts.Length-1],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out s) || s>36000 || mins>600) return false;
            if(parts.Length==2 && s>=60) return false;
            ms=mins*60000+(int)Math.Round(1000*s);return true;
        }
    }

    static class Editing
    {
        public static List<Step> Describe(Macro m)
        {
            var list=new List<Step>();
            var held=new Dictionary<int,Step>();
            Step motion=null;
            foreach(var h in m.Events) {
                Step st;
                if(h.Up) {
                    if(held.TryGetValue(h.Id,out st)) { st.End=h.T;held.Remove(h.Id); }
                    continue;
                }
                if(h.Down && held.TryGetValue(h.Id,out var repeat)) {
                    repeat.Count++;
                    continue;
                }
                if(h.Kind==Kind.Move && motion!=null && h.T-motion.End<=120 && h.T-motion.Start<500) {
                    motion.End=h.T;motion.Count++; motion.Detail=L.T("Do ")+h.X+", "+h.Y;continue;
                }
                motion=null;
                st=new Step { Hit=h, End=h.T, Index=list.Count, Delay=h.T-(list.Count>0?list[list.Count-1].Start:0) };
                if(h.IsKey) {
                    int mods=0;
                    foreach(var k in held.Values) if(k.Hit.IsKey) mods|=Keys.Mod(k.Hit.Code);
                    mods &= ~Keys.Mod(h.Code);
                    st.Title=Keys.Prefix(mods)+Keys.Name(h.Code);
                    st.Symbol=string.IsNullOrEmpty(h.Text) ? Keys.Name(h.Code) : h.Text==" "?"␣":h.Text;
                    st.Action=L.T("Klawisz");
                } else {
                    st.Detail=h.X+", "+h.Y;
                    if(h.Kind==Kind.Move) {
                        motion=st; st.Title=L.T("Ruch kursora");st.Symbol=L.T("Ruch");st.Action=L.T("Ruch");
                    } else if(h.Kind==Kind.MouseDown) {
                        st.Title=st.Symbol=Keys.Button(h.Code);st.Action=L.T("Kliknięcie");
                    } else {
                        st.Symbol=h.Kind==Kind.Wheel?(h.Code>0?"↑":"↓"):(h.Code>0?"→":"←");
                        st.Title=L.T("Rolka ")+st.Symbol;st.Action=L.T("Przewijanie"); st.Detail=h.Code.ToString();
                    }
                }
                if(h.Down) held[h.Id]=st;
                list.Add(st);
            }
            foreach(var k in held.Values) k.End=m.Duration;
            return list;
        }

        // The ruler keeps intersecting holds. A range selected by letters starts
        // with that letter and carries only modifiers needed by the selection.
        // Closing releases are synthesized in reverse order when a hold crosses the right edge.
        public static Macro Slice(Macro source,int a,int b,bool includeHeld=true)
        {
            if(a<0 || b<a || b>source.Duration) throw new ArgumentOutOfRangeException();
            var m=new Macro { Id=source.Id,Name=source.Name,Bind=source.Bind,Duration=b-a,Origin=source.Origin };
            var pending=new List<Hit>(); var held=new List<Hit>();
            int lastX=0,lastY=0;bool entered=false;
            foreach(var h in source.Events) {
                if(h.T<a) {
                    if(!h.IsKey){lastX=h.X;lastY=h.Y;if(m.Origin!=null)m.Origin=new PointerOrigin{X=h.X,Y=h.Y};}
                    if(h.Modifier || includeHeld) {
                        if(h.Up)pending.RemoveAll(p=>p.Id==h.Id);
                        if(h.Down && !pending.Exists(p=>p.Id==h.Id))pending.Add(h);
                    }
                    continue;
                }
                if(!entered && includeHeld) {
                    foreach(var p in pending) {
                        if(source.Events.Any(v=>v.T==a && v.Up && v.Id==p.Id))continue;
                        var start=p.At(0);
                        if(!start.IsKey){start.X=lastX;start.Y=lastY;}
                        held.Add(start);m.Events.Add(start);
                    }
                    pending.Clear();entered=true;
                }
                if(h.T>b) break;
                int t=h.T-a;
                if(!h.IsKey){lastX=h.X;lastY=h.Y;}
                if(h.Up) {
                    pending.RemoveAll(p=>p.Id==h.Id);
                    if(held.RemoveAll(p=>p.Id==h.Id)==0)continue;
                }
                if(h.Down || h.Kind==Kind.Wheel || h.Kind==Kind.Tilt) {
                    foreach(var p in pending) {
                        if(p.Id!=h.Id) { held.Add(p);m.Events.Add(p.At(0)); }
                    }
                    pending.Clear();
                }
                if(h.Down && !held.Exists(p=>p.Id==h.Id))held.Add(h);
                m.Events.Add(h.At(t));
            }
            // A carried modifier may follow movement, so restore chronological order.
            for(int i=held.Count-1;i>=0;i--) {
                var r=held[i].Release(m.Duration);
                if(!r.IsKey){r.X=lastX;r.Y=lastY;}
                m.Events.Add(r);
            }
            if(m.Events.Count>1 && m.Events.Zip(m.Events.Skip(1),(l,r)=>l.T>r.T).Any(x=>x))
                m.Events=m.Events.OrderBy(x=>x.T).ToList();
            if(!m.Events.Any(h=>!h.IsKey))m.Origin=null;
            return m;
        }
        public static void Range(IList<Step> steps, int first,int last,int duration,out int a,out int b)
        {
            if(first>last){int x=last;last=first;first=x;}
            a=steps[first].Start;
            b=steps[last].End;
            for(int i=first;i<last;i++) if(!steps[i].Hit.Modifier)b=Math.Max(b,steps[i].End);
            int next=last+1;
            while(next<steps.Count && steps[next].Hit.Kind==Kind.Move) next++;
            if(next<steps.Count) b=Math.Min(b,steps[next].Start-1);
            b=Math.Min(duration,Math.Max(steps[last].Start,b));
        }
    }

    sealed class Library
    {
        readonly string dir;
        const string Ext=".ksm";
        // Keep the original data format so users of 1.0 can use their library.
        static readonly byte[] Salt=System.Text.Encoding.UTF8.GetBytes("KeyStrike.1");
        public Library(string path) {dir=path;}
        public static Library Local() {
            var root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var current=Path.Combine(root,"KeyTrim","Macros");var old=Path.Combine(root,"KeyStrike","Macros");
            return new Library(!Directory.Exists(current)&&Directory.Exists(old)?old:current);
        }
        static string CheckedId(string id) {
            if(!Guid.TryParseExact(id,"N",out var _))throw new InvalidDataException(L.T("Błędny identyfikator."));
            return id;
        }
        string FileName(string id)=>Path.Combine(dir,CheckedId(id)+Ext);
        public List<Macro> Load(out int failed)
        {
            failed=0;var result=new List<Macro>();
            if(!Directory.Exists(dir)) return result;
            foreach(var file in new DirectoryInfo(dir).GetFiles("*"+Ext).OrderByDescending(f=>f.LastWriteTimeUtc)) {
                try {
                    byte[] data=ProtectedData.Unprotect(File.ReadAllBytes(file.FullName),Salt,DataProtectionScope.CurrentUser);
                    using(var s=new MemoryStream(data)) {
                        var obj=(Macro)new DataContractJsonSerializer(typeof(Macro)).ReadObject(s);
                        if(CheckedId(obj.Id)+Ext!=file.Name || obj.Events==null || obj.Duration<0 || string.IsNullOrWhiteSpace(obj.Name))
                            throw new InvalidDataException();
                        result.Add(obj);
                    }
                }catch(Exception){failed++;}
            }
            return result;
        }
        public void Delete(string id) => File.Delete(FileName(id));
        public void Save(Macro m)
        {
            Directory.CreateDirectory(dir);
            var file=FileName(m.Id); var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var stream=new MemoryStream()) {
                    new DataContractJsonSerializer(typeof(Macro)).WriteObject(stream,m);
                    File.WriteAllBytes(temp,ProtectedData.Protect(stream.ToArray(),Salt,DataProtectionScope.CurrentUser));
                }
                if(File.Exists(file)) File.Replace(temp,file,null);
                else File.Move(temp,file);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
