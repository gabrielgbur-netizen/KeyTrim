using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace KeyTrim
{
    static class Ink
    {
        static readonly Dictionary<string,SolidColorBrush> cache=new Dictionary<string,SolidColorBrush>();
        public static Brush B(string hex) {
            if(!cache.TryGetValue(hex,out var b)) {
                b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();cache[hex]=b;
            }
            return b;
        }
        public const string Lime="#D7FA28",Purple="#B8A0FF",Text="#F1F2F4",Muted="#A3A6B1",Faint="#747885",Line="#2B2D35",Dark="#111216";
        static readonly Dictionary<string,Pen> outlines=new Dictionary<string,Pen>();
        public static Pen P(string color,double width=1) {
            if(width==1 && outlines.TryGetValue(color,out var cached))return cached;
            var p=new Pen(B(color),width);p.Freeze();
            if(width==1)outlines[color]=p;
            return p;
        }
        public static void Box(DrawingContext dc,string c,double x,double y,double w,double h,double r=0,Pen pen=null) {
            if(w<=0||h<=0)return;
            dc.DrawRoundedRectangle(c==null?null:B(c),pen,new Rect(x,y,w,h),r,r);
        }
        public static void LineTo(DrawingContext dc,string c,double x,double y,double x2,double y2,double size=1) =>
            dc.DrawLine(P(c,size),new Point(x,y),new Point(x2,y2));
        static readonly Typeface ui=new Typeface("Segoe UI");
        static readonly Typeface bold=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
        static readonly Typeface mono=new Typeface("Consolas");
        public static void TextAt(DrawingContext dc,Visual v,string text,string c,double x,double y,double font=12,bool center=false,int style=0,double max=0) {
            var ft=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,style==1?bold:style==2?mono:ui,font,B(c),VisualTreeHelper.GetDpi(v).PixelsPerDip);
            if(max>0&&ft.Width>max){ft.MaxTextWidth=Math.Max(1,max);ft.MaxLineCount=1;ft.Trimming=TextTrimming.CharacterEllipsis;}
            dc.DrawText(ft,new Point(Math.Round(x-(center?ft.Width/2:0)),Math.Round(y-ft.Height/2)));
        }
        public static void Keyboard(DrawingContext dc,double x,double y,string color) {
            Box(dc,null,x,y+2,20,14,2,P(color,1.35));
            for(int j=0;j<2;j++)for(int i=0;i<5;i++)Box(dc,color,x+2.9+i*3.25,y+5+j*3,1.5,1.5,.4);
            Box(dc,color,x+5,y+11.5,10,1.4,.6);
        }
        public static void Mouse(DrawingContext dc,double x,double y,string color,int button=0,double s=1) {
            dc.PushTransform(new TranslateTransform(x,y));
            dc.PushTransform(new ScaleTransform(s,s));
            Box(dc,null,1.5,1,13,19,6.3,P(color,1.45));
            LineTo(dc,color,1.8,9,14.2,9,1.1);LineTo(dc,color,8,1,8,9);
            if(button==1||button==2) {
                if(button==2){dc.PushTransform(new TranslateTransform(16,0));dc.PushTransform(new ScaleTransform(-1,1));}
                dc.DrawGeometry(B(color),null,Geometry.Parse("M2,8 L2,7 Q2,2 7.3,1.8 L7.3,8Z"));
                if(button==2){dc.Pop();dc.Pop();}
            }
            if(button==3||button==0)Box(dc,color,button==3?6:7,3.8,button==3?4:2,4.2,1.3);
            if(button>=4)Box(dc,color,-1,button==4?9:13.6,3,3.8,1);
            dc.Pop();dc.Pop();
        }
    }

    sealed class KeyBadge:FrameworkElement
    {
        public Step Step;
        public bool Highlight;
        public bool Small;
        protected override void OnRender(DrawingContext dc)
        {
            if(Step==null)return;
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,ActualWidth,ActualHeight));
            double w=ActualWidth,h=ActualHeight;
            var c=Step.IsMouse?Ink.Purple:Ink.Lime;
            var color=Highlight?c:"#D5D8E0";
            if(Step.IsMouse) {
                Ink.Mouse(dc,(w-16)/2,(h-21)/2,color,Step.Hit.Kind==Kind.MouseDown?Step.Hit.Code:Step.Hit.Kind==Kind.Wheel?3:0);
            } else {
                Ink.Box(dc,Highlight?"#69712D":"#454751",.6,2,w-1.2,h-2,5);
                Ink.Box(dc,Highlight?"#35401B":"#272932",.6,.6,w-1.2,h-3,5,Ink.P(Highlight?"#A5BE31":"#555861"));
                string name=Step.Symbol=="␣"?"⎵":Step.Symbol;
                if(Step.Hit.Code==32) {
                    double y=h/2+2;
                    Ink.LineTo(dc,color,w/2-6,y,w/2+6,y,1.4);
                    Ink.LineTo(dc,color,w/2-6,y,w/2-6,y-3,1.4);
                    Ink.LineTo(dc,color,w/2+6,y,w/2+6,y-3,1.4);
                } else Ink.TextAt(dc,this,name,color,w/2,h/2-2,name.Length>2?10:Small?12:14,true,1,w-5);
            }
        }
    }

    sealed partial class Timeline : FrameworkElement
    {
        const double LeftPad=114,RightPad=18,Ruler=30;
        enum Drag {None,Start,End,Playhead,Range,Pan,Press}
        Drag drag;
        int duration=1,origin;
        double span=1,offset,panX,panOffset;
        public int A,B,Head;
        public List<Step> Steps=new List<Step>();
        int[] layer=Array.Empty<int>();
        int keyLayers,mouseLayers;
        public Action Changed,ZoomChanged,Seek;
        public bool Playing;
        public bool SnapEnabled=true;
        public int SelectedButton=-1;
        int[] edges=Array.Empty<int>();
        int[] lastEnds=Array.Empty<int>();
        bool haveKeys,haveMouse;
        static int FirstIntersecting(int[] ends,double start) {
            int lo=0,hi=ends.Length;
            while(lo<hi){
                int mid=lo+(hi-lo)/2;
                if(ends[mid]<start)lo=mid+1;else hi=mid;
            }
            return lo;
        }
        HashSet<int> pressTimes=new HashSet<int>();
        int snapped=-1;
        internal int SnapTime(int time,bool right,bool bypass=false)
        {
            snapped=-1;
            if(bypass||!SnapEnabled||edges.Length==0)return time;
            int i=Array.BinarySearch(edges,time);if(i<0)i=~i;
            int t=i==edges.Length?edges[i-1]:edges[i];
            if(i>0&&Math.Abs(edges[i-1]-time)<Math.Abs(t-time))t=edges[i-1];
            if(Math.Abs(X(t)-X(time))>9)return time;
            // The interval is inclusive. A right cut at the next key must
            // leave that press outside the selection.
            if(right&&t>0&&pressTimes.Contains(t)&&t<duration)t--;
            return snapped=t;
        }
        public Action<int,bool> ClickStep;
        public bool IsZoomed => span<duration-.01;
        public double ZoomFactor => duration/span;
        readonly List<KeyValuePair<Rect,Step>> boxes=new List<KeyValuePair<Rect,Step>>();
        double TrackWidth=>Math.Max(1,ActualWidth-LeftPad-RightPad);
        double Bottom=>ActualHeight-16;
        double Lane=>Math.Max(25,(Bottom-Ruler)/2);
        double X(double t)=>LeftPad+(t-offset)*TrackWidth/span;
        int Time(double x)=>(int)Math.Max(0,Math.Min(duration,Math.Round(offset+(x-LeftPad)*span/TrackWidth)));
        bool moved;
        Point anchor;
        readonly ToolTip tip=new ToolTip();
        public Timeline()
        {
            Focusable=true;SnapsToDevicePixels=true;ClipToBounds=true;
            RenderOptions.SetEdgeMode(this,EdgeMode.Unspecified);
            ToolTipService.SetInitialShowDelay(this,250);
        }
        public void Set(List<Step> steps,int length, bool keepView=false)
        {
            AbortEdit();
            bool keepZoom=keepView&&IsZoomed;
            hoverStep=hoverGap=SelectedButton=-1;
            Steps=steps;duration=Math.Max(1,length);A=Head=0;B=length;
            layer=new int[steps.Count];keyLayers=mouseLayers=1;
            lastEnds=new int[steps.Count];int farthest=0;
            haveMouse=haveKeys=false;
            var rows=new[]{new int[3],new int[3]};
            foreach(var s in steps) {
                lastEnds[s.Index]=farthest=Math.Max(farthest,s.End);
                if(s.IsMouse)haveMouse=true;else haveKeys=true;
                int[] ends=rows[s.IsMouse?1:0];
                int n=Array.FindIndex(ends,t=>t<=s.Start);
                if(n<0)n=2;
                ends[n]=Math.Max(s.Start+1,s.End);layer[s.Index]=n;
                if(s.IsMouse) mouseLayers=Math.Max(mouseLayers,1+n);
                else keyLayers=Math.Max(keyLayers,1+n);
            }
            BuildGaps();
            pressTimes=new HashSet<int>(steps.Where(s=>s.Hit.Down).Select(s=>s.Start));
            edges=pressTimes.Concat(steps.Where(s=>s.Hit.Down).Select(s=>s.End)).Distinct().OrderBy(t=>t).ToArray();
            snapped=-1;
            if(keepZoom){span=Math.Min(span,duration);ScrollTo(offset);ZoomChanged?.Invoke();}
            else Fit();
        }
        public void Fit(){span=duration;ScrollTo(0);ZoomChanged?.Invoke();}
        public void Zoom(double factor,double anchor=-1) {
            double at=anchor<LeftPad? (X(Head)>=LeftPad&&X(Head)<=LeftPad+TrackWidth?X(Head):LeftPad+TrackWidth*.5) : anchor;
            double p=Math.Max(0,Math.Min(1,(at-LeftPad)/TrackWidth)),t=offset+p*span;
            span=Math.Max(Math.Min(120,duration),Math.Min(duration,span/factor));
            ScrollTo(t-p*span);ZoomChanged?.Invoke();
        }
        public void Reveal(int time) {
            if(time<offset||time>offset+span)ScrollTo(time-.35*span);
            else InvalidateVisual();
        }
        void ScrollTo(double t){offset=Math.Max(0,Math.Min(t,duration-span));InvalidateVisual();}
        public void Select(int a,int b) {
            A=Math.Max(0,Math.Min(duration,a));B=Math.Max(A,Math.Min(duration,b));Head=A;Reveal(Head);Changed?.Invoke();
        }
        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight,right=w-RightPad;
            if(w<160||h<80)return;
            boxes.Clear();gapBoxes.Clear();
            Ink.Box(dc,Ink.Dark,0,0,w,h);
            Ink.Box(dc,"#15161B",0,Ruler,LeftPad-9,Lane*2);
            Ink.Box(dc,"#16171C",LeftPad-8,Ruler,TrackWidth+16,Lane);
            Ink.Box(dc,"#131419",LeftPad-8,Ruler+Lane,TrackWidth+16,Lane);
            double xa=X(A),xb=X(B);
            dc.PushClip(new RectangleGeometry(new Rect(LeftPad-1,0,TrackWidth+2,Bottom)));
            double needed=span*78/TrackWidth;
            double pow=Math.Pow(10,Math.Floor(Math.Log10(Math.Max(1,needed))));
            double step=(new[]{1d,2,2.5,5,10}).First(v=>v*pow>=needed-1e-5)*pow;
            int sub=step>=5?5:1;
            for(double t=Math.Floor(offset/step)*step;t<=offset+span+step/sub;t+=step/sub) {
                double x=Math.Round(X(t))+.5;
                bool major=Math.Abs(t/step-Math.Round(t/step))<.001;
                Ink.LineTo(dc,major?"#4E515C":"#383A44",x,major?21:25,x,Ruler);
                if(!major)continue;
                Ink.LineTo(dc,"#282A32",x,Ruler,x,Bottom);
                string txt=Fmt.Time((int)Math.Round(t));
                if(step>=1000)txt=txt.Substring(0,5);
                else if(step>=100)txt=txt.Substring(0,7);
                else if(step>=10)txt=txt.Substring(0,8);
                if(x+txt.Length*6+5<=right) Ink.TextAt(dc,this,txt,Ink.Muted,x+3,12,11,false,2);
            }
            Step playingMouse=null;
            if(Steps.Count>0) {
                Ink.Box(dc,"#09DAFA2C",xa,Ruler,xb-xa,Lane*2);
                // Skip off-screen events, keeping holds that cross the left edge.
                // At overview scale many identical four-pixel marks coincide.
                // Paint one per physical pixel, without changing the event list.
                int firstVisible=FirstIntersecting(lastEnds,offset);
                double pixel=1.0/VisualTreeHelper.GetDpi(this).DpiScaleX;
                var previousX=new double[12];
                for(int i=firstVisible;i<Steps.Count;i++) {
                    var s=Steps[i];
                    if(s.End<offset)continue;if(s.Start>offset+span)break;
                    double x=Math.Max(LeftPad,X(s.Start));
                    double sw=Math.Min(right-x,Math.Max(4,X(s.End)-x));
                    if(sw<1)continue;
                    var c=s.IsMouse?Ink.Purple:Ink.Lime;
                    bool on=s.Start<=B && s.End>=A;
                    bool hot=s.Hit.Down && (hoverStep==s.Index || ActivePress==s.Index);
                    bool lit=Playing && Head>=s.Start && Head<=Math.Max(s.Start+70,s.End);
                    if(lit&&s.Hit.Kind==Kind.MouseDown&&s.End>=Head)playingMouse=s;
                    if(sw<=4&&!hot&&!lit&&edit?.Step!=s&&SelectedButton!=i){
                        int band=layer[i]+(s.IsMouse?3:0)+(s.Hit.Down?0:6);
                        if(x-previousX[band]<pixel)continue;
                        previousX[band]=x;
                    }
                    double row=(Lane-GapHeight(s.IsMouse))/(s.IsMouse?mouseLayers:keyLayers);
                    double height=Math.Min(35,row-4);
                    double y=Ruler+(s.IsMouse?Lane:0)+layer[i]*row+(row-height)*.5;
                    var bg=lit?c:on?(s.IsMouse?"#433760":"#414C1C"):"#292A31";
                    var outline=on?(s.IsMouse?"#8972CD":"#98AB36"):"#454751";
                    if(hot && !lit){bg=s.IsMouse?"#554071":"#505D1D";outline=c;}
                    if(lit)c=Ink.Dark;else if(!on)c=Ink.Faint;
                    if(edit!=null && moved && s==edit.Step) dc.PushOpacity(.27);
                    Ink.Box(dc,bg,x+.5,y+.5,sw-1,height-1,Math.Min(5,sw/3),Ink.P(outline));
                    if(!s.Hit.Down) Ink.Box(dc,c,x+1,y+3,Math.Min(2,sw-1),height-6,1);
                    else Grips(dc,x,y,sw,height,c,hot);
                    double cy=y+height*.5;
                    if(s.IsMouse && s.Hit.Kind==Kind.Move && sw>=10) {
                        var pts=new StreamGeometry();
                        using(var g=pts.Open()) {
                            g.BeginFigure(new Point(x+4,cy),false,false);
                            for(int p=4;p<sw-3;p+=3)g.LineTo(new Point(x+p,cy+Math.Sin(p*.3)*Math.Cos(p*.11)*height*.32),true,false);
                        }
                        dc.DrawGeometry(null,Ink.P(c,1.3),pts);
                    } else if(s.IsMouse && s.Hit.Down) {
                        string hold=s.Hold+" ms";
                        double tw=hold.Length*6+5;
                        double scale=Math.Min(.85,Math.Max(.42,(height-4)/21));
                        if(sw>=tw+65){
                            Ink.Mouse(dc,x+6,cy-scale*10,c,s.Hit.Code,scale);
                            Ink.TextAt(dc,this,s.Symbol,c,x+23,cy,Math.Min(12,height),false,1,sw-tw-27);
                            Ink.TextAt(dc,this,hold,c,x+sw-7-tw*.5,cy,11,true,2);
                        }else if(sw>=tw+6){
                            if(sw>=tw+25)Ink.Mouse(dc,x+6,cy-scale*10,c,s.Hit.Code,scale);
                            Ink.TextAt(dc,this,hold,c,x+sw*.5+(sw>=tw+25?8:0),cy,10.5,true,2);
                        }else if(sw>=16)Ink.Mouse(dc,x+sw*.5-8*scale,cy-scale*10,c,s.Hit.Code,scale);
                    } else if(s.IsMouse && sw>=21 && height>=21) {
                        Ink.Mouse(dc,x+sw/2-6,cy-9,c,3,.85);
                    } else if(sw>=12) {
                        var text=s.Symbol;
                        bool wide=sw>109 && s.Hold>=300;
                        if(s.Hit.IsKey && s.Hit.Code==32 && sw>16 && !wide) {
                            double left=x+sw/2-7;
                            Ink.LineTo(dc,c,left,cy+1,left+14,cy+1,1.5);
                            Ink.LineTo(dc,c,left,cy+1,left,cy-3,1.5);Ink.LineTo(dc,c,left+14,cy+1,left+14,cy-3,1.5);
                        }else Ink.TextAt(dc,this,s.Hit.Code==32?L.T("Spacja"):text,c,x+(wide?12:sw*.5),cy-1,height<19?10:14,!wide,1,wide?sw-78:sw-4);
                        if(wide)Ink.TextAt(dc,this,s.Length,c,x+sw-61,cy,11,false,2);
                    }
                    if(edit!=null && moved && s==edit.Step)dc.Pop();
                    boxes.Add(new KeyValuePair<Rect,Step>(new Rect(x,y,sw,height),s));
                }
                // For short mouse presses keep the true width and put the
                // duration just outside the block if the same layer has space.
                double[] nextEdge={right,right,right};
                for(int i=boxes.Count-1;i>=0;i--){
                    var item=boxes[i];var s=item.Value;
                    if(!s.IsMouse)continue;
                    var rect=item.Key;int line=layer[s.Index];
                    if(s.Hit.Down&&nextEdge[line]-rect.Right>34){
                        string hold=s.Hold+" ms";double width=hold.Length*6+5;
                        if(rect.Width<width+6&&rect.Right+width+6<nextEdge[line])
                            Ink.TextAt(dc,this,hold,Ink.Purple,rect.Right+5,rect.Top+rect.Height*.5,10.5,false,2);
                    }
                    nextEdge[line]=rect.Left;
                }
                if(edit==null||!moved){
                    Ink.Box(dc,"#6507080B",LeftPad,Ruler,xa-LeftPad,Lane*2);
                    Ink.Box(dc,"#6507080B",xb,Ruler,right-xb,Lane*2);
                }
            }
            dc.Pop();
            Ink.LineTo(dc,Ink.Line,0,Ruler-.5,w,Ruler-.5);
            Ink.LineTo(dc,Ink.Line,0,Ruler+Lane-.5,w,Ruler+Lane-.5);
            Ink.LineTo(dc,Ink.Line,0,Bottom,w,Bottom);
            Ink.LineTo(dc,Ink.Line,LeftPad-8.5,0,LeftPad-8.5,Bottom);
            Ink.TextAt(dc,this,Fmt.Time(Head),Ink.Text,16,15,12,false,2);
            Ink.Keyboard(dc,15,Ruler+Lane*.5-9,Ink.Lime);
            int hover=hoverStep>=0?hoverStep:ActivePress>=0?ActivePress:SelectedButton;
            var mouseStep=hover>=0&&hover<Steps.Count&&Steps[hover].Hit.Kind==Kind.MouseDown?Steps[hover]:null;
            if(edit!=null&&edit.Step.IsMouse)mouseStep=edit.Step;
            if(mouseStep==null&&Playing)mouseStep=playingMouse;
            double mouseY=Ruler+Lane*1.5-(mouseStep!=null?8:0);
            Ink.Mouse(dc,17,mouseY-10,Ink.Purple,mouseStep?.Hit.Code??0);
            Ink.TextAt(dc,this,L.T("Klawisze"),Ink.Text,43,Ruler+Lane*.5,12,false,1);
            Ink.TextAt(dc,this,mouseStep?.Title??L.T("Mysz"),Ink.Text,43,mouseY,12,false,1,60);
            if(mouseStep!=null)Ink.TextAt(dc,this,((edit?.Step==mouseStep)?edit.Hold:mouseStep.Hold)+" ms",Ink.Purple,16,mouseY+17,11.5,false,2,88);
            if(!haveMouse) Ink.TextAt(dc,this,L.T("Brak zdarzeń myszy"),Ink.Faint,LeftPad+TrackWidth*.5,Ruler+Lane*1.5,12,true);
            if(!haveKeys) Ink.TextAt(dc,this,L.T("Brak naciśnięć"),Ink.Faint,LeftPad+TrackWidth*.5,Ruler+Lane*.5,12,true);
            if(Steps.Count>0) {
                double l=Math.Max(LeftPad,xa),r=Math.Min(right,xb);
                Ink.Box(dc,Ink.Lime,l,Ruler-1,r-l,2);
                Ink.Box(dc,"#859B2B",l,Bottom-1,r-l,1);
                foreach(var pos in new[]{xa,xb})if(pos>=LeftPad-.5&&pos<=right+.5) {
                    Ink.Box(dc,Ink.Lime,pos-1,Ruler,2,Lane*2);
                    Ink.Box(dc,Ink.Lime,pos-4.5,Ruler+Lane-12,9,24,3);
                    Ink.Box(dc,"#405006",pos-.8,Ruler+Lane-6,1.6,12,.8);
                }
                double head=X(Head);
                if(head>=LeftPad && head<=right) {
                    Ink.Box(dc,"#FAFBFF",head-.75,20,1.5,Bottom-20);
                    dc.PushTransform(new TranslateTransform(head,18));
                    dc.DrawGeometry(Ink.B("#FAFBFF"),null,Geometry.Parse("M -5,0 H5 V6 L0,11 L-5,6 Z"));dc.Pop();
                }
            }
            DrawGaps(dc);
            DrawDrag(dc);
            if(snapped>=0&&drag!=Drag.None&&drag!=Drag.Press) {
                double sx=X(snapped);
                if(sx>=LeftPad&&sx<=right){
                    double label=Math.Max(LeftPad+43,Math.Min(right-43,sx));
                    Ink.LineTo(dc,Ink.Lime,sx,19,sx,Bottom,2);
                    Ink.Box(dc,Ink.Lime,label-42,2,84,20,5);
                    Ink.TextAt(dc,this,Fmt.Time(snapped),Ink.Dark,label,12,11,true,2);
                }
            }
            double thumb=Math.Min(TrackWidth,Math.Max(30,TrackWidth*span/duration));
            double displacement=IsZoomed?offset/(duration-span)*(TrackWidth-thumb):0;
            Ink.Box(dc,"#24262D",LeftPad,Bottom+6,TrackWidth,5,2.5);
            Ink.Box(dc,IsZoomed?"#777B88":"#404350",LeftPad+displacement,Bottom+6,thumb,5,2.5);
        }
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            if(drag!=Drag.None){e.Handled=true;return;}
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) ScrollTo(offset-Math.Sign(e.Delta)*span*.15);
            else Zoom(e.Delta>0?1.35:1/1.35,e.GetPosition(this).X);
            e.Handled=true;
        }
        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            if(Steps.Count==0)return;
            if(drag!=Drag.None){if(e.ChangedButton==MouseButton.Right)AbortEdit();return;}
            var p=e.GetPosition(this);
            if(p.X<LeftPad-9)return;
            Seek?.Invoke();
            Focus();
            if(e.ChangedButton==MouseButton.Right) {Select(0,duration);return;}
            if(e.ChangedButton==MouseButton.Left && p.Y>=Ruler && p.Y<Bottom) {
                int gap=GapAt(p);
                if(gap>=0) {EditExact?.Invoke(gap,true);e.Handled=true;return;}
                var grip=GripAt(p,out var target);
                if(grip!=Grip.None && e.ClickCount>=2) {EditExact?.Invoke(target.Index,false);e.Handled=true;return;}
                if(grip!=Grip.None && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) {
                    if(CaptureMouse())BeginEdit(target,grip,p);
                    e.Handled=true;return;
                }
            }
            if(e.ChangedButton==MouseButton.Middle || p.Y>=Bottom) {
                drag=Drag.Pan;panX=p.X;panOffset=offset;
                if(e.ChangedButton!=MouseButton.Middle && IsZoomed) {
                    double thumb=Math.Min(TrackWidth,Math.Max(30,TrackWidth*span/duration));
                    double start=LeftPad+offset/(duration-span)*(TrackWidth-thumb);
                    if(p.X<start||p.X>start+thumb){ScrollTo((p.X-LeftPad)/TrackWidth*duration-span/2);panOffset=offset;}
                }
            } else if(p.Y<Ruler)drag=Drag.Playhead;
            else if(Math.Min(Math.Abs(p.X-X(A)),Math.Abs(p.X-X(B)))<=8)
                drag=Math.Abs(p.X-X(A))<Math.Abs(p.X-X(B))?Drag.Start:Drag.End;
            else drag=Drag.Range;
            anchor=p;origin=Time(p.X);moved=false;snapped=-1;
            CaptureMouse();tip.IsOpen=false;
            if(drag==Drag.Playhead){Head=SnapTime(origin,false,Keyboard.Modifiers.HasFlag(ModifierKeys.Alt));InvalidateVisual();}
            e.Handled=true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p=e.GetPosition(this);
            if(drag==Drag.Press){DragTo(p);return;}
            if(drag==Drag.None) {
                if(Hover(p))return;
                bool near=Math.Min(Math.Abs(p.X-X(A)),Math.Abs(p.X-X(B)))<=8;
                Cursor=p.X<LeftPad-9?Cursors.Arrow:p.Y>Bottom?Cursors.Hand:p.Y<Ruler?Cursors.ScrollWE:near?Cursors.SizeWE:Cursors.Cross;
                Step hover=boxes.LastOrDefault(k=>k.Key.Contains(p)).Value;
                if(hover!=null){tip.Content=hover.Hint;ToolTip=tip;}
                else {tip.IsOpen=false;ToolTip=null;}
                return;
            }
            if(Math.Abs(p.X-anchor.X)>=2)moved=true;
            int t=Time(p.X);
            if(drag==Drag.Pan) {
                var width=TrackWidth-Math.Max(30,TrackWidth*span/duration);
                double factor=e.MiddleButton==MouseButtonState.Pressed ? -span/TrackWidth:(duration-span)/Math.Max(1,width);
                ScrollTo(panOffset+(p.X-panX)*factor);return;
            }
            if(!moved)return;
            bool bypass=Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
            if(drag==Drag.Playhead){Head=SnapTime(t,false,bypass);InvalidateVisual();return;}
            bool backwards=t<origin;
            if(drag==Drag.Range){
                int first=SnapTime(origin,backwards,bypass);
                t=SnapTime(t,!backwards,bypass);
                A=Math.Min(t,first);B=Math.Max(t,first);
            }else t=SnapTime(t,drag==Drag.End,bypass);
            if(drag==Drag.Start) A=Math.Min(t,Math.Max(0,B-1));
            if(drag==Drag.End) B=Math.Max(t,Math.Min(duration,A+1));
            Head=drag==Drag.Start?A:drag==Drag.End?B:t;InvalidateVisual();Changed?.Invoke();
        }
        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            if(drag==Drag.Press) {
                if(e.ChangedButton==MouseButton.Left) {DragTo(e.GetPosition(this));FinishEdit();e.Handled=true;}
                return;
            }
            if(drag==Drag.Range&&!moved) {
                var s=boxes.LastOrDefault(k=>k.Key.Contains(anchor)).Value;
                if(s!=null)ClickStep?.Invoke(s.Index,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                else {Head=origin;InvalidateVisual();}
            }
            drag=Drag.None;snapped=-1;InvalidateVisual();ReleaseMouseCapture();
        }
        protected override void OnLostMouseCapture(MouseEventArgs e){AbortEdit();drag=Drag.None;base.OnLostMouseCapture(e);}
    }
}
