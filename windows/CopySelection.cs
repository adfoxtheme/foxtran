using System;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;

static class CopySelection {
 [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 static bool SameExecutable(uint first,uint second){
  if(first==0||second==0)return false;
  if(first==second)return true;
  try{
   using(var a=Process.GetProcessById((int)first))
   using(var b=Process.GetProcessById((int)second))
    return String.Equals(a.MainModule.FileName,b.MainModule.FileName,StringComparison.OrdinalIgnoreCase);
  }catch{return false;}
 }
 static bool Related(AutomationElement a,AutomationElement b){
  try{
   var node=a;
   for(int i=0;node!=null&&i<12;i++,node=TreeWalker.RawViewWalker.GetParent(node))if(Automation.Compare(node,b))return true;
   node=b;
   for(int i=0;node!=null&&i<12;i++,node=TreeWalker.RawViewWalker.GetParent(node))if(Automation.Compare(node,a))return true;
  }catch{}
  return false;
 }
 internal static AutomationElement EditableTargetAt(IntPtr window,System.Drawing.Point point){
  try{
   if(window==IntPtr.Zero||window!=Native.GetForegroundWindow())return null;
   uint source;GetWindowThreadProcessId(window,out source);
   var focus=AutomationElement.FocusedElement;
   if(focus==null)return null;
   var state=focus.Current;
   if(state.IsPassword||!state.IsEnabled||state.ProcessId==Process.GetCurrentProcess().Id||!SameExecutable(source,(uint)state.ProcessId))return null;
   bool editable=state.ControlType==ControlType.Edit;
   object pattern;
   if(focus.TryGetCurrentPattern(ValuePattern.Pattern,out pattern))editable=!((ValuePattern)pattern).Current.IsReadOnly;
   if(!editable&&focus.TryGetCurrentPattern(TextPattern.Pattern,out pattern)){
    var ranges=((TextPattern)pattern).GetSelection();
    if(ranges!=null&&ranges.Length==1&&ranges[0].CompareEndpoints(TextPatternRangeEndpoint.Start,ranges[0],TextPatternRangeEndpoint.End)!=0){
     object readOnly=ranges[0].GetAttributeValue(TextPattern.IsReadOnlyAttribute);
     editable=readOnly is bool&&!(bool)readOnly;
    }
   }
   if(!editable)return null;
   var bounds=state.BoundingRectangle;
   if(!bounds.IsEmpty){
    bounds.Inflate(8,8);
    if(!bounds.Contains(new System.Windows.Point(point.X,point.Y)))return null;
   }else{
    var under=AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y));
    if(under==null||!Related(focus,under))return null;
   }
   return focus;
  }catch{return null;}
 }
 internal static bool SameEditableTarget(IntPtr window,System.Drawing.Point point,AutomationElement expected){
  if(expected==null||window!=Native.GetForegroundWindow())return false;
  var current=EditableTargetAt(window,point);
  try{return current!=null&&Related(expected,current);}catch{return false;}
 }
 internal static bool IsTelegram(IntPtr window){
  uint pid;
  if(window==IntPtr.Zero||GetWindowThreadProcessId(window,out pid)==0)return false;
  try{using(var proc=Process.GetProcessById((int)pid))return proc.ProcessName.Equals("Telegram",StringComparison.OrdinalIgnoreCase);}
  catch{return false;}
 }
 internal static bool CanOffer(IntPtr window){
  if(window!=Native.GetForegroundWindow())return false;
  try{
   var e=AutomationElement.FocusedElement;
   if(e==null)return IsTelegram(window);
   var state=e.Current;
   if(state.IsPassword||!state.IsEnabled||state.ProcessId==Process.GetCurrentProcess().Id)return false;
   if(IsTelegram(window))return true;
   object pattern;
   if(e.TryGetCurrentPattern(ValuePattern.Pattern,out pattern)&&!((ValuePattern)pattern).Current.IsReadOnly)return true;
   // Keep the fallback narrow: generic Document/Text/Pane focus also occurs
   // after ordinary clicks when there is no selected text.
   return state.ControlType==ControlType.Edit;
  }catch(ElementNotAvailableException){return true;}
  catch{return false;}
 }
 internal static bool CanRead(IntPtr window,bool telegram){
  try{
   if(window!=Native.GetForegroundWindow())return false;
   var e=AutomationElement.FocusedElement;
   if(e==null)return telegram&&IsTelegram(window);
   if(e.Current.IsPassword||e.Current.ProcessId==Process.GetCurrentProcess().Id)return false;
   uint pid;GetWindowThreadProcessId(window,out pid);
   // Qt can keep focus in an empty composer while a chat message is selected.
   if(telegram)return pid==e.Current.ProcessId && IsTelegram(window);
   if(!e.Current.IsEnabled)return false;
   return true;
  }catch{return false;}
 }
 internal static bool Fresh(uint before,uint after,uint source,uint owner){
  return before!=after&&SameExecutable(source,owner);
 }
 internal enum Failure {None,Focus,Clipboard,Format,Blocked,Timeout,Changed,TooLong,Restore}
 internal static string Describe(Failure reason,Config c){
  switch(reason){
   case Failure.Focus:return c.T("Telegram không còn là cửa sổ đang chọn hoặc ô nhập được bảo vệ.","Telegram lost focus or the input is protected.");
   case Failure.Clipboard:return c.T("Clipboard đang bận. Hãy thử lại.","Clipboard is busy. Try again.");
   case Failure.Format:return c.T("Foxtran không thể sao lưu định dạng clipboard hiện tại nên đã giữ nguyên dữ liệu.","Foxtran left your clipboard unchanged because its format cannot be backed up.");
   case Failure.Blocked:return c.T("Windows không cho gửi Ctrl + C tới Telegram.","Windows blocked Ctrl + C in Telegram.");
   case Failure.Changed:return c.T("Ứng dụng khác đã thay đổi clipboard. Foxtran bỏ qua dữ liệu đó.","Another application changed the clipboard. Its data was ignored.");
   case Failure.TooLong:return c.T("Đoạn đã chọn dài hơn 20.000 ký tự.","Selection exceeds 20,000 characters.");
   case Failure.Restore:return c.T("Không khôi phục được toàn bộ clipboard.","The clipboard could not be fully restored.");
   default:return c.T("Telegram chưa trả về văn bản mới sau Ctrl + C.","Telegram did not return new text after Ctrl + C.");
  }
 }
 internal sealed class Result {
  public string Text;
  public Failure Reason=Failure.Focus;
 }
 // Only on an explicit read request. Never fall back to an old clipboard value.
 public static async Task<Result> TryRead(IntPtr window,IntPtr host,bool telegram){
  var result=new Result();
  for(int i=0;i<75&&!Native.Ready();i++)await Task.Delay(20);
  if(!Native.Ready()||!await SelectionProbe.Check(()=>CanRead(window,telegram)))return result;
  uint source;GetWindowThreadProcessId(window,out source);
  for(int attempt=0;attempt<6;attempt++){
   using(var backup=new ClipSnapshot()){
    if(!backup.Capture(host)){
     if(backup.Unsupported){result.Reason=Failure.Format;return result;}
     await Task.Delay(30);continue;
    }
    if(window!=Native.GetForegroundWindow()||!Native.Ready())return result;
    uint before=backup.Sequence;
    if(before!=Native.GetClipboardSequenceNumber()){result.Reason=Failure.Changed;return result;}
    // Ctrl+Insert is a less commonly intercepted copy gesture. Fall back to
    // Ctrl+C only if the target did not update the clipboard promptly.
    var inputs=new[]{new Native.Input(17,false),new Native.Input(45,false),new Native.Input(45,true),new Native.Input(17,true)};
    uint sent=Native.SendInput(4,inputs,40);
    if(sent!=4){
     if(sent>0)Native.SendInput(2,new[]{new Native.Input(45,true),new Native.Input(17,true)},40);
     result.Reason=Failure.Blocked;return result;
    }
    result.Reason=Failure.Timeout;
    uint owned=before;
    bool copyFallback=false;
    for(int i=0;i<60;i++){
     await Task.Delay(25);
     if(Native.GetClipboardSequenceNumber()==before){
      if(i==9&&!copyFallback){
       copyFallback=true;
       var copy=new[]{new Native.Input(17,false),new Native.Input(67,false),new Native.Input(67,true),new Native.Input(17,true)};
       if(Native.SendInput(4,copy,40)!=4){result.Reason=Failure.Blocked;break;}
      }
      continue;
     }
     if(!ClipSnapshot.OpenClipboard(host))continue;
     try{
      uint owner;GetWindowThreadProcessId(GetClipboardOwner(),out owner);
      if(owner==0)continue;
      if(!Fresh(before,Native.GetClipboardSequenceNumber(),source,owner)){result.Reason=Failure.Changed;break;}
      string value=ClipSnapshot.ReadUnicode();
      // Delayed rendering by Qt can advance the sequence while we read.
      owned=Native.GetClipboardSequenceNumber();
      if(String.IsNullOrWhiteSpace(value))continue;
      if(value.Length>20000){result.Reason=Failure.TooLong;break;}
      result.Text=value;result.Reason=Failure.None;break;
     }finally{ClipSnapshot.CloseClipboard();}
    }
    if(owned!=before){
     for(int tries=0;tries<5;tries++){
      if(backup.Restore(host,owned))break;
      if(tries==4)result.Reason=Failure.Restore;
      else await Task.Delay(25);
     }
    }
    return result;
   }
  }
  result.Reason=Failure.Clipboard;return result;
 }
}
