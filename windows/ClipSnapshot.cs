using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Capture the actual Windows clipboard formats instead of asking WinForms to
// deserialize private Qt formats. No clipboard contents are written to disk.
sealed class ClipSnapshot:IDisposable {
 [DllImport("user32")] internal static extern bool OpenClipboard(IntPtr window);
 [DllImport("user32")] internal static extern bool CloseClipboard();
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClipboardFormatName(uint format,System.Text.StringBuilder label,int size);
 [DllImport("user32")] static extern bool EmptyClipboard();
 [DllImport("user32",SetLastError=true)] static extern uint EnumClipboardFormats(uint previous);
 [DllImport("user32")] static extern IntPtr GetClipboardData(uint format);
 [DllImport("user32")] static extern IntPtr SetClipboardData(uint format,IntPtr data);
 [DllImport("user32")] static extern bool IsClipboardFormatAvailable(uint format);
 [DllImport("kernel32")] static extern UIntPtr GlobalSize(IntPtr memory);
 [DllImport("kernel32")] static extern IntPtr GlobalLock(IntPtr memory);
 [DllImport("kernel32")] static extern bool GlobalUnlock(IntPtr memory);
 [DllImport("kernel32")] static extern IntPtr GlobalFree(IntPtr memory);
 [DllImport("kernel32")] static extern void SetLastError(uint code);
 [DllImport("ole32")] static extern IntPtr OleDuplicateData(IntPtr src,ushort format,uint flags);
 readonly Dictionary<uint,IntPtr> items=new Dictionary<uint,IntPtr>();
 public uint Sequence;
 public bool Unsupported;
 internal static bool IsMemoryFormat(uint f){
  return f==1||f==6||f==7||f==8||f==10||f==11||f==12||f==13||f==15||f==16||f==17||f==0x81||f>=0xc000;
 }
 public bool Capture(IntPtr host){
  if(!OpenClipboard(host))return false;
  try{
   ulong total=0;
   uint format=0;
   while(true){
    SetLastError(0);
    format=EnumClipboardFormats(format);
    if(format==0){
     if(Marshal.GetLastWin32Error()!=0)return false;
     Sequence=Native.GetClipboardSequenceNumber();return true;
    }
    if(format>=0xc000){
     var name=new System.Text.StringBuilder(256);
     GetClipboardFormatName(format,name,name.Capacity);
     // OLE owner pointers are not portable clipboard content.
     if(name.ToString()=="Ole Private Data"||name.ToString()=="DataObject"||name.ToString()=="Ole Clipboard Persist")continue;
    }
    // Windows synthesizes CF_BITMAP from a saved DIB.
    if(format==2&&(IsClipboardFormatAvailable(8)||IsClipboardFormatAvailable(17)))continue;
    if(!IsMemoryFormat(format)||items.Count>=128){Unsupported=true;return false;}
    var handle=GetClipboardData(format);
    if(handle==IntPtr.Zero){Unsupported=true;return false;}
    ulong size=GlobalSize(handle).ToUInt64();
    if(size==0||size>33554432||total+size>67108864){Unsupported=true;return false;}
    total+=size;
    var duplicate=OleDuplicateData(handle,(ushort)format,2);
    if(duplicate==IntPtr.Zero){Unsupported=true;return false;}
    items.Add(format,duplicate);
   }
  }finally{CloseClipboard();}
 }
 public bool Restore(IntPtr host,uint expected){
  if(!OpenClipboard(host))return false;
  try{
   if(Native.GetClipboardSequenceNumber()!=expected)return true;
   if(!EmptyClipboard())return false;
   bool done=true;
   foreach(var format in new List<uint>(items.Keys)){
    if(SetClipboardData(format,items[format])!=IntPtr.Zero)items.Remove(format);
    else done=false;
   }
   return done;
  }finally{CloseClipboard();}
 }
 internal static string ReadUnicode(){
  if(!IsClipboardFormatAvailable(13))return null;
  var memory=GetClipboardData(13);
  if(memory==IntPtr.Zero)return null;
  int n=(int)Math.Min(20001UL,GlobalSize(memory).ToUInt64()/2);
  var data=GlobalLock(memory);
  if(data==IntPtr.Zero)return null;
  try{
   string result=Marshal.PtrToStringUni(data,n);
   int end=result.IndexOf('\0');
   return end<0?result:result.Substring(0,end);
  }finally{GlobalUnlock(memory);}
 }
 public void Dispose(){foreach(var item in items.Values)GlobalFree(item);items.Clear();}
}

