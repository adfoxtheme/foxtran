using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Reflection;

class NotepadIntegration {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string name);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr window,int msg,IntPtr a,IntPtr b);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr window,int msg,IntPtr a,StringBuilder b);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr window,int index);
 [STAThread]static int Main(){
  string path=Path.Combine(Path.GetTempPath(),"Foxtran-"+Guid.NewGuid().ToString("N")+".txt");
  string input="Một dòng chữ\r\nHello world\r\nĐoạn cuối";
  File.WriteAllText(path,input,new UTF8Encoding(true));
  var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+path+"\""){
   UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden,CreateNoWindow=true
  };
  using(var p=Process.Start(info)){
   try{
    IntPtr h=IntPtr.Zero,top=IntPtr.Zero;uint thread=0;
    for(int n=0;n<60&&!p.HasExited&&h==IntPtr.Zero;n++){
     Thread.Sleep(70);
     IntPtr w=IntPtr.Zero;
     while((w=FindWindowEx(IntPtr.Zero,w,"Notepad",null))!=IntPtr.Zero){
      int pid;GetWindowThreadProcessId(w,out pid);
      if(pid!=p.Id)continue;
      top=w;thread=GetWindowThreadProcessId(w,out pid);
      h=FindWindowEx(w,IntPtr.Zero,"Edit",null);
      break;
     }
    }
    if(h==IntPtr.Zero){Console.WriteLine("No owned classic Notepad EDIT");return 2;}
    var active=typeof(Selection).GetMethod("ActiveEdit",BindingFlags.NonPublic|BindingFlags.Static);
    if((IntPtr)active.Invoke(null,new object[]{top,thread})!=h){Console.WriteLine("Editor lookup failed");return 7;}
    Console.WriteLine("PASS Notepad editor discovery");
    Console.WriteLine("Owned EDIT style: "+GetWindowLong(h,-16).ToString("X"));
    var buf=new StringBuilder(128);
    SendMessage(h,13,(IntPtr)128,buf);
    if(buf.ToString()!=input){Console.WriteLine("Sample load failed");return 3;}
    int a=input.IndexOf("Hello");
    SendMessage(h,0xB1,(IntPtr)a,(IntPtr)(a+5));
    var read=typeof(Selection).GetMethod("ReadEdit",BindingFlags.NonPublic|BindingFlags.Static);
    var s=(Selection)read.Invoke(null,new object[]{Native.GetForegroundWindow(),null,h});
    if(s==null){Console.WriteLine("Native range not detected");return 4;}
    Console.WriteLine("Editable="+s.Editable+" range="+s.Text);
    if(!s.Editable||s.Text!="Hello"||!s.WriteEdit("Xin chào"))return 5;
    buf.Clear();SendMessage(h,13,(IntPtr)128,buf);
    if(buf.ToString()!=input.Replace("Hello","Xin chào"))return 6;
    Console.WriteLine("PASS classic Notepad cross-process multiline replacement");
    return 0;
   }finally{
    if(!p.HasExited){p.Kill();p.WaitForExit(2000);}
    File.Delete(path);
   }
  }
 }
}

