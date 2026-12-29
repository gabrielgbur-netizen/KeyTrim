using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using static KeyTrim.L;

namespace KeyTrim
{
    // Only successful playback events enter this history. It never observes
    // physical keyboard input or reads ahead in the recording.
    sealed class PlaybackRibbon : FrameworkElement
    {
        internal sealed class Mark {
            public Hit Press;
            public double Born;
            public bool Shift;
            public int Delay,Release=-1;
            public int Hold(int ms)=>Math.Max(0,(Release<0?ms:Release)-Press.T);
            public Mark Copy()=>(Mark)MemberwiseClone();
        }
        readonly List<Mark> recent=new List<Mark>();
        readonly Dictionary<int,Mark> down=new Dictionary<int,Mark>();
        int last,time,total;
        readonly System.Diagnostics.Stopwatch animation=System.Diagnostics.Stopwatch.StartNew();
        internal void Sent(Hit h)
        {
            if(h.Kind==Kind.Move)return;
            lock(recent) {
                if(h.Up){
                    if(down.TryGetValue(h.Id,out var prior)){
                        prior.Release=Math.Max(h.T,prior.Press.T);down.Remove(h.Id);
                    }
                    return;
                }
                if(h.Down&&down.ContainsKey(h.Id))return;
                var entry=new Mark{Press=h,Delay=h.T-last,Release=h.Down?-1:h.T,Born=animation.Elapsed.TotalMilliseconds};
                if(h.Down)down[h.Id]=entry;
                last=h.T;
                if(recent.Count==4){recent.RemoveAt(0);entry.Shift=true;}
                recent.Add(entry);
            }
        }
        internal Mark[] Snapshot(){
            lock(recent)return recent.Select(m=>m.Copy()).ToArray();
        }
        internal void Paint(int current,int duration){
            time=current;total=duration;InvalidateVisual();
        }
        // Draw only the outlines, legends and clock. The surrounding window
        // has no fill, so all space between and inside the keys stays clear.
        internal const int WidthDip=410,HeightDip=60;
        static readonly Typeface mono=new Typeface(new FontFamily("Consolas"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
        static readonly Typeface ui=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
        const string shadow="#D508090D";
        void Label(DrawingContext dc,string text,double x,double y,string color,double size,double max,bool key=false)
        {
            var label=new FormattedText(text,System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,key?ui:mono,size,Ink.B(color),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            if(label.Width>max){label.SetFontSize(size*max/label.Width);}
            var start=new Point(Math.Round(x-label.Width*.5),Math.Round(y-label.Height*.5));
            var stroke=new Pen(Ink.B(shadow),2.4){LineJoin=PenLineJoin.Round};
            stroke.Freeze();
            dc.DrawGeometry(null,stroke,label.BuildGeometry(start));
            dc.DrawText(label,start);
        }
        static void Line(DrawingContext dc,double x1,double y1,double x2,double y2,string color)
        {
            Ink.LineTo(dc,shadow,x1,y1,x2,y2,3.8);
            Ink.LineTo(dc,color,x1,y1,x2,y2,1.8);
        }
        protected override void OnRender(DrawingContext dc)
        {
            var cells=Snapshot();
            if(ActualWidth<140)return;
            Label(dc,Fmt.Time(time),367,22,"#FFFFFF",14,79);
            Label(dc,Fmt.Time(total),367,40,"#DBDFE9",11.5,77);
            if(cells.Length==0)return;
            const double step=90;
            double now=animation.Elapsed.TotalMilliseconds;
            double Ease(double t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
            var newest=cells[cells.Length-1];
            double shift=newest.Shift?1-Ease((now-newest.Born)/175):0;
            dc.PushClip(new RectangleGeometry(new Rect(0,0,322,HeightDip)));
            for(int i=0;i<cells.Length;i++){
                var m=cells[i];var hit=m.Press;
                double opacity=.08+.92*Ease((now-m.Born)/320);
                double x=26+step*(i+shift);
                bool active=m.Release<0;
                var accent=hit.IsKey?Ink.Lime:"#C8AAFF";
                var edge=active?accent:hit.IsKey?"#DADDE5":"#C8AAFF";
                dc.PushOpacity(opacity);
                dc.PushTransform(new TranslateTransform(0,(1-opacity)*3));
                if(i>0){
                    double mid=x-step/2;
                    Line(dc,mid-10,23,mid+10,23,"#E2E5EF");
                    Label(dc,m.Delay+" ms",mid,36,"#FFFFFF",10.5,40);
                }
                Ink.Box(dc,null,x-22,6,44,47,7,Ink.P(shadow,active?4.7:3.8));
                Ink.Box(dc,null,x-22,6,44,47,7,Ink.P(edge,active?2.3:1.55));
                if(hit.IsKey) {
                    string name=Keys.Name(hit.Code);
                    if(hit.Code==161)name="Shift";
                    if(hit.Code==163)name="Ctrl";
                    if(hit.Code==92)name="Win";
                    if(hit.Code==8)name="⌫";
                    if(hit.Code==13)name="↵";
                    if(hit.Code==20)name="Caps";
                    if(hit.Code==32){
                        Line(dc,x-10,20,x-10,25,accent);
                        Line(dc,x-10,25,x+10,25,accent);
                        Line(dc,x+10,25,x+10,20,accent);
                    }else Label(dc,name,x,21,accent,name.Length>2?12:16,38,true);
                } else {
                    int button=hit.Down?hit.Code:3;
                    foreach(var offset in new[]{new Vector(-1,0),new Vector(1,0),new Vector(0,-1),new Vector(0,1)})
                        Ink.Mouse(dc,x-7+offset.X,12+offset.Y,shadow,button,.9);
                    Ink.Mouse(dc,x-7,12,accent,button,.9);
                    if(!hit.Down)Label(dc,hit.Kind==Kind.Wheel?(hit.Code>0?"↑":"↓"):(hit.Code>0?"→":"←"),x,40,accent,12,38);
                }
                if(hit.Down)Label(dc,m.Hold(time)+" ms",x,40,active?accent:"#FFFFFF",10.5,39);
                dc.Pop();dc.Pop();
            }
            dc.Pop();
        }
    }
}
