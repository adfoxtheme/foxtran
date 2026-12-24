using System;
using System.Text;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.IO;

class RichTest {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr LoadLibrary(string name);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowEx(int ex,string cls,string title,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr module,IntPtr param);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,string value);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,StringBuilder value);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
 static Selection Read(IntPtr h){
  var read=typeof(Selection).GetMethod("ReadEdit",BindingFlags.NonPublic|BindingFlags.Static);
  return (Selection)read.Invoke(null,new object[]{Native.GetForegroundWindow(),null,h});
 }
 static void Select(IntPtr h,int start,int end){SendMessage(h,0xb1,(IntPtr)start,(IntPtr)end);}
 static string Value(IntPtr h){
  var b=new StringBuilder(512);
  SendMessage(h,13,(IntPtr)b.Capacity,b);
  return b.ToString().Replace("\r\n","\n").Replace("\r","\n");
 }
 [STAThread]static int Main(string[] args){try{return Run(args);}catch(Exception ex){Console.WriteLine(ex.Message);return 1;}}
 static int Run(string[] args){
  if(args.Length>0){
   using(var f=new Form()){
    string cls=args[0];
    string dll=cls=="RichEdit20W"?"riched20.dll":cls=="RichEdit"?"riched32.dll":"msftedit.dll";
    var module=LoadLibrary(Path.Combine(Environment.SystemDirectory,dll));
    var child=CreateWindowEx(0,cls,"",0x50000004,0,0,500,300,f.Handle,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
    Console.WriteLine(child.ToInt64());Console.Out.Flush();
    if(child==IntPtr.Zero)return 0;
    var timer=new Timer{Interval=15000};timer.Tick+=delegate{Application.ExitThread();};timer.Start();
    Application.Run();
    GC.KeepAlive(module);
   }
   return 0;
  }
  int ran=0;
  foreach(string cls in new[]{"RichEdit20W","RICHEDIT50W","RichEditD2DPT","RichEditD2D","RichEdit"}){
   Check(Selection.IsRich(cls),"class mapping "+cls);
   using(var p=Process.Start(new ProcessStartInfo(Application.ExecutablePath,cls){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})){
    try{
     IntPtr h=new IntPtr(long.Parse(p.StandardOutput.ReadLine()));
     if(h==IntPtr.Zero){Console.WriteLine("Not available: "+cls);continue;}
     int id;GetWindowThreadProcessId(h,out id);Check(id==p.Id&&Selection.IsRich(Selection.EditorClass(h)),"owned "+cls);
     string pre=cls=="RichEdit"?"Line one\n":"Tiếng Việt 🦊\n";
     string selected="Hello\nWorld";
     string tail=" end";
     string value=pre+selected+tail;
     SendMessage(h,12,IntPtr.Zero,value.Replace("\n","\r\n"));
     Check(Value(h)==value,"load Unicode "+cls);
     int start=pre.Length+(cls=="RichEdit"?1:0),end=start+selected.Length+(cls=="RichEdit"?1:0);
     Select(h,start,end);
     var s=Read(h);
     Check(s!=null&&s.Editable&&s.Text.Replace("\r\n","\n")==selected,"multiline selection "+cls);
     Select(h,0,2);
     Check(!s.WriteEdit("X")&&Value(h)==value,"changed selection refused");
     Select(h,start,end);
     SendMessage(h,0xcf,(IntPtr)1,IntPtr.Zero);
     var ro=Read(h);Check(ro!=null&&!ro.Editable&&!s.WriteEdit("X"),"read-only protection");
     SendMessage(h,0xcf,IntPtr.Zero,IntPtr.Zero);
     Select(h,start,end);
     string replacement=cls=="RichEdit"?"Hello again\nFoxtran":"Xin chào\nThế giới";
     Check(Read(h).WriteEdit(replacement)&&Value(h)==pre+replacement+tail,"replace without altering surrounding text "+cls);
     ran++;
    }finally{if(!p.HasExited){p.Kill();p.WaitForExit(2000);}}
   }
  }
  return ran>=2?0:1;
 }
}

