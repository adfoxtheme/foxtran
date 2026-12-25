using System;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Reflection;
using System.Web.Script.Serialization;
class Checks {
 static void Check(bool ok,string test){if(!ok)throw new Exception(test);Console.WriteLine("PASS "+test);}
 static bool Accept(string url){try{new Config{BaseUrl=url}.Url();return true;}catch{return false;}}
 static T FindNamed<T>(System.Windows.DependencyObject root,string name) where T:System.Windows.DependencyObject {
  if(root is T&&AutomationProperties.GetName(root)==name)return (T)root;
  for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);i++){
   var found=FindNamed<T>(System.Windows.Media.VisualTreeHelper.GetChild(root,i),name);
   if(found!=null)return found;
  }
  return null;
 }
 [STAThread]static void Main(){
  using(var bubble=new Bubble(System.Drawing.SystemIcons.Application)){
   var draft=new JavaScriptSerializer().Deserialize<Config>("{\"Language\":\"English\",\"Model\":\"sample\",\"Shortcut\":\"Alt + Q\"}");
   Config saved=null;
   var settings=new SettingsWindow(draft,bubble,(copy,secret)=>saved=copy.Copy());
   Check(settings.WindowStyle==System.Windows.WindowStyle.None&&settings.ResizeMode==System.Windows.ResizeMode.CanResize,"custom themed title bar with resize support");
   var flags=BindingFlags.NonPublic|BindingFlags.Instance;
   foreach(string lang in new[]{"en","vi"})foreach(string theme in new[]{"System","Dark","Light"})for(int page=0;page<7;page++){
    draft.Theme=theme;draft.Ui=lang;
    typeof(SettingsWindow).GetField("page",flags).SetValue(settings,page);
    typeof(SettingsWindow).GetMethod("Build",flags).Invoke(settings,null);
    var root=(System.Windows.FrameworkElement)settings.Content;
    root.Measure(new System.Windows.Size(866,590));root.Arrange(new System.Windows.Rect(0,0,866,590));root.UpdateLayout();
    if(theme=="System")continue;
    double scale=new[]{1,1.25,1.5,2}[page%4];
    var render=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(866*scale),(int)Math.Ceiling(590*scale),96*scale,96*scale,System.Windows.Media.PixelFormats.Pbgra32);
    render.Render(root);
    if((page==4&&lang=="vi")||(page==0&&lang=="en")||(page==2&&lang=="en"&&theme=="Dark")){
     var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
     png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(render));
     using(var output=System.IO.File.Create("dist/"+theme+page+".png"))png.Save(output);
    }
   }
   draft.Ui="vi";
   typeof(SettingsWindow).GetField("page",flags).SetValue(settings,5);
   typeof(SettingsWindow).GetMethod("Build",flags).Invoke(settings,null);
   var panel=(System.Windows.Controls.StackPanel)typeof(SettingsWindow).GetField("body",flags).GetValue(settings);
   var languages=FindNamed<System.Windows.Controls.ComboBox>(settings,"Ng\u00F4n ng\u1EEF hi\u1EC3n th\u1ECB");
   Check(languages!=null,"find display language by automation name");
   languages.SelectedIndex=1;
   Check(draft.Ui=="en","switch UI language");
   panel=(System.Windows.Controls.StackPanel)typeof(SettingsWindow).GetField("body",flags).GetValue(settings);
   var modes=(System.Windows.Controls.Primitives.UniformGrid)panel.Children[0];
   ((System.Windows.Controls.Button)modes.Children[2]).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   Check(draft.Theme=="Dark","switch dark mode");
   var outer=(System.Windows.Controls.DockPanel)((System.Windows.Controls.Border)settings.Content).Child;
   var right=(System.Windows.Controls.DockPanel)outer.Children[2];
   var footer=(System.Windows.Controls.DockPanel)right.Children[1];
   ((System.Windows.Controls.Button)footer.Children[0]).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   Check(saved!=null&&saved.Ui=="en"&&saved.Theme=="Dark"&&saved.Model=="sample"&&saved.Shortcut=="Alt + Q"&&saved.Language=="English","save preserves legacy data");
   Check(!saved.Google,"legacy AI remains selected");
   typeof(SettingsWindow).GetField("page",flags).SetValue(settings,1);
   typeof(SettingsWindow).GetMethod("Build",flags).Invoke(settings,null);
   panel=(System.Windows.Controls.StackPanel)typeof(SettingsWindow).GetField("body",flags).GetValue(settings);
   var engines=(System.Windows.Controls.Primitives.UniformGrid)panel.Children[0];
   ((System.Windows.Controls.Button)engines.Children[0]).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   Check(draft.Google && draft.Model=="sample","switch from AI to Google");
   draft.Ui="vi";draft.Model="";draft.BaseUrl="";
   typeof(SettingsWindow).GetMethod("Build",flags).Invoke(settings,null);
   var screen=(System.Windows.Controls.DockPanel)((System.Windows.Controls.Border)settings.Content).Child;
   screen.Measure(new System.Windows.Size(866,590));screen.Arrange(new System.Windows.Rect(0,0,866,590));screen.UpdateLayout();
   var shot=new System.Windows.Media.Imaging.RenderTargetBitmap(866,590,96,96,System.Windows.Media.PixelFormats.Pbgra32);
   shot.Render(screen);
   var preview=new System.Windows.Media.Imaging.PngBitmapEncoder();
   preview.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(shot));
   using(var file=System.IO.File.Create("dist/Google.png"))preview.Save(file);
   var controls=(System.Windows.Controls.DockPanel)((System.Windows.Controls.DockPanel)screen.Children[2]).Children[1];
   ((System.Windows.Controls.Button)controls.Children[0]).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   Check(saved.Google,"Google saves with no key, model or AI endpoint");
   var codes=new System.Collections.Generic.HashSet<string>();
   foreach(var l in LanguageChoice.All)codes.Add(GoogleTranslation.Language(l.Target));
   Check(codes.Count==61 && GoogleTranslation.Language("Tiếng Việt")=="vi"&&GoogleTranslation.Language("繁體中文")=="zh-TW","61 distinct Google language mappings");
   Check(GoogleTranslation.Parse("[[[\"Xin chào. \",\"Hello.\"],[\"Cảm ơn!\",\"Thanks!\"]],null,\"en\"]")=="Xin chào. Cảm ơn!","translated segments");
   bool rejected=false;
   try{GoogleTranslation.Parse("[null]");}catch(System.IO.InvalidDataException){rejected=true;}
   Check(rejected,"reject incomplete Google response");
   string source="  "+new string('à',3999)+"🙂"+new string('a',4001)+"\r\n ";
   var utf8=new System.Text.UTF8Encoding(false,true);
   Check(GoogleTranslation.Run(source,"vi",(value,code)=>utf8.GetString(utf8.GetBytes(value)))==source,"long text Unicode boundaries");
   settings.Close();
   Check(draft.Language=="English","42 localized WPF layouts preserve translation target");
  }
  var legacy=new JavaScriptSerializer().Deserialize<Config>("{\"Floating\":false}");
  Check(!legacy.AnyIcon && legacy.ReadShortcut=="Ctrl + Alt + R","preserve old hidden icons setting");
  legacy.ReadIcon=true;Check(legacy.ShowRead&&!legacy.Floating,"read icon alone");
  legacy.Floating=true;legacy.ReadIcon=false;Check(!legacy.ShowRead&&legacy.Floating,"replace icon alone");
  legacy.Floating=false;legacy.ReadIcon=false;legacy.ReadLanguage="ไทย";
  var serializer=new JavaScriptSerializer();
  var restored=serializer.Deserialize<Config>(serializer.Serialize(legacy));
  Check(!restored.AnyIcon&&restored.ReadLanguage=="ไทย"&&restored.Language=="English"&&restored.ReadShortcut!=restored.Shortcut,"independent preferences survive JSON save and reload");
  string remembered=null;
  foreach(var mode in new[]{"Dark","Light"}){
   var demo=new Config{Theme=mode,Google=true};
   var popup=new ReadWindow(demo,"Foxtran lets you read a translation in this window while keeping your original text intact.",value=>remembered=value);
   var combo=(System.Windows.Controls.ComboBox)typeof(ReadWindow).GetField("language",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(popup);
   combo.SelectedValue="ไทย";
   Check(remembered=="ไทย"&&demo.Language=="English","reading language independent "+mode);
   combo.SelectedValue="Tiếng Việt";
   var outputBox=(System.Windows.Controls.TextBox)typeof(ReadWindow).GetField("result",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(popup);
   outputBox.Text=String.Concat(System.Linq.Enumerable.Repeat("Foxtran cho phép bạn đọc bản dịch ngay trong cửa sổ này mà vẫn giữ nguyên nội dung gốc.\n\n",8));
   var root=(System.Windows.FrameworkElement)popup.Content;
   root.Measure(new System.Windows.Size(580,540));root.Arrange(new System.Windows.Rect(0,0,580,540));root.UpdateLayout();
   var image=new System.Windows.Media.Imaging.RenderTargetBitmap(580,540,96,96,System.Windows.Media.PixelFormats.Pbgra32);
   image.Render(root);
   var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
   encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
   using(var output=System.IO.File.Create("dist/Read"+mode+".png"))encoder.Save(output);
   Check(outputBox.ActualHeight>220&&outputBox.FontSize>=18&&outputBox.ExtentHeight>outputBox.ViewportHeight,"long translation viewport "+mode);
   outputBox.ScrollToEnd();root.UpdateLayout();
   Check(outputBox.VerticalOffset>0,"scroll to end "+mode);
   int closes=0;
   var deactivated=typeof(System.Windows.Window).GetMethod("OnDeactivated",BindingFlags.NonPublic|BindingFlags.Instance);
   popup.Closing+=delegate{deactivated.Invoke(popup,new object[]{EventArgs.Empty});};
   popup.Closed+=delegate{closes++;};
   deactivated.Invoke(popup,new object[]{EventArgs.Empty});
   popup.Close();
   popup.Dismiss();
   Application.DoEvents();
   Check(closes==1,"deactivation during close runs once "+mode);
  }
  using(var readButton=new Bubble(System.Drawing.SystemIcons.Application,true))
  using(var bm=readButton.Frame()){
   bm.Save("dist/read-button.png");
   Check(bm.GetPixel(19,6).ToArgb()==System.Drawing.Color.FromArgb(249,115,22).ToArgb(),"orange read button");
  }
  Check(!CopySelection.Fresh(30,30,10,10),"stale clipboard never used");
  Check(!CopySelection.Fresh(30,31,10,12),"ignore other clipboard writer");
  Check(CopySelection.Fresh(30,31,10,10),"accept source copy only");
  Check(ClipSnapshot.IsMemoryFormat(0xc305)&&ClipSnapshot.IsMemoryFormat(13),"support private Qt text metadata without deserialization");
  Check(!ClipSnapshot.IsMemoryFormat(14)&&!ClipSnapshot.IsMemoryFormat(0x202),"guard non-memory clipboard handles");
  Check(new Native.Input(67,false).scan!=0,"Ctrl+C includes hardware scan code");
  var clipMethods=BindingFlags.Static|BindingFlags.NonPublic;
  var dummy=System.Runtime.InteropServices.Marshal.StringToHGlobalUni("Kiểm thử 🦊");
  IntPtr clone=IntPtr.Zero;
  try{
   clone=(IntPtr)typeof(ClipSnapshot).GetMethod("OleDuplicateData",clipMethods).Invoke(null,new object[]{dummy,(ushort)0xc123,2u});
   Check(clone!=IntPtr.Zero,"duplicate registered clipboard format in isolated memory");
   var locked=(IntPtr)typeof(ClipSnapshot).GetMethod("GlobalLock",clipMethods).Invoke(null,new object[]{clone});
   Check(System.Runtime.InteropServices.Marshal.PtrToStringUni(locked)=="Kiểm thử 🦊","Unicode clipboard format round trip");
   typeof(ClipSnapshot).GetMethod("GlobalUnlock",clipMethods).Invoke(null,new object[]{clone});
  }finally{
   if(clone!=IntPtr.Zero)typeof(ClipSnapshot).GetMethod("GlobalFree",clipMethods).Invoke(null,new object[]{clone});
   System.Runtime.InteropServices.Marshal.FreeHGlobal(dummy);
  }
  var manual=new ReadWindow(new Config(),null,lang=>{});
  var manualFlags=BindingFlags.Instance|BindingFlags.NonPublic;
  var inputBox=(System.Windows.Controls.TextBox)typeof(ReadWindow).GetField("sourceBox",manualFlags).GetValue(manual);
  var runButton=(System.Windows.Controls.Button)typeof(ReadWindow).GetField("translate",manualFlags).GetValue(manual);
  Check(!inputBox.IsReadOnly&&!runButton.IsEnabled,"empty chat popup allows manual paste");
  inputBox.Text="Hello";
  Check(runButton.IsEnabled,"manual text enables translation");
  manual.Dismiss();
  var gesture=new Gesture();
  var pt=new System.Drawing.Point(10,10);
  var wnd=(IntPtr)123;
  gesture.Down(pt,0,wnd);
  Check(!gesture.Up(pt,20,wnd),"single click suppressed");
  gesture.Down(pt,60,wnd);
  Check(gesture.Up(pt,80,wnd),"double click");
  gesture.Down(pt,100,wnd);
  Check(gesture.Up(pt,120,wnd),"triple click");
  gesture.Down(pt,150,wnd);
  Check(gesture.Up(new System.Drawing.Point(80,20),300,wnd),"drag");
  gesture.Down(pt,350,wnd);
  Check(!gesture.Up(new System.Drawing.Point(11,11),390,wnd),"small mouse jitter");
  gesture.Down(pt,450,wnd);
  gesture.Up(new System.Drawing.Point(14,10),490,wnd);
  Check(!gesture.LastWasDrag,"sub-threshold pointer movement suppressed");
  gesture.Down(pt,550,wnd);
  gesture.Up(new System.Drawing.Point(15,10),590,wnd);
  Check(gesture.LastWasDrag,"selection drag threshold");
  Check(Gesture.Keyboard(65,true,false)&&Gesture.Keyboard(39,false,true)&&!Gesture.Keyboard(65,false,false),"selection keys");
  using(var b=new Bubble(System.Drawing.SystemIcons.Application))
  using(var frame=b.Frame()){
   Check(frame.GetPixel(19,6).ToArgb()==System.Drawing.Color.FromArgb(4,135,92).ToArgb() && frame.GetPixel(0,0).A==0,"green circle transparent corners");
   frame.Save("dist/bubble-test.png");
   b.Location=new System.Drawing.Point(-10000,-10000);b.Render();
  }
  using(var hooks=new InputEvents(p=>false,candidate=>{}))Check(hooks.Active,"input hooks");
  Console.WriteLine(LanguageChoice.All.Length);
  using(var box=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Font=new System.Drawing.Font("Segoe UI",10),Width=254})
  using(var bmp=new System.Drawing.Bitmap(254,LanguageChoice.All.Length*26))
  using(var g=System.Drawing.Graphics.FromImage(bmp)){
   LanguageChoice.Setup(box);
   var draw=typeof(ComboBox).GetMethod("OnDrawItem",BindingFlags.Instance|BindingFlags.NonPublic);
   for(int i=0;i<box.Items.Count;i++){
    box.SelectedIndex=i;
    var l=(LanguageChoice)box.SelectedItem;
    if(!box.Text.StartsWith("Tiếng ")||TextRenderer.MeasureText(l.Name,box.Font).Width>195)throw new Exception(l.Name);
    draw.Invoke(box,new object[]{new DrawItemEventArgs(g,box.Font,new System.Drawing.Rectangle(0,26*i,254,26),i,DrawItemState.Default)});
   }
   bmp.Save("dist/languages.png");
   foreach(string id in new[]{"Tiếng Việt","English","简体中文","繁體中文","日本語","한국어","Français","Deutsch","Español","ไทย","Русский","Português","Italiano","Bahasa Indonesia"}){
    box.SelectedItem=Array.Find(LanguageChoice.All,l=>l.Target==id);
    if(box.SelectedIndex<0||((LanguageChoice)box.SelectedItem).Target!=id)throw new Exception(id);
   }
   Check(Array.Find(LanguageChoice.All,l=>l.Target=="ไทย").Name=="Tiếng Thái","Thai display and API mapping");
  }
  Check(!Accept("http://example.com/v1"),"reject plain HTTP");
  Check(Accept("http://127.0.0.1:11434/v1"),"local endpoint");
  Check(!Accept("https://token@example.org"),"reject embedded credential");
  var c=new Config{BaseUrl="https://api.example.org/v1/"};
  Check(c.Url().AbsolutePath== "/v1/chat/completions","route");
  var js=new JavaScriptSerializer();
  Check(js.Deserialize<Config>(js.Serialize(c)).BaseUrl==c.BaseUrl,"configuration round trip");
  var reply=js.Deserialize<Config.Reply>("{\"choices\":[{\"message\":{\"content\":\"Xin chào\"}}]}");
  Check(reply.choices[0].message.content=="Xin chào","UTF-8 reply");
  Check(System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.Input))==40,"x64 INPUT");
  using(var f=new Form())using(var box=new TextBox()){
   f.Controls.Add(box);box.Text="Một hai ba";
   var h=box.Handle;
   var method=typeof(Selection).GetMethod("ReadEdit",BindingFlags.NonPublic|BindingFlags.Static);
   Func<Selection> read=()=> (Selection)method.Invoke(null,new object[]{Native.GetForegroundWindow(),AutomationElement.FromHandle(h),h});
   box.Select(4,3);
   var s=read();
   Check(s!=null&&s.Text=="hai","native Edit selected text");
   int samples=0;
   using(var app=new Fox(true,(allow,point)=>{samples++;return s;})){
    var mask=BindingFlags.NonPublic|BindingFlags.Instance;
    var show=typeof(Fox).GetMethod("DisplaySelection",mask);
    var hide=typeof(Fox).GetMethod("ClearIcons",mask);
    var config=(Config)typeof(Fox).GetField("cfg",mask).GetValue(app);
    var green=(Bubble)typeof(Fox).GetField("bubble",mask).GetValue(app);
    var orange=(Bubble)typeof(Fox).GetField("reader",mask).GetValue(app);
    green.Diameter=orange.Diameter=28;
    var again=read();
    Check(s.SameDisplay(again)&&s.Editable,"stable native selection");
    s.Anchor=new System.Drawing.Point(-10000,-10000);
    for(int bits=0;bits<4;bits++){
     config.Floating=(bits&1)!=0;config.ReadIcon=(bits&2)!=0;
     show.Invoke(app,new object[]{s});
     Application.DoEvents();
     Check(green.Visible==config.Floating&&orange.Visible==config.ShowRead&&(!green.Visible||green.Rendered)&&(!orange.Visible||orange.Rendered),"native selection icon combination "+bits);
     hide.Invoke(app,null);
    }
    var chat=Selection.ChatButton(Native.GetForegroundWindow(),new System.Drawing.Point(200,200));
    show.Invoke(app,new object[]{chat});
     Check(chat.DeferredRead&&chat.Text==null&&green.Visible&&orange.Visible,"selection actions shown without copying chat");
    hide.Invoke(app,null);
    var hooks=(InputEvents)typeof(Fox).GetField("inputs",mask).GetValue(app);
    var mouse=typeof(InputEvents).GetMethod("Mouse",mask);
    var data=System.Runtime.InteropServices.Marshal.AllocHGlobal(32);
    try{
     for(int drag=0;drag<5;drag++){
      System.Runtime.InteropServices.Marshal.WriteInt32(data,16,1000+drag*700);
      System.Runtime.InteropServices.Marshal.WriteInt32(data,0,300);
      System.Runtime.InteropServices.Marshal.WriteInt32(data,4,300);
      mouse.Invoke(hooks,new object[]{0,(IntPtr)513,data});
      System.Runtime.InteropServices.Marshal.WriteInt32(data,16,1000+drag*700+(drag==4?1:0));
      System.Runtime.InteropServices.Marshal.WriteInt32(data,0,drag==0?300:drag==4?302:425);
      mouse.Invoke(hooks,new object[]{0,(IntPtr)514,data});
      if(drag==3)System.Threading.Thread.Sleep(95);
      var watch=System.Diagnostics.Stopwatch.StartNew();
      while(watch.ElapsedMilliseconds<250){Application.DoEvents();System.Threading.Thread.Sleep(5);}
      Check(drag==0||drag==4?!green.Visible&&!orange.Visible:green.Visible&&orange.Visible,"mouse event to two overlays "+drag);
      hide.Invoke(app,null);
     }
    }finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(data);}
    var popupField=typeof(Fox).GetField("popup",mask);
    var click=typeof(Control).GetMethod("OnMouseClick",mask);
    int beforeClick=samples;
    show.Invoke(app,new object[]{s});
    click.Invoke(orange,new object[]{new MouseEventArgs(MouseButtons.Left,1,15,15,0)});
    var pause=System.Diagnostics.Stopwatch.StartNew();
    while(pause.ElapsedMilliseconds<450){Application.DoEvents();System.Threading.Thread.Sleep(5);}
    var opened=(ReadWindow)popupField.GetValue(app);
    Check(opened!=null&&opened.IsVisible&&samples==beforeClick,"orange click opens without rereading source");
    Check((string)typeof(ReadWindow).GetField("original",mask).GetValue(opened)==s.Text,"original text preserved in popup");
    if(opened!=null)opened.Dismiss();
    typeof(Fox).GetField("readId",mask).SetValue(app,17);
    var hot=Message.Create(app.Handle,0x312,(IntPtr)17,IntPtr.Zero);
    typeof(Fox).GetMethod("WndProc",mask).Invoke(app,new object[]{hot});
    pause.Restart();
    while(pause.ElapsedMilliseconds<450){Application.DoEvents();System.Threading.Thread.Sleep(5);}
    opened=(ReadWindow)popupField.GetValue(app);
    Check(opened!=null&&opened.IsVisible&&samples>beforeClick,"read hotkey reopens popup after close");
    Check(opened.Dispatcher.CheckAccess(),"popup owned by UI thread");
    if(opened!=null)opened.Dismiss();
   box.Select(0,0);Check(read()==null,"empty range");
   box.Select(0,3);box.ReadOnly=true;Check(read()!=null&&!read().Editable,"read only permits reading only");
   box.ReadOnly=false;box.UseSystemPasswordChar=true;h=box.Handle;box.Select(0,3);Check(read()==null,"password");
    typeof(Fox).GetMethod("Quit",mask).Invoke(app,null);
   }
  }
 }
}






















