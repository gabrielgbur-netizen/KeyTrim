using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static KeyTrim.L;

namespace KeyTrim
{
    sealed partial class Timeline
    {
        internal Action<Retiming> Edited, OnDragUpdate;
        internal Action<int,bool> EditExact;
        internal int ActivePress=-1;
        internal bool HasEdit=>edit!=null;
        internal double VisibleMs=>span;
        internal double ViewStart=>offset;
        internal double Pixel(int ms)=>X(ms);
        internal void RestoreView(double ms,double start){
            if(ms<=0){Fit();return;}span=Math.Min(ms,duration);ScrollTo(start);ZoomChanged?.Invoke();
        }
        internal Rect BoundsAt(int index)=>boxes.First(pair=>pair.Value.Index==index).Key;
        internal Rect GapBounds(int index)=>gapBoxes.First(pair=>pair.Value==index).Key;
        int hoverStep=-1,hoverGap=-1;
        Grip grip;
        Retiming edit;
        double originalOffset;
        Point lastPoint;
        Rect originalBox;
        readonly DispatcherTimer edgeScroll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};
        readonly List<KeyValuePair<Rect,int>> gapBoxes=new List<KeyValuePair<Rect,int>>();
        readonly List<Step> spacings=new List<Step>();
        int[] prior,gapEnds=Array.Empty<int>(),gapStarts=Array.Empty<int>();
        bool keySpaces,mouseSpaces;
        void BuildGaps()
        {
            prior=new int[Steps.Count];spacings.Clear();keySpaces=mouseSpaces=false;
            int k=-1,m=-1;
            foreach(var s in Steps) {
                if(!s.Hit.Down)continue;
                int p=prior[s.Index]=s.IsMouse?m:k;
                if(p>=0) {
                    spacings.Add(s);
                    if(s.IsMouse)mouseSpaces=true;else keySpaces=true;
                }
                if(s.IsMouse)m=s.Index;else k=s.Index;
            }
            // A long press can overlap many later ones, so neither the
            // start nor the end of the gap is necessarily in time order.
            gapEnds=new int[spacings.Count];gapStarts=new int[spacings.Count];
            int end=0,start=int.MaxValue;
            for(int i=0;i<spacings.Count;i++){
                var s=spacings[i];
                gapEnds[i]=end=Math.Max(end,Math.Max(Steps[prior[s.Index]].End,s.Start));
            }
            for(int i=spacings.Count-1;i>=0;i--){
                var s=spacings[i];
                gapStarts[i]=start=Math.Min(start,Math.Min(Steps[prior[s.Index]].End,s.Start));
            }
        }
        double GapHeight(bool mouse)
        {
            if(!(mouse?mouseSpaces:keySpaces))return 0;
            int count=mouse?mouseLayers:keyLayers;
            return Lane<50&&count>=3?0:Math.Min(19,Math.Max(15,Lane*.34));
        }
        void DrawGaps(DrawingContext dc)
        {
            double right=LeftPad+TrackWidth;
            var ends=new[]{LeftPad-3,LeftPad-3};
            bool moving=edit!=null&&moved;
            for(int i=moving?0:FirstIntersecting(gapEnds,offset);i<spacings.Count;i++){
                if(!moving&&gapStarts[i]>offset+span)break;
                var s=spacings[i];
                int row=s.IsMouse?1:0;
                double available=GapHeight(s.IsMouse);if(available==0)continue;
                var prev=Steps[prior[s.Index]];
                int l=prev.End,r=s.Start;
                if(edit!=null&&moved) {
                    if(s==edit.Step)r=edit.Start;
                    if(prev==edit.Step)l=edit.End;
                }
                if(Math.Min(l,r)>offset+span||Math.Max(l,r)<offset)continue;
                bool overlap=r<l;
                double from=Math.Max(LeftPad,X(Math.Min(l,r))),to=Math.Min(right,X(Math.Max(l,r)));
                if(!moving&&hoverGap!=s.Index&&ends[row]>LeftPad&&to<ends[row]+18)continue;
                string label=(r-l)+" ms";
                double width=label.Length*6.2+10;
                double y=Math.Round(Ruler+Lane*(row+1)-available*.5);
                double center=Math.Round(Math.Max(LeftPad+width/2,Math.Min(right-width/2,(from+to)*.5)));
                bool over=hoverGap==s.Index || (edit!=null && moved && (s==edit.Step||prev==edit.Step));
                if(center-width/2<ends[row]+2&&!over)continue;
                ends[row]=center+width/2;
                double hh=Math.Min(16,available-1);
                var rect=new Rect(center-width/2,y-hh/2,width,hh);
                var accent=s.IsMouse?Ink.Purple:Ink.Lime;
                string edge=over?accent:"#50535D";
                if(to-from>width+8){
                    Ink.LineTo(dc,edge,from,y-2.5,from,y+2.5);
                    Ink.LineTo(dc,edge,to,y-2.5,to,y+2.5);
                    Ink.LineTo(dc,edge,from,y,rect.Left-2,y);
                    Ink.LineTo(dc,edge,rect.Right+2,y,to,y);
                }
                Ink.Box(dc,over?accent:"#25272E",rect.Left,rect.Top,width,hh,4);
                Ink.TextAt(dc,this,label,over?Ink.Dark:overlap?"#FFC486":"#C0C4CF",center,y,10.5,true,2);
                gapBoxes.Add(new KeyValuePair<Rect,int>(rect,s.Index));
            }
        }
        static void Grips(DrawingContext dc,double x,double y,double w,double h,string c,bool hot)
        {
            if(w<4||h<=5)return;
            double n=Math.Min(h-5,hot?18:12);
            Ink.Box(dc,c,x+1,y+2,Math.Min(2,w/3),h-4,1);
            if(w>12)Ink.Box(dc,hot?c:"#80FFFFFF",x+w-3.5,y+(h-n)/2,1.8,n,1);
            if(hot&&w>22) {
                Ink.Box(dc,c,x+4,y+(h-n)/2,1.2,n,.6);
                Ink.Box(dc,c,x+w-6,y+(h-n)/2,1.2,n,.6);
            }
        }
        internal int GapAt(Point p)
        {
            for(int i=gapBoxes.Count-1;i>=0;i--)if(gapBoxes[i].Key.Contains(p))return gapBoxes[i].Value;
            return -1;
        }
        internal Grip GripAt(Point p,out Step step)
        {
            step=null;
            if(p.Y<Ruler||p.Y>=Bottom||p.X<LeftPad-6||p.X>LeftPad+TrackWidth+6)return Grip.None;
            if(Math.Abs(p.Y-Ruler-Lane)<12&&Math.Min(Math.Abs(p.X-X(A)),Math.Abs(p.X-X(B)))<=5)return Grip.None;
            for(int pass=0;pass<2;pass++) {
                for(int i=boxes.Count-1;i>=0;i--) {
                    var item=boxes[i];var r=item.Key;var s=item.Value;
                    if(!s.Hit.Down||p.Y<r.Top||p.Y>r.Bottom||p.X<r.Left-4||p.X>r.Right+4)continue;
                    if(pass==0&&!r.Contains(p))continue;
                    step=s;
                    double edge=Math.Min(7,r.Width*.24);
                    if(p.X-r.Left<=edge && s.Start>=offset)return Grip.Left;
                    if(r.Right-p.X<=edge && s.End<=offset+span)return Grip.Right;
                    return Grip.Body;
                }
            }
            return Grip.None;
        }
        bool Hover(Point p)
        {
            int g=GapAt(p);
            var part=GripAt(p,out var s);
            int k=g<0&&s!=null?s.Index:-1;
            if(k!=hoverStep||g!=hoverGap){hoverStep=k;hoverGap=g;InvalidateVisual();}
            if(g>=0) {
                Cursor=Cursors.Hand;
                tip.Content=T("Kliknij, aby zmienić przerwę. Liczba ujemna oznacza nakładanie się przycisków.");
                ToolTip=tip;return true;
            }
            if(part==Grip.None)return false;
            Cursor=part==Grip.Body?Cursors.SizeAll:Cursors.SizeWE;
            tip.Content=s.Hint+"\n"+(part==Grip.Body?T("Przeciągnij, aby przesunąć. Dwuklik otwiera tryb precyzyjny."):T("Przeciągnij krawędź, aby zmienić czas trzymania."));
            ToolTip=tip;return true;
        }
        protected override void OnMouseLeave(MouseEventArgs e)
        {
            hoverStep=hoverGap=-1;InvalidateVisual();base.OnMouseLeave(e);
        }
        internal void BeginEdit(Step s,Grip part,Point p)
        {
            edit=new Retiming(Steps,s.Index);grip=part;anchor=lastPoint=p;originalOffset=offset;
            originalBox=BoundsAt(s.Index);moved=false;drag=Drag.Press;hoverGap=-1;hoverStep=s.Index;
            Cursor=part==Grip.Body?Cursors.SizeAll:Cursors.SizeWE;tip.IsOpen=false;ToolTip=null;
            edgeScroll.Tick-=Edge;edgeScroll.Tick+=Edge;
            InvalidateVisual();
        }
        void Edge(object sender,EventArgs e)
        {
            if(edit==null||!moved||!IsMouseCaptured){edgeScroll.Stop();return;}
            int d=lastPoint.X>LeftPad+TrackWidth?1:lastPoint.X<LeftPad?-1:0;
            if(d==0|| (d>0 && edit.End>=edit.MaxEnd) || (d<0&&edit.Start<=edit.MinStart&&grip!=Grip.Right))return;
            offset=Math.Max(0,Math.Min(Retiming.Limit-span,offset+d*span*.014));
            DragTo(lastPoint);
        }
        internal void DragTo(Point point)
        {
            if(edit==null)return;
            lastPoint=point;
            if(!moved&&Math.Abs(point.X-anchor.X)<3)return;
            moved=true;
            bool outside=point.X<LeftPad||point.X>LeftPad+TrackWidth;
            if(outside&&IsMouseCaptured)edgeScroll.Start();else edgeScroll.Stop();
            double change=(point.X-anchor.X)*span/TrackWidth+offset-originalOffset;
            int delta=(int)Math.Round(Math.Min(Retiming.Limit,Math.Max(-Retiming.Limit,change)));
            edit.Drag(grip,delta);OnDragUpdate?.Invoke(edit);InvalidateVisual();
        }
        void DrawDrag(DrawingContext dc)
        {
            if(edit==null||!moved)return;
            var s=edit.Step;
            double left=Math.Max(LeftPad,X(edit.Start)),right=Math.Min(LeftPad+TrackWidth,X(edit.End));
            double top=originalBox.Y,h=originalBox.Height;
            string c=s.IsMouse?Ink.Purple:Ink.Lime;
            double marker=Math.Max(LeftPad,Math.Min(LeftPad+TrackWidth,grip==Grip.Right?right:left));
            Ink.LineTo(dc,c,marker,Ruler,marker,Bottom,1);
            if(right>=left) {
                double w=Math.Max(4,right-left);
                Ink.Box(dc,c,left,top,w,h,4,Ink.P("#F6F7F9",1));
                Grips(dc,left,top,w,h,Ink.Dark,true);
                if(w>17)Ink.TextAt(dc,this,s.Hit.Code==32?T("Spacja"):s.Symbol,Ink.Dark,left+w/2,top+h/2-1,Math.Min(14,h-1),true,1,w-10);
            }
            string text=T("Start {0} ms   ·   Trzymanie {1} ms",edit.Start,edit.Hold);
            double width=Math.Min(TrackWidth,Math.Max(240,text.Length*6.9+18));
            double x=Math.Min(LeftPad+TrackWidth-width,Math.Max(LeftPad,marker-width*.5));
            Ink.Box(dc,"#21242C",x,2,width,25,6,Ink.P(c,1));
            Ink.TextAt(dc,this,text,c,x+width/2,14,12,true,1,width-8);
        }
        internal void FinishEdit()
        {
            if(edit==null)return;
            var done=edit;
            bool click=!moved;
            ClearDrag();
            if(click)ClickStep?.Invoke(done.Step.Index,false);
            else if(done.Modified)Edited?.Invoke(done);
            else OnDragUpdate?.Invoke(null);
        }
        void ClearDrag()
        {
            edgeScroll.Stop();edgeScroll.Tick-=Edge;
            edit=null;drag=Drag.None;hoverStep=hoverGap=-1;moved=false;
            offset=Math.Max(0,Math.Min(duration-span,offset));
            if(IsMouseCaptured)ReleaseMouseCapture();
            Cursor=Cursors.Arrow;InvalidateVisual();
        }
        internal void AbortEdit()
        {
            if(edit==null)return;
            offset=originalOffset;ClearDrag();OnDragUpdate?.Invoke(null);
        }
    }
}
