using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Net;
using System.IO;
using System.Threading;
using System.Windows.Automation;
using System.Linq;

class Fox:Form {
 readonly NotifyIcon tray=new NotifyIcon();
 readonly Bubble bubble,reader;
 readonly Func<bool,Point?,Selection> probeSelection;
 readonly System.Windows.Forms.Timer pointerWatch=new System.Windows.Forms.Timer{Interval=70};
 Point selectionPoint,dragStart;
 bool dragging;
 int lastCandidate,misses;
 ReadWindow popup;
 int readId,smartEditId;
 string registeredRead,registeredSmartEdit;
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=55};
 Config cfg;
 Selection selected;
 bool busy,exiting,scanning; InputEvents inputs;
 int generation,hotId,refresh;
 string registered;
 SettingsWindow settings;
 public Fox(bool diagnostic=false,Func<bool,Point?,Selection> selectionSource=null){
  if(SynchronizationContext.Current==null)SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
  probeSelection=selectionSource??Selection.Read;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  bubble=new Bubble(Icon);reader=new Bubble(Icon,true);
  try{cfg=diagnostic?new Config():Config.Load();if(cfg==null)throw new Exception();}
  catch{cfg=new Config();MessageBox.Show("Không đọc được cài đặt / Cannot load settings");}
  tray.Icon=Icon;tray.Text="Foxtran";tray.ContextMenuStrip=new ContextMenuStrip();
  tray.ContextMenuStrip.Items.Add("Settings",null,delegate{OpenSettings();});
  tray.ContextMenuStrip.Items.Add("Exit",null,delegate{Quit();});
  tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)OpenSettings();};
  tray.Visible=true;Apply();
  bubble.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left&&selected!=null)Translate(selected);};
  reader.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left&&selected!=null)ReadText(selected);};
  if(!diagnostic){
   if(Register(cfg.Shortcut,1)){hotId=1;registered=cfg.Shortcut;}
   if(Register(cfg.ReadShortcut,2)){readId=2;registeredRead=cfg.ReadShortcut;}
   if(Register(cfg.SmartEditShortcut,3)){smartEditId=3;registeredSmartEdit=cfg.SmartEditShortcut;}
   if(hotId==0||readId==0||smartEditId==0)Notify(cfg.T("Một hoặc nhiều phím tắt đã được dùng. Mở Phím tắt để đổi.","One or more shortcuts are already in use. Choose different shortcuts in Hotkeys."));
  }
  var hwnd=Handle;inputs=new InputEvents(p=>(bubble.Visible&&bubble.Bounds.Contains(p))||(reader.Visible&&reader.Bounds.Contains(p)),candidate=>OnInput(candidate),this);
  if(!inputs.Active)Notify(cfg.T("Hãy dùng phím tắt.","Use the keyboard shortcut."));
  timer.Tick+=Tick;pointerWatch.Tick+=WatchPointer;pointerWatch.Enabled=cfg.AnyIcon&&!diagnostic;
 }
 void Apply(){
  tray.ContextMenuStrip.Items[0].Text=cfg.T("Cài đặt","Settings");
  tray.ContextMenuStrip.Items[1].Text=cfg.T("Thoát","Exit");
  bubble.Diameter=cfg.Diameter==28||cfg.Diameter==40?cfg.Diameter:34;
  bubble.Animate=cfg.Animations;reader.Diameter=bubble.Diameter;
  bubble.Hint(cfg.T("Dịch thay thế","Translate and replace")+" · "+cfg.Shortcut);
  reader.Hint(cfg.T("Dịch để đọc","Translate to read")+" · "+cfg.ReadShortcut);
  if(!busy)ClearIcons();
 }
 void Save(Config draft,string token){
  draft.ReadLanguage=cfg.ReadLanguage;
  if(!Bind(draft.Shortcut,draft.ReadShortcut,draft.SmartEditShortcut))throw new Exception(draft.T("Phím tắt đã được dùng hoặc bị trùng.","A shortcut is unavailable or duplicated."));
  try{
   if(cfg.Startup!=draft.Startup)Startup(draft.Startup);
   draft.Store(token);
  }catch{
   Bind(cfg.Shortcut,cfg.ReadShortcut,cfg.SmartEditShortcut);
   if(cfg.Startup!=draft.Startup)Startup(cfg.Startup);
   throw;
  }
  cfg=draft.Copy();Apply();pointerWatch.Enabled=cfg.AnyIcon;dragging=false;
 }
 void Startup(bool enabled){
  using(var run=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){
   if(enabled)run.SetValue("Foxtran","\""+Application.ExecutablePath+"\" --startup");
   else run.DeleteValue("Foxtran",false);
  }
 }
 void OpenSettings(){
  if(settings==null){
   settings=new SettingsWindow(cfg.Copy(),bubble,Save);
   settings.Closed+=delegate{settings=null;if(!cfg.ToTray&&!exiting)Quit();};
   System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(settings);
   if(Environment.GetCommandLineArgs().Length>1&&Array.IndexOf(Environment.GetCommandLineArgs(),"--ui-check")>=0){settings.WindowStartupLocation=System.Windows.WindowStartupLocation.Manual;settings.Left=-16000;settings.Top=-16000;settings.ShowInTaskbar=false;settings.ShowActivated=false;}
   settings.Show();
  }
  if(!settings.IsVisible)settings.Show();
  if(settings.WindowState==System.Windows.WindowState.Minimized)settings.WindowState=System.Windows.WindowState.Normal;
  settings.Activate();
 }
 void Quit(){
  if(exiting)return;
  exiting=true;
  if(settings!=null)settings.Close();
  if(popup!=null)popup.Dismiss();
  pointerWatch.Dispose();reader.Dispose();Native.UnregisterHotKey(Handle,readId);Native.UnregisterHotKey(Handle,smartEditId);
  inputs.Dispose();timer.Stop();Native.UnregisterHotKey(Handle,hotId);tray.Visible=false;tray.Dispose();bubble.Dispose();
  Application.ExitThread();
 }
 void Notify(string text){if(cfg.Notifications)tray.ShowBalloonTip(3000,"Foxtran",text,ToolTipIcon.Info);}
 bool Register(string name,int id){
  uint mods=0x4000u|(name.Contains("Ctrl")?2u:0u)|(name.Contains("Alt")?1u:0u)|(name.Contains("Shift")?4u:0u);
  return Native.RegisterHotKey(Handle,id,mods,name.EndsWith("Space")?32u:(uint)name[name.Length-1]);
 }
 bool Bind(string replace,string read,string smart){
  string[] wanted={replace,read,smart};
  if(wanted.Any(String.IsNullOrEmpty)||wanted.Distinct().Count()!=wanted.Length)return false;
  string[] oldNames={registered,registeredRead,registeredSmartEdit};
  int[] oldIds={hotId,readId,smartEditId},next=new int[3];bool[] used=new bool[3];
  for(int i=0;i<wanted.Length;i++)for(int j=0;j<oldNames.Length;j++)
   if(!used[j]&&oldIds[j]!=0&&wanted[i]==oldNames[j]){next[i]=oldIds[j];used[j]=true;break;}
  var added=new System.Collections.Generic.List<int>();
  for(int i=0;i<wanted.Length;i++)if(next[i]==0){
   int free=1;while(Array.IndexOf(oldIds,free)>=0||Array.IndexOf(next,free)>=0)free++;
   if(!Register(wanted[i],free)){foreach(int id in added)Native.UnregisterHotKey(Handle,id);return false;}
   next[i]=free;added.Add(free);
  }
  foreach(int old in oldIds)if(old!=0&&Array.IndexOf(next,old)<0)Native.UnregisterHotKey(Handle,old);
  registered=wanted[0];registeredRead=wanted[1];registeredSmartEdit=wanted[2];
  hotId=next[0];readId=next[1];smartEditId=next[2];return true;
 }
 void ClearIcons(){
  generation++;selected=null;timer.Stop();bubble.Hide();reader.Hide();
 }
 // Reading never writes into the source. An orange button already owns the
 // selected text; clicking it may collapse the OS range or change focus.
 async void ReadText(Selection original){
  if(busy||exiting)return;
  IntPtr win=Native.GetForegroundWindow();
  Point pointer=Cursor.Position;
  busy=true;ClearIcons();
  try{
   Selection snapshot=original;
   string text;
   string note=null;
   bool telegram=CopySelection.IsTelegram(win);
   if(original!=null&&original.Window!=win)return;
   if(original!=null&&!original.DeferredRead){
    text=original.Text;

   }else{
    snapshot=null;
    for(int attempt=0;attempt<(telegram?1:3);attempt++){
     if(attempt>0)await Task.Delay(55);
     if(exiting||Native.GetForegroundWindow()!=win)return;
     snapshot=await SelectionProbe.Run(()=>probeSelection(true,pointer));
     if(snapshot!=null&&snapshot.Window==win)break;
     snapshot=null;
    }
    if(snapshot!=null)text=snapshot.Text;
    else{
     var copied=await CopySelection.TryRead(win,Handle,telegram);
     text=copied.Text;
     if(copied.Reason!=CopySelection.Failure.None)note=CopySelection.Describe(copied.Reason,cfg);
    }
    if(exiting||Native.GetForegroundWindow()!=win)return;
   }
   if(exiting)return;
   if(String.IsNullOrWhiteSpace(text)&&!telegram){Notify(cfg.T("Hãy bôi đen văn bản cần đọc.","Select text to read."));return;}
   var anchor=original!=null?original.Anchor:snapshot==null?pointer:snapshot.Anchor;
   // Always construct WPF controls on the STA that owns the hidden host.
   BeginInvoke((Action)delegate{
    if(exiting||IsDisposed)return;
    try{ShowReading(text,anchor,note);}
    catch(Exception ex){Notify(cfg.Error(ex));}
   });
  }catch(Exception ex){Notify(cfg.Error(ex));}
  finally{busy=false;}
 }
 void ShowReading(string text,Point anchor,string note){
  if(popup!=null)popup.Dismiss();
  var opened=new ReadWindow(cfg.Copy(),text,lang=>{
   var updated=cfg.Copy();updated.ReadLanguage=lang;updated.Store(null);cfg=updated;
  },note);
  popup=opened;
  opened.Closed+=delegate{if(ReferenceEquals(opened,popup))popup=null;};
  try{
   System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(opened);
   opened.OpenAt(anchor);
  }catch{
   if(ReferenceEquals(opened,popup))popup=null;
   opened.Dismiss();throw;
  }
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x312 && readId!=0&&m.WParam.ToInt32()==readId){ReadText(null);return;}
  if(m.Msg==0x312 && hotId!=0&&m.WParam.ToInt32()==hotId){Translate(null);return;}
  if(m.Msg==0x312 && smartEditId!=0&&m.WParam.ToInt32()==smartEditId){ToggleSmartEdit();return;}
  base.WndProc(ref m);
 }
 void ToggleSmartEdit(){
  bool previous=cfg.SmartEdit;cfg.SmartEdit=!previous;
  try{
   cfg.Store(null);
   if(settings!=null)settings.SyncSmartEdit(cfg.SmartEdit);
   Notify(cfg.SmartEdit?cfg.T("Đã bật Dịch và chỉnh sửa thông minh.","Smart translate and edit is on."):cfg.T("Đã tắt Dịch và chỉnh sửa thông minh.","Smart translate and edit is off."));
  }catch(Exception ex){cfg.SmartEdit=previous;Notify(cfg.Error(ex));}
 }
 // A low-level hook can be removed by Windows when the UI thread is busy.
 // Watch only the mouse button during idle time, never clipboard or UIA.
 void WatchPointer(object sender,EventArgs args){
  if(exiting||busy||!cfg.AnyIcon){dragging=false;return;}
  if(Native.Down(1)){
   if(!dragging){
    var p=Cursor.Position;
    if((reader.Visible&&reader.Bounds.Contains(p))||(bubble.Visible&&bubble.Bounds.Contains(p)))return;
    dragging=true;dragStart=p;
    if(selected!=null)OnInput(false);
   }
  }else if(dragging){
   dragging=false;
   var p=Cursor.Position;
   if((uint)(Environment.TickCount-lastCandidate)>180&&(Math.Abs(dragStart.X-p.X)>=5||Math.Abs(dragStart.Y-p.Y)>=5))OnInput(true,true);
  }
 }
 void OnInput(bool candidate,bool mouseDrag=false){
  if(exiting||busy||!cfg.AnyIcon)return;
  if(candidate){lastCandidate=Environment.TickCount;dragging=false;}
  int ticket=++generation;
  if(selected==null && !candidate)return;
  IntPtr win=Native.GetForegroundWindow();
  Point at=inputs!=null&&inputs.ReleasePoint.HasValue?inputs.ReleasePoint.Value:Cursor.Position;
  Point? start=inputs!=null&&inputs.ReleasePoint.HasValue?inputs.PressPoint:null;
  if(selected!=null){selected=null;bubble.Hide();reader.Hide();timer.Stop();}
  if(candidate)CheckSelection(ticket,win,at,start,mouseDrag||(inputs!=null&&inputs.DragSelection));
 }
 bool Current(int ticket,IntPtr win){
  return !busy&&!exiting&&cfg.AnyIcon&&ticket==generation&&win==Native.GetForegroundWindow()&&!Native.Down(1);
 }
 async void CheckSelection(int ticket,IntPtr win,Point at,Point? start,bool mouseDrag){

  bool allow=cfg.ShowRead;
  Point probe=at;
  // Try the other end of a drag if the release was over a margin or blank line.
  for(int attempt=0;attempt<6;attempt++){
   await Task.Delay(attempt==0?32:attempt<4?45:110);
   if(ticket!=generation||busy||exiting)return;
   if(Native.Down(1))continue;
   if(attempt==0&&start.HasValue)win=Native.GetForegroundWindow();
   if(!Current(ticket,win))return;
   var snapshot=await SelectionProbe.Run(()=>probeSelection(allow,probe));
   if(!Current(ticket,win))return;
   if(snapshot==null||snapshot.Window!=win){
    // A focused text surface alone is not proof of a selection. Use the
    // compatibility fallback only after an actual mouse selection gesture;
    // keyboard selection must be confirmed by Selection.Read above.
    if(allow&&attempt>=1&&mouseDrag&&start.HasValue){
     bool safe=await SelectionProbe.Check(()=>CopySelection.CanOffer(win));
     if(!Current(ticket,win))return;
     if(safe){
      selectionPoint=at;
      DisplaySelection(Selection.ChatButton(win,at));
      return;
     }
    }
    if(start.HasValue&&allow)probe=probe==at?start.Value:at;
    continue;
   }
   selectionPoint=probe;
   if(start.HasValue)snapshot.Anchor=at;
   DisplaySelection(snapshot);return;
  }
 }
 void DisplaySelection(Selection snapshot){
  // The replacement action is intentionally offered for every confirmed or
  // probable selection. Editability is checked after the explicit click so
  // providers that hide their editor range (notably Chromium apps) can use
  // the guarded clipboard path.
  bool green=cfg.Floating;
  if(!green&&!cfg.ShowRead)return;
  selected=snapshot;refresh=misses=0;
  int count=green&&cfg.ShowRead?2:1;
  if(green)bubble.Display(snapshot.Anchor,count);
  if(cfg.ShowRead)reader.Display(snapshot.Anchor,count,count-1);
  timer.Start();
 }
 async void Tick(object sender,EventArgs args){
  if(busy){if(bubble.Animate)bubble.Render();return;}
  var old=selected;
  if(old==null){timer.Stop();return;}
  if(!cfg.AnyIcon||old.Window!=Native.GetForegroundWindow()){OnInput(false);return;}
  if(old.DeferredRead){
   if(++refresh>220)ClearIcons();
   return;
  }
  if(scanning||++refresh<5)return;
  refresh=0;scanning=true;
  try{
   var snapshot=await SelectionProbe.Run(()=>Selection.Read(cfg.ShowRead,selectionPoint));
   if(!busy&&old==selected){
    if(old.SameDisplay(snapshot))misses=0;
    else if(snapshot!=null&&old.Text==snapshot.Text){
     // A browser may expose the document before its active editor.
     misses=0;
     if(snapshot.Editable&&!old.Editable){snapshot.Anchor=old.Anchor;DisplaySelection(snapshot);}
    }else if(++misses>=4)OnInput(false);
   }
  }finally{scanning=false;}
 }
 static string CompareText(string text){return text==null?null:text.Replace("\r\n","\n").Replace('\r','\n');}
 async Task<Selection> ReadClipboardInput(IntPtr win,Point anchor,string expected,AutomationElement expectedTarget){
  if(win==IntPtr.Zero||win!=Native.GetForegroundWindow())return null;
  if(expectedTarget!=null&&!await SelectionProbe.Check(()=>CopySelection.SameEditableTarget(win,anchor,expectedTarget)))return null;
  var candidate=await SelectionProbe.Run(()=>{
   var target=CopySelection.EditableTargetAt(win,anchor);
   return target==null?null:Selection.ClipboardInput(win,anchor,null,target);
  });
  if(candidate==null)return null;
  var copied=await CopySelection.TryRead(win,Handle,CopySelection.IsTelegram(win));
  if(copied.Reason!=CopySelection.Failure.None||String.IsNullOrWhiteSpace(copied.Text))return null;
  if(expected!=null&&CompareText(expected)!=CompareText(copied.Text))return null;
  if(!await SelectionProbe.Check(()=>CopySelection.SameEditableTarget(win,anchor,candidate.EditableTarget)))return null;
  candidate.Text=copied.Text;
  return candidate;
 }
 async void Translate(Selection original){
  if(busy)return;
  busy=true;ClearIcons();
  try{
   IntPtr source=Native.GetForegroundWindow();
   Point point=original==null?Cursor.Position:original.Anchor;
   Selection s=null;
   if(original==null||original.Editable)s=await SelectionProbe.Run(()=>Selection.Read());
   if(original!=null&&original.Editable&&(s==null||!await Task.Run(()=>original.Matches(s))))s=null;
   if(s==null){
    string expected=original==null||original.DeferredRead?null:original.Text;
    var clipboard=await ReadClipboardInput(source,point,expected,null);
    if(clipboard==null){
     Notify(original==null
      ?cfg.T("Hãy bôi đen văn bản trong ô nhập có thể sửa.","Select text in an editable input first.")
      :cfg.T("Vùng này không phải ô nhập có thể thay thế, hoặc Foxtran không xác minh được vùng chọn.","This selection is not an editable input, or Foxtran could not verify it."));
     return;
    }
    s=clipboard;
   }
   Config current=cfg;
   if(cfg.Floating){bubble.Busy=true;bubble.Display(s.Anchor);timer.Start();}
   string result=await Task.Run(()=>current.Translate(s.Text,current.Google?null:current.Key(),current.SmartEdit&&!current.Google));
   for(int i=0;i<30&&!Native.Ready();i++)await Task.Delay(50);
   if(s.ClipboardBacked){
    var verified=await ReadClipboardInput(source,s.Anchor,s.Text,s.EditableTarget);
    if(verified==null){Notify(cfg.T("Ô nhập hoặc vùng chọn đã thay đổi. Đã hủy dán.","The input or selection changed. Paste cancelled."));return;}
    s=verified;
   }else{
    var currentSelection=await SelectionProbe.Run(()=>Selection.Read());
    if(!s.Matches(currentSelection)){Notify(cfg.T("Vùng chọn thay đổi. Đã hủy dán.","Selection changed. Paste cancelled."));return;}
   }
   await s.Replace(result);
  }catch(Exception ex){Notify(cfg.Error(ex));}
  finally{timer.Stop();bubble.Busy=false;bubble.Hide();selected=null;busy=false;}
 }
 // Win32 desktops in the same logon session cannot see each other's windows.
 // Scope both IPC objects to the desktop that owns the UI thread.
 [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern bool GetUserObjectInformation(IntPtr obj,int info,System.Text.StringBuilder value,int bytes,out int size);
 internal static string DesktopScope(){
  var name=new System.Text.StringBuilder(512);
  int needed;
  if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,name.Capacity*2,out needed)||name.Length==0)
   return "UnknownDesktop";
  return name.ToString().ToUpperInvariant();
 }
 [STAThread] static void Main(string[] args){
  Native.SetProcessDPIAware();Application.EnableVisualStyles();ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  if(Array.IndexOf(args,"--ui-check")>=0){
   using(var test=new Fox(true)){
    for(int i=0;i<2;i++){
     test.OpenSettings();
     Application.DoEvents();
     if(test.settings==null||!test.settings.IsVisible)throw new Exception("Window unavailable");
     test.settings.Close();Application.DoEvents();
     if(test.settings!=null)throw new Exception("Window not released");
    }
    test.cfg.Diameter=28;test.Apply();
    var sample=new Selection{Window=Native.GetForegroundWindow(),Anchor=new Point(-10000,-10000),Editable=true,Text="Sample"};
    test.DisplaySelection(sample);
    Application.DoEvents();
    if(!test.bubble.Visible||!test.reader.Visible||!test.bubble.Rendered||!test.reader.Rendered||test.bubble.Bounds.IntersectsWith(test.reader.Bounds))throw new Exception("Both overlays must be visible");
    test.ClearIcons();
    sample.Editable=false;test.DisplaySelection(sample);
    if(!test.bubble.Visible||!test.reader.Visible)throw new Exception("Selection actions available before editability is resolved");
    test.ClearIcons();
    var view=new ReadWindow(new Config(),"Sample",delegate{});
    view.ShowActivated=false;view.Left=-16000;view.Top=-16000;
    System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(view);
    view.Show();Application.DoEvents();view.Dismiss();
    var deactivate=typeof(System.Windows.Window).GetMethod("OnDeactivated",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
    for(int cycle=0;cycle<12;cycle++){
     var w=new ReadWindow(new Config(),"Sample",delegate{});
     w.ShowActivated=false;w.Left=-16000;w.Top=-16000;
     w.Show();Application.DoEvents();
     w.Closing+=delegate{deactivate.Invoke(w,new object[]{EventArgs.Empty});};
     deactivate.Invoke(w,new object[]{EventArgs.Empty});
     if(cycle%2==0)w.Dismiss();
     else Application.DoEvents();
     Application.DoEvents();
     if(w.IsVisible)throw new Exception("Popup did not close");
     w.Dismiss();
    }
    test.Quit();
   }
   return;
  }
  bool first;
  string scope=DesktopScope();
  using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Foxtran.ShowSettings."+scope))
  using(var mutex=new Mutex(true,@"Local\Foxtran.Desktop."+scope,out first)){
   if(!first){
    if(Array.IndexOf(args,"--startup")<0&&Array.IndexOf(args,"--tray")<0&&Array.IndexOf(args,"--smoke")<0)wake.Set();
    return;
   }
   using(var app=new Fox()){
    if(args.Length>0&&args[0]=="--smoke"){app.Quit();return;}
    if(Array.IndexOf(args,"--tray")<0&&!(app.cfg.Hidden&&Array.IndexOf(args,"--startup")>=0))app.OpenSettings();
    var listener=ThreadPool.RegisterWaitForSingleObject(wake,delegate(object state,bool timeout){
     if(app.exiting||app.IsDisposed||!app.IsHandleCreated)return;
     try{app.BeginInvoke((Action)delegate{
      if(!app.exiting)app.OpenSettings();
     });}catch(InvalidOperationException){if(!app.exiting&&!app.IsDisposed)throw;}
    },null,Timeout.Infinite,false);
    try{Application.Run();}finally{listener.Unregister(null);}
   }
  }
 }
}





















