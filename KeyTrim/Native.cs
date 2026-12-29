using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace KeyTrim
{
    static class Native
    {
        public delegate IntPtr Proc(int n, IntPtr msg, IntPtr data);
        [StructLayout(LayoutKind.Sequential)] public struct Point {public int x,y;}
        [StructLayout(LayoutKind.Sequential)] public struct Rect {public int l,t,r,b; public bool Contains(int x,int y)=>x>=l&&x<r&&y>=t&&y<b;}
        [StructLayout(LayoutKind.Sequential)] public struct MouseData {public Point pt;public uint data,flags,time;public UIntPtr extra;}
        [StructLayout(LayoutKind.Sequential)] public struct KeyData {public uint code,scan,flags,time;public UIntPtr extra;}
        [DllImport("user32.dll",SetLastError=true)] public static extern IntPtr SetWindowsHookEx(int type,Proc p,IntPtr module,uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr handle);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h,int n,IntPtr msg,IntPtr data);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr w,out Rect rect);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr w,IntPtr pid);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point pt);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point pt);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr w,uint kind);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int code);
        [DllImport("user32.dll")] public static extern short GetKeyState(int code);
        [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int ToUnicodeEx(uint code,uint scan,byte[] state,StringBuilder output,int size,uint flags,IntPtr layout);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hwnd,int n);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hwnd,int n,int value);
        [DllImport("user32.dll",SetLastError=true)] public static extern uint SendInput(uint count, Input[] inputs,int size);
        [StructLayout(LayoutKind.Sequential)] public struct Input {public uint type;public Union u;}
        [StructLayout(LayoutKind.Explicit)] public struct Union {
            [FieldOffset(0)]public Keyboard key;
            [FieldOffset(0)]public Mouse mouse;
        }
        [StructLayout(LayoutKind.Sequential)] public struct Keyboard {public ushort vk,scan;public uint flags,time; public UIntPtr extra;}
        [StructLayout(LayoutKind.Sequential)] public struct Mouse {public int x,y;public uint data,flags,time; public UIntPtr extra;}
        public static bool Pressed(int v) => (GetAsyncKeyState(v)&0x8000)!=0;
        public static int Mods() => (Pressed(17)?Keys.Ctrl:0)|(Pressed(18)?Keys.Alt:0)|(Pressed(16)?Keys.Shift:0)|((Pressed(91)||Pressed(92))?Keys.Win:0);
        public static int ButtonVk(int b) => b==1?1:b==2?2:b==3?4:b==4?5:6;
    }

    sealed class Capture
    {
        public readonly Macro Output=new Macro();
        readonly HashSet<int> held=new HashSet<int>();
        readonly byte[] state=new byte[256];
        readonly bool movement;
        readonly int epoch;
        int lastMove=-100;
        public Capture(bool movement,int epoch)
        {
            this.movement=movement;this.epoch=epoch;
            if(movement)Output.Origin=PointerOrigin.Read();
            foreach(int k in new[]{20,144,145}) state[k]=(byte)(Native.GetKeyState(k)&1);
        }
        public int Elapsed => Math.Max(Output.Events.Count>0?Output.Events[Output.Events.Count-1].T:0, Math.Max(0,unchecked(Environment.TickCount-epoch)));
        public void Add(Hit h,int tick)
        {
            int t=Math.Max(0,unchecked(tick-epoch));
            if(Output.Events.Count>0)t=Math.Max(t,Output.Events[Output.Events.Count-1].T);
            if(h.Kind==Kind.Move) {
                if(!movement || t-lastMove<8)return;
                lastMove=t;
            }
            if(h.Up && !held.Remove(h.Id))return;
            bool first=h.Down && held.Add(h.Id);
            h.T=t;
            if(h.IsKey && h.Code>=0 && h.Code<state.Length) {
                int k=h.Code;
                if(first && (k==20||k==144||k==145))state[k]^=1;
                state[k]=(byte)((state[k]&1)|(h.Down?128:0));
                if(k>=160 && k<=165) {
                    int pair=k&~1;
                    state[16+(k-160)/2]=(byte)(state[pair]|state[pair+1]);
                }
                if(h.Down && !h.Modifier) h.Text=Translate(h);
            }
            Output.Events.Add(h);
        }
        string Translate(Hit h)
        {
            if(((state[17]|state[18])&128)!=0 && (state[165]&128)==0)return null;
            var text=new StringBuilder(8);
            var layout=Native.GetKeyboardLayout(Native.GetWindowThreadProcessId(Native.GetForegroundWindow(),IntPtr.Zero));
            int n=Native.ToUnicodeEx((uint)h.Code,(uint)h.Scan,state,text,8,4,layout);
            if(n<=0 || text.Length==0 || char.IsControl(text[0]))return null;
            return text.ToString();
        }
        public Macro Finish(int elapsed)
        {
            Output.Duration=Math.Max(elapsed,Output.Events.Count==0?0:Output.Events[Output.Events.Count-1].T);
            return Editing.Slice(Output,0,Output.Duration);
        }
    }

    // Hooks exist only for a visible recording, an enabled shortcut, or an active transport.
    // The idle shortcut path compares the requested trigger and never builds a recording.
    sealed class InputRouter : IDisposable
    {
        readonly Native.Proc kproc,mproc;
        readonly Dispatcher ui;
        IntPtr keyHook,mouseHook;
        public IntPtr Editor,Overlay;
        public volatile bool TestFocus;
        public bool Busy,Waiting,Dialog;
        public Capture Recording;
        public Macro[] Active=Array.Empty<Macro>();
        public Action Stop,Cancel,Disable;
        public Action<Macro> Trigger;
        int swallowed=-1,solo=-1;
        Macro waitingForUp;
        bool stopping;
        public InputRouter(Dispatcher ui) {this.ui=ui;kproc=Keyboard;mproc=Mouse;}
        public void Sync()
        {
            bool keyboard=Recording!=null||Busy||Waiting||Active.Length!=0;
            bool mouse=Recording!=null||Active.Any(m=>m.Bind.Mouse)||Active.Any(m=>!m.Bind.Mouse && Keys.Mod(m.Bind.Code)!=0);
            Ensure(ref keyHook,keyboard,13,kproc);
            Ensure(ref mouseHook,mouse,14,mproc);
            swallowed=solo=-1;waitingForUp=null;stopping=false;
        }
        static void Ensure(ref IntPtr handle,bool required,int type,Native.Proc proc)
        {
            if(required && handle==IntPtr.Zero) {
                handle=Native.SetWindowsHookEx(type,proc,Native.GetModuleHandle(null),0);
                if(handle==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            if(!required && handle!=IntPtr.Zero) {Native.UnhookWindowsHookEx(handle);handle=IntPtr.Zero;}
        }
        void Post(Action a) { if(a!=null)ui.BeginInvoke(DispatcherPriority.Input,a); }
        void RequestStop() {if(!stopping) {stopping=true;Post(Stop);}}
        IntPtr Keyboard(int n,IntPtr msg,IntPtr data)
        {
            if(n>=0)try {
                var k=Marshal.PtrToStructure<Native.KeyData>(data);
                if((k.flags&16)==0) {
                    int code=(int)k.code;
                    bool down=(k.flags&128)==0;
                    if(Recording!=null) {
                        if(code==119) { if(down)RequestStop();return (IntPtr)1; }
                        if(!stopping) Recording.Add(new Hit{Kind=down?Kind.KeyDown:Kind.KeyUp,Code=code,Scan=(int)k.scan,Ext=(k.flags&1)!=0},(int)k.time);
                    } else if((Busy||Waiting) && code==27) {
                        if(down)Post(Cancel);return (IntPtr)1;
                    } else if(Waiting && code==119) {
                        if(down)Post(Cancel);return (IntPtr)1;
                    } else if(Active.Length>0 && code==123 && down && Native.Mods()==(Keys.Ctrl|Keys.Shift)) {
                        Post(Disable);return (IntPtr)1;
                    } else if(Active.Length>0 && Match(code,false,down,false))return (IntPtr)1;
                }
            }catch(Exception){if(Recording!=null)RequestStop();}
            return Native.CallNextHookEx(IntPtr.Zero,n,msg,data);
        }
        IntPtr Mouse(int n,IntPtr msg,IntPtr data)
        {
            if(n>=0)try {
                int wm=msg.ToInt32();
                if(wm==0x200 && Recording==null)return Native.CallNextHookEx(IntPtr.Zero,n,msg,data);
                var m=Marshal.PtrToStructure<Native.MouseData>(data);
                if((m.flags&1)==0) {
                    bool down=wm==0x201||wm==0x204||wm==0x207||wm==0x20B;
                    bool up=wm==0x202||wm==0x205||wm==0x208||wm==0x20C;
                    int btn=wm<=0x202?1:wm<=0x205?2:wm<=0x208?3:3+(int)(m.data>>16);
                    if(Recording!=null && !stopping) {
                        bool over=Overlay!=IntPtr.Zero && Native.GetWindowRect(Overlay,out var rect) && rect.Contains(m.pt.x,m.pt.y);
                        if((!over||up) && (down||up||wm==0x200||wm==0x20A||wm==0x20E)) {
                            var h=new Hit {X=m.pt.x,Y=m.pt.y,Kind=down?Kind.MouseDown:up?Kind.MouseUp:wm==0x200?Kind.Move:wm==0x20A?Kind.Wheel:Kind.Tilt,
                                Code=(down||up)?btn:wm==0x200?0:(short)(m.data>>16)};
                            Recording.Add(h,(int)m.time);
                        }
                    } else if((down||up) && Active.Length>0) {
                        bool inside=Native.GetAncestor(Native.WindowFromPoint(m.pt),2)==Editor;
                        if(Match(btn,true,down,inside))return (IntPtr)1;
                    }
                }
            }catch(Exception){if(Recording!=null)RequestStop();}
            return Native.CallNextHookEx(IntPtr.Zero,n,msg,data);
        }
        internal bool Match(int code,bool mouse,bool down,bool inside)
        {
            int id=mouse?512+code:code;
            if(down && solo!=id)solo=-1;
            if(swallowed==id) {
                if(!down) {
                    var chosen=waitingForUp;
                    swallowed=-1;waitingForUp=null;
                    if(!Busy && !Waiting && !Dialog && chosen!=null)Post(()=>Trigger(chosen));
                }
                return true;
            }
            if(Busy||Waiting||Dialog||swallowed>=0||inside)return false;
            if(Native.GetForegroundWindow()==Editor && ((!mouse && !TestFocus) || (mouse && code<=2)))return false;
            int mod=mouse?0:Keys.Mod(code);
            if(!down && solo!=id)return false;
            foreach(var m in Active) {
                var b=m.Bind;
                if(b.Code!=code||b.Mouse!=mouse||(Native.Mods()&~mod)!=b.Mods)continue;
                if(mod!=0) {
                    if(down)solo=id;
                    else { solo=-1;Post(()=>Trigger(m)); }
                    return false;
                }
                if(!down)return false;
                swallowed=id;waitingForUp=m;return true;
            }
            return false;
        }
        public void Dispose()
        {
            Ensure(ref keyHook,false,13,kproc);
            Ensure(ref mouseHook,false,14,mproc);
            Recording=null;Active=Array.Empty<Macro>();
        }
    }

    static class Replay
    {
        public static Native.Input Encode(Hit h)
        {
            var result=new Native.Input();
            if(h.IsKey) {
                result.type=1;
                result.u.key=new Native.Keyboard { vk=(ushort)h.Code,scan=(ushort)h.Scan,
                    flags=(h.Ext?1u:0)|(h.Up?2u:0) };
            } else {
                int w=Native.GetSystemMetrics(78),height=Native.GetSystemMetrics(79);
                int ox=Native.GetSystemMetrics(76),oy=Native.GetSystemMetrics(77);
                uint flags=0xC001, data=0; // absolute coordinates over the virtual desktop
                if(h.Kind==Kind.Wheel||h.Kind==Kind.Tilt){flags|=h.Kind==Kind.Wheel?0x800u:0x1000u;data=unchecked((uint)h.Code);}
                else if(h.Kind!=Kind.Move) {
                    uint button=h.Code==1?2u:h.Code==2?8u:h.Code==3?32u:128u;
                    flags|=h.Down?button:button*2;
                    if(h.Code>=4)data=(uint)(h.Code-3);
                }
                result.u.mouse=new Native.Mouse {x=Normalize(h.X-ox,w),y=Normalize(h.Y-oy,height),flags=flags,data=data};
            }
            return result;
        }
        static int Normalize(int v,int size) => (int)Math.Max(0,Math.Min(65535,(v+0.5)*65536/Math.Max(1,size)));
        public static void Send(Hit h)
        {
            var inputs=new[]{Encode(h)};
            if(Native.SendInput(1,inputs,Marshal.SizeOf<Native.Input>())!=1)
                throw new InvalidOperationException(L.T("Windows zablokował odtwarzanie. Wybierz zwykłe okno bez uprawnień administratora."));
        }
        public static void Run(Macro macro,CancellationToken cancel,Action<Hit> emit,Action<int> waitUntil)
        {
            var held=new List<Hit>();
            int x=0,y=0;
            try {
                foreach(var h in macro.Events) {
                    waitUntil(h.T);cancel.ThrowIfCancellationRequested();
                    emit(h);
                    if(h.Down && !held.Exists(a=>a.Id==h.Id))held.Add(h);
                    else if(h.Up)held.RemoveAll(p=>p.Id==h.Id);
                    if(!h.IsKey){x=h.X;y=h.Y;}
                }
                waitUntil(macro.Duration);
            }finally{
                for(int i=held.Count-1;i>=0;i--) {
                    var release=held[i].Release(0);
                    if(!release.IsKey){release.X=x;release.Y=y;}
                    try {emit(release);}catch(Exception){}
                }
            }
        }
        public static Task Play(Macro m,CancellationToken token,Stopwatch clock,Action<Hit> send)
        {
            return Task.Run(()=>{
                clock.Restart();
                Run(m,token,send,ms=>{
                    while(true) {
                        token.ThrowIfCancellationRequested();var left=ms-clock.Elapsed.TotalMilliseconds;
                        if(left<=0)break;
                        if(left>3)token.WaitHandle.WaitOne((int)Math.Min(left-2,100));
                        else Thread.SpinWait(100);
                    }
                });
            });
        }
    }
}
