using System;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Threading.Tasks;
using System.Diagnostics;

class Native {
 [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint vk);
 [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 [DllImport("user32")] public static extern bool SetProcessDPIAware();
 [DllImport("user32")] public static extern short GetAsyncKeyState(int vk);
 [DllImport("user32")] public static extern uint GetClipboardSequenceNumber();
 [DllImport("user32")] static extern uint MapVirtualKey(uint code,uint type);
 [DllImport("user32")] public static extern uint SendInput(uint count,Input[] keys,int size);
 [StructLayout(LayoutKind.Explicit,Size=40)] public struct Input {
  [FieldOffset(0)]public uint type;
  [FieldOffset(8)]public ushort vk;
  [FieldOffset(10)]public ushort scan;
  [FieldOffset(12)]public uint flags;
  public Input(ushort k,bool up){type=1;vk=k;scan=(ushort)MapVirtualKey(k,0);flags=up?2u:0u;}
 }
 public static bool Down(int vk){return GetAsyncKeyState(vk)<0;}
 public static bool Ready(){return !Down(16)&&!Down(17)&&!Down(18)&&!Down(91)&&!Down(92)&&!Down(1);}
 public static async Task Paste(string value,IntPtr target){
  if(!Ready()||GetForegroundWindow()!=target)return;
  uint before=GetClipboardSequenceNumber();
  var original=Clipboard.GetDataObject();
  var backup=new DataObject();
  if(original!=null)foreach(var fmt in original.GetFormats(false)){
   if(fmt=="PersistentObject"||fmt=="System.Serializable")throw new Exception("Clipboard chứa dữ liệu đặc biệt. Đã hủy dán.");
   var item=original.GetData(fmt,false);
   if(item==null)throw new Exception("Không thể sao lưu clipboard.");
   backup.SetData(fmt,false,item);
  }
  if(before!=GetClipboardSequenceNumber()||!Ready()||GetForegroundWindow()!=target)return;
  Clipboard.SetText(value);
  uint seq=GetClipboardSequenceNumber();
  try{
   if(GetForegroundWindow()!=target||!Ready())return;
   var input=new[]{new Input(17,false),new Input(86,false),new Input(86,true),new Input(17,true)};
   if(SendInput(4,input,40)!=4)throw new Exception("Windows đã chặn thao tác dán.");
   await Task.Delay(550);
  }finally{
   if(seq==GetClipboardSequenceNumber()){
    if(backup.GetFormats(false).Length==0)Clipboard.Clear();else Clipboard.SetDataObject(backup,true);
   }
  }
 }
}

class Selection {
 public IntPtr Window;
 public bool Editable;
 public bool DeferredRead;
 public bool ClipboardBacked;
 internal AutomationElement EditableTarget;
 internal static Selection ChatButton(IntPtr win,Point at){
  return new Selection{Window=win,Anchor=at,DeferredRead=true,Editable=false};
 }
 internal static Selection ClipboardInput(IntPtr win,Point at,string text,AutomationElement target){
  return new Selection{Window=win,Anchor=at,Text=text,Editable=true,ClipboardBacked=true,EditableTarget=target};
 }
 public string Text;
 public Point Anchor;
 AutomationElement element;
 TextPatternRange range;
 IntPtr edit;
 int start,end;
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int n);
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,out int a,out int b,uint flags,uint timeout,out IntPtr result);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,string text,uint flags,uint timeout,out IntPtr result);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,System.Text.StringBuilder text,uint flags,uint timeout,out IntPtr result);
 internal static string EditorClass(IntPtr h){
  var name=new System.Text.StringBuilder(128);
  if(h==IntPtr.Zero||GetClassName(h,name,128)==0)return "";
  return name.ToString().ToLowerInvariant();
 }
 internal static bool IsRich(string cls){
  cls=cls.ToLowerInvariant();
  if(cls.StartsWith("windowsforms10."))cls=cls.Substring(15).Split('.')[0];
  switch(cls){
   case "richedit":case "richedit20w":case "richedit20a":case "richedit50w":
   case "richeditd2d":case "richeditd2dpt":return true;
   default:return false;
  }
 }
 static bool EditBox(IntPtr h){
  string cls=EditorClass(h);
  return cls=="edit"||cls.StartsWith("windowsforms10.edit.")||IsRich(cls);
 }
 [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string name);
 static IntPtr ActiveEdit(IntPtr win,uint thread){
  var info=new ThreadInfo{size=Marshal.SizeOf(typeof(ThreadInfo))};
  if(GetGUIThreadInfo(thread,ref info)&&EditBox(info.focus)&&GetAncestor(info.focus,2)==win)return info.focus;
  // Classic Notepad uses one direct EDIT child. Do not confuse a Find dialog with the editor.
  var name=new System.Text.StringBuilder(64);
  if(GetClassName(win,name,64)==0||!name.ToString().Equals("Notepad",StringComparison.OrdinalIgnoreCase))return IntPtr.Zero;
  var child=FindWindowEx(win,IntPtr.Zero,"Edit",null);
  if(child==IntPtr.Zero||!IsWindowEnabled(child)||info.focus!=IntPtr.Zero&&info.focus!=child)return IntPtr.Zero;
  return child;
 }
 static Selection ReadEdit(IntPtr win,AutomationElement e,IntPtr h){
  int style=GetWindowLong(h,-16);
  if((style&0x20)!=0||!IsWindowEnabled(h))return null;
  int a,b;IntPtr result;
  if(SendMessageTimeout(h,0xB0,out a,out b,2,250,out result)==IntPtr.Zero||a<0||b<=a||b-a>20000)return null;
  // ES_READONLY is authoritative for a native EDIT. A multiline UIA provider
  // may expose only TextPattern or a read-only ValuePattern for the same HWND.
  string all;
  string cls=EditorClass(h);
  bool rich=IsRich(cls);
  bool modern=rich&&cls!="richedit"&&!cls.StartsWith("windowsforms10.richedit.");
  if(b<=4194304){
   // RichEdit 2+ indexes each line break as one character. WM_GETTEXT
   // can expand CR to CRLF, so request enough space before mapping offsets.
   int capacity=(modern?2*b:b)+1;
   var buffer=new System.Text.StringBuilder(capacity);
   if(SendMessageTimeout(h,13,(IntPtr)capacity,buffer,2,250,out result)==IntPtr.Zero)return null;
   all=buffer.ToString();
  }else{
   object vp;
   if(e==null)e=AutomationElement.FromHandle(h);
   if(!e.TryGetCurrentPattern(ValuePattern.Pattern,out vp))return null;
   all=((ValuePattern)vp).Current.Value;
  }
  if(modern)all=all.Replace("\r\n","\r");
  if(b>all.Length||Native.GetForegroundWindow()!=win)return null;
  if(rich){
   int from,to;
   if(SendMessageTimeout(h,0xB0,out from,out to,2,250,out result)==IntPtr.Zero||a!=from||b!=to)return null;
  }
  string part=all.Substring(a,b-a);
  if(modern)part=part.Replace("\r","\n");
  if(String.IsNullOrWhiteSpace(part))return null;
  return new Selection{Window=win,Editable=(style&0x800)==0,element=e,Text=part,Anchor=Cursor.Position,edit=h,start=a,end=b};
 }
 [DllImport("user32.dll")] static extern bool IsWindowUnicode(IntPtr hwnd);
 internal bool WriteEdit(string value){
  if(!Editable||edit==IntPtr.Zero||Window!=Native.GetForegroundWindow()||!Matches(ReadEdit(Window,element,edit)))return false;
  IntPtr result;
  if(!IsWindowUnicode(edit)&&System.Text.Encoding.Default.GetString(System.Text.Encoding.Default.GetBytes(value))!=value)return false;
  if(IsRich(EditorClass(edit)))value=value.Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n");
  return SendMessageTimeout(edit,0xC2,(IntPtr)1,value,2,500,out result)!=IntPtr.Zero;
 }
 public async Task Replace(string text){
  if(!Editable)return;
  if(ClipboardBacked){
   if(!Native.Ready()||Window!=Native.GetForegroundWindow())throw new Exception("Could not replace the selected text.");
   await Native.Paste(text,Window);return;
  }
  if(edit==IntPtr.Zero){await Native.Paste(text,Window);return;}
  if(!Native.Ready()||Window!=Native.GetForegroundWindow()||!await Task.Run(()=>Matches(Read()))||!WriteEdit(text))
   throw new Exception("Không thể thay văn bản.");
 }
 [StructLayout(LayoutKind.Sequential)]
 struct ThreadInfo{
  public int size,flags;
  public IntPtr active,focus,capture,menu,move,caret;
  public int left,top,right,bottom;
 }
 [DllImport("user32")] static extern bool GetGUIThreadInfo(uint thread,ref ThreadInfo info);
 [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint process);
 [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flag);
 static bool InWindow(Point p,IntPtr window){
  return GetAncestor(WindowFromPoint(p),2)==GetAncestor(window,2);
 }
 static bool FocusIsInside(AutomationElement element,AutomationElement focus){
  if(element==null||focus==null)return false;
  try{
   var focused=focus;
   var ancestor=focus;
   for(int depth=0;ancestor!=null&&depth<12;depth++){
    if(Automation.Compare(element,ancestor))return true;
    ancestor=TreeWalker.RawViewWalker.GetParent(ancestor);
   }
   // Some providers report a focused document/editor container while the
   // selected TextPattern range belongs to one of its child elements.
   var child=element;
   for(int depth=0;child!=null&&depth<12;depth++){
    if(Automation.Compare(child,focused))return true;
    child=TreeWalker.RawViewWalker.GetParent(child);
   }
  }catch{}
  return false;
 }
 static bool FocusIsEditable(AutomationElement focus){
  if(focus==null)return false;
  try{
   var state=focus.Current;
   if(state.IsPassword||!state.IsEnabled)return false;
   object pattern;
   if(focus.TryGetCurrentPattern(ValuePattern.Pattern,out pattern))
    return !((ValuePattern)pattern).Current.IsReadOnly;
   return state.ControlType==ControlType.Edit;
  }catch{return false;}
 }
 static bool FocusOverlapsSelection(AutomationElement focus,TextPatternRange range,Point probe){
  if(!FocusIsEditable(focus))return false;
  try{
   var bounds=focus.Current.BoundingRectangle;
   if(bounds.IsEmpty)return false;
   if(bounds.Contains(new System.Windows.Point(probe.X,probe.Y)))return true;
   var boxes=range.GetBoundingRectangles();
   if(boxes!=null)foreach(var box in boxes)if(!box.IsEmpty&&bounds.IntersectsWith(box))return true;
  }catch{}
  return false;
 }
 static Selection FromPattern(IntPtr win,AutomationElement e,bool allowReadOnly,AutomationElement focus,Point probe){
  object pattern;
  if(!e.TryGetCurrentPattern(TextPattern.Pattern,out pattern))return null;
  var ranges=((TextPattern)pattern).GetSelection();
  if(ranges==null||ranges.Length!=1)return null;
  var r=ranges[0];
  if(r.CompareEndpoints(TextPatternRangeEndpoint.Start,r,TextPatternRangeEndpoint.End)==0)return null;
  bool rangeEditable=false,readonlyKnown=false;
  try{
   object ro=r.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
   readonlyKnown=ro is bool;
   rangeEditable=ro is bool&&!(bool)ro;
   if(e.TryGetCurrentPattern(ValuePattern.Pattern,out pattern)){
    bool isReadOnly=((ValuePattern)pattern).Current.IsReadOnly;
    readonlyKnown=isReadOnly||ro is bool;
    if(isReadOnly)rangeEditable=false;
    else if(ro==AutomationElement.NotSupported)rangeEditable=true;
   }
  }catch{rangeEditable=false;readonlyKnown=true;}
  bool overlap=FocusOverlapsSelection(focus,r,probe);
  bool belongs=FocusIsInside(e,focus)||overlap;
  bool editable=belongs&&(rangeEditable||!readonlyKnown&&FocusIsEditable(focus));
  if(!allowReadOnly&&!editable)return null;
  string text=r.GetText(20001);
  if(String.IsNullOrWhiteSpace(text)||text.Length>20000)return null;
  Point anchor=probe;
  try{
   var boxes=r.GetBoundingRectangles();
   if(boxes!=null&&boxes.Length>0){
    var rect=boxes[boxes.Length-1];
    var corner=new Point((int)rect.Right,(int)rect.Bottom);
    if(!rect.IsEmpty&&rect.Height>0&&Screen.FromPoint(corner).Bounds.Contains(corner))anchor=corner;
   }
  }catch{/* Some providers return text but no selection rectangles. */}
  if(win!=Native.GetForegroundWindow())return null;
  return new Selection{Window=win,Editable=editable,Text=text,element=e,range=r,Anchor=anchor};
 }
 // Always resolve the focused editor first, even when both icons are enabled.
 // Walking the document tree is strictly a fallback for reading.
 static Selection Editor(IntPtr win,AutomationElement focus,Point probe){
  if(focus==null||focus.Current.IsPassword||!focus.Current.IsEnabled)return null;
  var handle=(IntPtr)focus.Current.NativeWindowHandle;
  if(EditBox(handle)){
   var direct=ReadEdit(win,focus,handle);
   if(direct!=null)return direct;
   if((GetWindowLong(handle,-16)&0x20)!=0)return null;
  }
  return FromPattern(win,focus,true,focus,probe);
 }
 public static Selection Read(bool allowReadOnly=false,Point? at=null){
  IntPtr win=Native.GetForegroundWindow();
  uint process;
  uint thread=GetWindowThreadProcessId(win,out process);
  if(win==IntPtr.Zero||thread==0||process==Process.GetCurrentProcess().Id)return null;
  Point probe=at??Cursor.Position;
  var info=new ThreadInfo{size=Marshal.SizeOf(typeof(ThreadInfo))};
  bool hasFocus=GetGUIThreadInfo(thread,ref info)&&info.focus!=IntPtr.Zero;
  IntPtr editHandle=ActiveEdit(win,thread);
  if(editHandle!=IntPtr.Zero){
   if((GetWindowLong(editHandle,-16)&0x20)!=0)return null;
   try{
    var native=ReadEdit(win,null,editHandle);
    if(native!=null)return (native.Editable||allowReadOnly)?native:null;
   }catch{}
  }
  AutomationElement focus=null;
  try{
   focus=AutomationElement.FocusedElement;
   if(focus!=null){
    if(focus.Current.IsPassword||focus.Current.ProcessId==Process.GetCurrentProcess().Id)return null;
    var direct=Editor(win,focus,probe);
    if(direct!=null)return (direct.Editable||allowReadOnly)?direct:null;
   }
  }catch(ElementNotAvailableException){return null;}catch{}
  if(hasFocus&&EditBox(info.focus)){
   try{
    var item=ReadEdit(win,AutomationElement.FromHandle(info.focus),info.focus);
    if(item!=null)return (item.Editable||allowReadOnly)?item:null;
   }catch{}
  }
  for(int pass=0;pass<3;pass++){
   try{
    AutomationElement e;
    if(pass==0){
     if(!InWindow(probe,win))continue;
     e=AutomationElement.FromPoint(new System.Windows.Point(probe.X,probe.Y));
    }else if(pass==1)e=focus;
    else if(hasFocus)e=AutomationElement.FromHandle(info.focus);
    else continue;
    for(int depth=0;e!=null&&depth<10;depth++){
     if(e.Current.IsPassword)return null;
     if(e.Current.ProcessId==Process.GetCurrentProcess().Id)break;
     try{
      var item=FromPattern(win,e,allowReadOnly,focus,probe);
      if(item!=null)return item;
     }catch{}
     if(e.Current.ControlType==ControlType.Window)break;
     e=TreeWalker.RawViewWalker.GetParent(e);
    }
   }catch{}
  }
  return null;
 }
 // A provider can allocate a new range object per read. Compare snapshots for
 // display only. Replacement always revalidates the live range using Matches.
 public bool SameDisplay(Selection other){
  if(other==null||other.Window!=Window||other.Text!=Text||other.Editable!=Editable||edit!=other.edit)return false;
  if(edit!=IntPtr.Zero)return start==other.start&&end==other.end;
  try{if(Automation.Compare(element,other.element))return true;}catch{}
  return Anchor==other.Anchor;
 }
 public bool Matches(Selection other){
  if(edit!=IntPtr.Zero)return SameDisplay(other);
  // Different UIA elements can expose the same underlying document range
  // (for example, a chat editor child and its focused document container).
  // Compare the live ranges themselves instead of requiring identical nodes.
  try{return other!=null && Editable==other.Editable && Window==other.Window && Text==other.Text && edit==other.edit && range.Compare(other.range);}
  catch{return false;}
 }
}

class Bubble:Form {
 public bool Busy;
 bool hover;
 readonly Bitmap glyph;
 public bool Rendered{get;private set;}
 [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dst,ref Point pos,ref Size size,IntPtr src,ref Point origin,uint key,ref uint blend,uint flags);
 [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
 [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32")] static extern bool DeleteObject(IntPtr obj);
 [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
 protected override void Dispose(bool disposing){if(disposing&&glyph!=null){tip.Dispose();glyph.Dispose();}base.Dispose(disposing);}
 readonly bool reading;
 readonly ToolTip tip=new ToolTip{InitialDelay=450,ShowAlways=true};
 public void Hint(string text){tip.SetToolTip(this,text);}
 public Bubble(Icon icon,bool read=false){
  reading=read;
  Icon=icon;ShowInTaskbar=false;TopMost=true;FormBorderStyle=FormBorderStyle.None;
  StartPosition=FormStartPosition.Manual;Size=new Size(38,38);
  using(var stream=typeof(Bubble).Assembly.GetManifestResourceStream(read?"read.png":"translate.png"))
  using(var image=new Bitmap(stream))glyph=new Bitmap(image);
  Cursor=Cursors.Hand;
  MouseEnter+=delegate{hover=true;Render();};
  MouseLeave+=delegate{hover=false;Render();};
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08080080;return p;}}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x21){m.Result=(IntPtr)3;return;}base.WndProc(ref m);
 }
 public int Diameter=34;
 public bool Animate=true;
 public Bitmap Frame(){return Frame(Diameter);}
 public Bitmap Frame(int d){
  int side=d+4;
  var image=new Bitmap(side,side,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(image)){
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
   using(var shade=new SolidBrush(Color.FromArgb(30,0,0,0)))g.FillEllipse(shade,1,2,d+2,d+2);
   using(var brush=new SolidBrush(reading?(hover?Color.FromArgb(224,85,10):Color.FromArgb(249,115,22)):hover?Color.FromArgb(3,111,76):Color.FromArgb(4,135,92)))g.FillEllipse(brush,2,2,d,d);
   int logo=(int)Math.Round(d*.76);int pad=(side-logo)/2;
   g.DrawImage(glyph,new Rectangle(pad,pad,logo,logo));
   if(Busy)using(var pen=new Pen(Color.White,1.6f))g.DrawArc(pen,4,4,d-4,d-4,Animate?Environment.TickCount/3%360:0,245);
  }
  return image;
 }
 public void Render(){
  if(IsDisposed||Disposing)return;
  using(var image=Frame()){
   var bitmap=image.GetHbitmap(Color.FromArgb(0));
   var dc=CreateCompatibleDC(IntPtr.Zero);
   var prev=SelectObject(dc,bitmap);
   try{
    Point position=Location,origin=Point.Empty;Size size=image.Size;uint blend=0x01ff0000;
    Rendered=UpdateLayeredWindow(Handle,IntPtr.Zero,ref position,ref size,dc,ref origin,0,ref blend,2);
   }finally{SelectObject(dc,prev);DeleteObject(bitmap);DeleteDC(dc);}
  }
 }
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 public void Display(Point p,int count=1,int index=0){
  Size=new Size(Diameter+4,Diameter+4);
  var a=Screen.FromPoint(p).WorkingArea;
  Location=new Point(Math.Max(a.Left,Math.Min(a.Right-count*(Width+2)+2,p.X+8))+index*(Width+2),Math.Max(a.Top,p.Y+Height+8>a.Bottom?p.Y-60:p.Y+8));
  hover=Bounds.Contains(Cursor.Position);
  Render();
  if(!Visible)Show();
  SetWindowPos(Handle,new IntPtr(-1),Left,Top,Width,Height,0x0010|0x0040);
  if(!Rendered)Render();
 }
}












