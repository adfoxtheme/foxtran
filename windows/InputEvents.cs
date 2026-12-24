using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;

sealed class Gesture {
 Point start,last;
 bool pressed,repeat,prior;
 public bool LastWasDrag{get;private set;}
 int stamp;
 IntPtr window;
 public void Reset(){pressed=prior=false;}
 public void Down(Point p,int time,IntPtr target){
  Size tolerance=SystemInformation.DoubleClickSize;
  repeat=prior && target==window && (uint)(time-stamp)<=SystemInformation.DoubleClickTime &&
    Math.Abs(p.X-last.X)<=tolerance.Width/2 && Math.Abs(p.Y-last.Y)<=tolerance.Height/2;
  pressed=true;start=p;window=target;prior=false;
 }
 public bool Up(Point p,int time,IntPtr target){
  LastWasDrag=false;
  if(!pressed)return false;
  pressed=false;
  // Ignore small pointer jitter and click movement. This is close to the
  // Windows drag threshold and prevents ordinary clicks from probing UIA.
  bool dragged=Math.Abs(p.X-start.X)>=5||Math.Abs(p.Y-start.Y)>=5;
  LastWasDrag=dragged;
  prior=!dragged;last=p;stamp=time;window=target;
  return dragged||repeat;
 }
 public static bool Keyboard(int key,bool ctrl,bool shift){
  return (ctrl&&key==65)||(shift&&key>=33&&key<=40);
 }
}

// Dispatch only button edges and shortcut states. Never block the hook on UIA or rendering.
sealed class InputEvents:IDisposable {
 delegate IntPtr Hook(int code,IntPtr message,IntPtr data);
 delegate void WinEvent(IntPtr hook,uint evt,IntPtr window,int objectId,int childId,uint thread,uint time);
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookExW(int type,Hook callback,IntPtr module,uint thread);
 [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr handle);
 [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr handle,int code,IntPtr message,IntPtr data);
 [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEvent callback,uint process,uint thread,uint flags);
 [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr handle);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
 [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandleW(IntPtr name);
 [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
 readonly Hook mouse,keyboard;
 readonly WinEvent selectionEvent;
 IntPtr mh,kh,eh;
 readonly Control owner;
 readonly Thread worker;
 readonly ManualResetEventSlim ready=new ManualResetEventSlim(false);
 volatile bool disposed;
 uint threadId;
 [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread,int message,IntPtr wp,IntPtr lp);
 readonly Gesture gesture=new Gesture();
 public Point? ReleasePoint{get;private set;}
 public Point? PressPoint{get;private set;}
 public bool DragSelection{get;private set;}
 readonly Func<Point,bool> inside;
 readonly Action<bool> change;
 public InputEvents(Func<Point,bool> inside,Action<bool> change,Control target=null){
  this.inside=inside;this.change=change;owner=target;
  mouse=Mouse;keyboard=Keyboard;selectionEvent=SelectionChanged;
  worker=new Thread(Listen){IsBackground=true,Name="Foxtran input"};
  worker.SetApartmentState(ApartmentState.STA);worker.Start();ready.Wait();
 }
 void Listen(){
  threadId=GetCurrentThreadId();
  using(var host=new Control()){
   var handle=host.Handle;
   var mod=GetModuleHandleW(IntPtr.Zero);
   mh=SetWindowsHookExW(14,mouse,mod,0);
   kh=SetWindowsHookExW(13,keyboard,mod,0);
   // Selection changes cover keyboard-only selection and controls whose key
   // navigation differs from the usual Shift+Arrow/Ctrl+A combinations.
   // The callback only posts a signal; all accessibility work happens later.
   eh=SetWinEventHook(0x8006,0x8007,IntPtr.Zero,selectionEvent,0,0,0);
   ready.Set();
   try{if(!disposed)Application.Run();}
   finally{
    if(mh!=IntPtr.Zero)UnhookWindowsHookEx(mh);
    if(kh!=IntPtr.Zero)UnhookWindowsHookEx(kh);
    if(eh!=IntPtr.Zero)UnhookWinEvent(eh);
   }
  }
 }
 void SelectionChanged(IntPtr hook,uint evt,IntPtr window,int objectId,int childId,uint thread,uint time){
  if(disposed||window==IntPtr.Zero||objectId!=-4)return;
  uint process;
  if(GetWindowThreadProcessId(window,out process)==0||process==GetCurrentProcessId())return;
  Dispatch(()=>change(true));
 }
 void Dispatch(Action action){
  if(disposed)return;
  if(owner==null){action();return;}
  try{owner.BeginInvoke((Action)delegate{if(!disposed)action();});}
  catch(InvalidOperationException){/* UI thread shutting down. */}
 }
 public bool Active{get{return mh!=IntPtr.Zero&&kh!=IntPtr.Zero;}}
 IntPtr Mouse(int code,IntPtr msg,IntPtr data){
  int m=(int)msg;
  if(code>=0&&(m==513||m==514||m==516||m==519||m==522||m==526)){
   var p=new Point(Marshal.ReadInt32(data),Marshal.ReadInt32(data,4));
   int timestamp=Marshal.ReadInt32(data,16);
   Dispatch(()=>HandleMouse(m,p,timestamp));
  }
  return CallNextHookEx(IntPtr.Zero,code,msg,data);
 }
 void HandleMouse(int m,Point p,int time){
  if(m==513){
   if(inside(p)){gesture.Reset();PressPoint=null;return;}
   PressPoint=p;gesture.Down(p,time,Native.GetForegroundWindow());change(false);
  }else if(m==514){
   if(gesture.Up(p,time,Native.GetForegroundWindow())){
    ReleasePoint=p;
    DragSelection=gesture.LastWasDrag;
    try{change(true);}finally{ReleasePoint=null;DragSelection=false;}
   }
   PressPoint=null;
  }else{gesture.Reset();PressPoint=null;change(false);}
 }
 IntPtr Keyboard(int code,IntPtr msg,IntPtr data){
  if(code>=0&&((int)msg==256||(int)msg==260)){
   bool select=Gesture.Keyboard(Marshal.ReadInt32(data),Native.Down(17),Native.Down(16));
   Dispatch(delegate{if(!PressPoint.HasValue){gesture.Reset();change(select);}});
  }
  return CallNextHookEx(IntPtr.Zero,code,msg,data);
 }
 public void Dispose(){
  if(disposed)return;
  disposed=true;
  PostThreadMessage(threadId,0x12,IntPtr.Zero,IntPtr.Zero);
  worker.Join(1000);ready.Dispose();
 }
}
