using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Shell;
using System.Windows.Markup;
using System.Windows.Media.Animation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Collections.Generic;

sealed class SettingsWindow:Window {
 readonly string[] urls={"https://api.openai.com/v1","https://generativelanguage.googleapis.com/v1beta/openai","https://api.deepseek.com","https://openrouter.ai/api/v1","https://api.groq.com/openai/v1","http://127.0.0.1:11434/v1","http://127.0.0.1:1234/v1",""};
 readonly string[] models={"gpt-4o-mini","gemini-2.5-flash","deepseek-chat","openai/gpt-4o-mini","llama-3.3-70b-versatile","qwen2.5","local-model",""};

 readonly Config c;
 Config persisted;
 readonly Bubble bubble;
 readonly Action<Config,string> store;
 readonly ResourceDictionary templates;
 readonly string[] icons={"\uE80F","\uE950","\uE775","\uE70F","\uE765","\uE790","\uE946"};
 readonly string[] hints={"Tùy chỉnh cách Foxtran hoạt động trên Windows.|Choose how Foxtran runs on Windows.","Kết nối dịch vụ dịch thuật của bạn.|Connect your translation service.","Chọn ngôn ngữ và định dạng bản dịch.|Choose a language and translation preferences.","Tùy chỉnh cách AI biên tập nội dung được chọn.|Choose how AI rewrites selected text.","Dịch và thay thế văn bản đang chọn.|Translate and replace selected text.","Tùy chỉnh màu sắc, ngôn ngữ và nút dịch.|Customize the theme, display language and translation button.","Thông tin ứng dụng và quyền riêng tư.|Application details and privacy."};
 readonly string[] pages={"Tổng quan|General","Công cụ dịch|Translation engine","Dịch thuật|Translation","Dịch thông minh|Smart editing","Phím tắt|Hotkeys","Giao diện|Appearance","Giới thiệu|About"};
 string token;
 bool dark,testing,invalidSecret;
 int page;
 StackPanel body;
 TextBlock status;
 Button maximizeButton;
 BitmapSource logo;
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
 public SettingsWindow(Config config,Bubble b,Action<Config,string> save){
  c=config;persisted=config.Copy();bubble=b;store=save;
  try{token=c.Key();}catch{token="";invalidSecret=true;}
  Title="Foxtran";Width=884;Height=632;MinWidth=710;MinHeight=460;
  WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResize;
  WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=42,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0)});
  WindowStartupLocation=WindowStartupLocation.CenterScreen;
  FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");FontSize=14;UseLayoutRounding=true;
  var asm=GetType().Assembly;
  using(var stream=asm.GetManifestResourceStream("Theme.xaml"))templates=(ResourceDictionary)XamlReader.Load(stream);
  Resources.MergedDictionaries.Add(templates);
  using(var stream=asm.GetManifestResourceStream("fox.ico")){
   var images=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
   logo=images.Frames.Last();Icon=images.Frames.First(i=>i.PixelWidth==32);
  }
  SourceInitialized+=delegate{TitleBar();};
  SystemEvents.UserPreferenceChanged+=Changed;
  Closed+=delegate{SystemEvents.UserPreferenceChanged-=Changed;token="";};
  StateChanged+=delegate{if(maximizeButton!=null)maximizeButton.Content=WindowState==WindowState.Maximized?"\uE923":"\uE922";};
  Build();
 }
 void Changed(object sender,UserPreferenceChangedEventArgs e){
  Dispatcher.BeginInvoke((Action)delegate{if(IsVisible&&c.Theme=="System"&&dark!=IsDark())Build();});
 }
 public void SyncSmartEdit(bool enabled){
  c.SmartEdit=enabled;
  if(IsVisible&&(page==3||page==4))Build();
 }
 void TitleBar(){
  var h=new WindowInteropHelper(this).Handle;if(h==IntPtr.Zero)return;
  int v=dark?1:0;if(DwmSetWindowAttribute(h,20,ref v,4)!=0)DwmSetWindowAttribute(h,19,ref v,4);
 }
 bool IsDark(){return IsDark(c);}
 public static bool IsDark(Config c){
  if(c.Theme!="System")return c.Theme=="Dark";
  return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;
 }
 string L(string pair){var s=pair.Split('|');return s.Length==1?s[0]:c.T(s[0],s[1]);}
 static SolidColorBrush Hex(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));}
 Brush B(string name){return (Brush)Resources[name];}
 public static void SetPalette(ResourceDictionary colors,bool dark){
  var names="base rail ink muted line card field accent contrast tint hover".Split();
  var palette=(dark?"1C1E20 202325 F7F8FA B5BFC2 393E42 282B2E 323639 49DEAC 092B20 174B39 364744":"F4F6F7 EDF1F3 172126 56636B DCE3E6 FFFFFF F9FAFB 047956 FFFFFF D6EEE6 E6F4EF").Split();
  for(int i=0;i<names.Length;i++)colors[names[i]]=Hex(palette[i]);
  colors["closeHover"]=Hex("C42B1C");
 }
 void Colors(){
  dark=IsDark();
  SetPalette(Resources,dark);
  Background=B("base");Foreground=B("ink");TitleBar();
 }
 TextBlock Text(string s,double size=14,string color="ink",bool bold=false){
  return new TextBlock{Text=L(s),FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
 }
 TextBlock Symbol(string glyph,string color="muted",int size=18){
  var t=Text(glyph,size,color);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");return t;
 }
 static StackPanel Line(params UIElement[] items){
  var p=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  foreach(var item in items)p.Children.Add(item);return p;
 }
 static void Pin(DockPanel p,UIElement item,Dock side){
  DockPanel.SetDock(item,side);p.Children.Add(item);
 }
 Border Box(UIElement child,string bg="card",int pad=16,int radius=10){
  return new Border{CornerRadius=new CornerRadius(radius),Background=B(bg),BorderBrush=B("line"),BorderThickness=new Thickness(1),Padding=new Thickness(pad),Child=child};
 }
 Button ButtonOf(object content,Action click,bool primary=false){
  var btn=new Button{Content=content,HorizontalContentAlignment=HorizontalAlignment.Center};
  if(primary){btn.Background=B("accent");btn.Foreground=B("contrast");btn.BorderBrush=B("accent");btn.FontWeight=FontWeights.SemiBold;}
  btn.Click+=delegate{click();};return btn;
 }
 void Card(string title,string sub,FrameworkElement field){
  var row=new DockPanel{LastChildFill=true};
  if(field!=null){
   field.VerticalAlignment=VerticalAlignment.Center;field.Margin=new Thickness(14,0,0,0);
   System.Windows.Automation.AutomationProperties.SetName(field,L(title));Pin(row,field,Dock.Right);
  }
  var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  labels.Children.Add(Text(title,14,"ink",true));
  if(sub!=""){var detail=Text(sub,12.5,"muted");detail.Margin=new Thickness(0,3,0,0);labels.Children.Add(detail);}
  row.Children.Add(labels);var card=Box(row);card.MinHeight=66;card.Margin=new Thickness(0,0,0,9);body.Children.Add(card);
 }
 void Switch(string name,string note,bool value,Action<bool> update,bool enabled=true){
  var check=new CheckBox{IsChecked=value,IsEnabled=enabled};check.Click+=delegate{update(check.IsChecked==true);AutoSave();};Card(name,note,check);
 }
 ComboBox Choose(string[] options,int index,Action<int> update,int width=220,bool providerChange=false){
  var list=new ComboBox{Width=width,Height=35,ItemsSource=options,SelectedIndex=index};
  list.SelectionChanged+=delegate{int i=list.SelectedIndex;if(i>=0){update(i);AutoSave(providerChange);}};return list;
 }
 void AutoSave(bool providerChange=false){
  try{
   var draft=c.Copy();
   // Text fields are manual-save only; auto-saving another control keeps their last saved values.
   if(providerChange)draft.Secret="";
   else{draft.BaseUrl=persisted.BaseUrl;draft.Model=persisted.Model;draft.Secret=persisted.Secret;}
   draft.SmartProofreadPrompt=persisted.SmartProofreadPrompt;
   draft.SmartRewritePrompt=persisted.SmartRewritePrompt;
   draft.SmartParagraphPrompt=persisted.SmartParagraphPrompt;
   store(draft,providerChange?"":null);
   persisted=draft.Copy();
   status.Text=L("Đã tự lưu thay đổi.|Changes saved automatically.");
  }catch(Exception ex){status.Text=c.Error(ex);}
 }
 Button WindowButton(string glyph,Action action,bool close=false){
  var button=new Button{Content=glyph,Width=46,Height=32,Padding=new Thickness(0),Margin=new Thickness(0,0,2,0),Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,Foreground=B("ink"),FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=11,Cursor=Cursors.Hand};
  var template=new ControlTemplate(typeof(Button));
  var frame=new FrameworkElementFactory(typeof(Border));frame.Name="frame";frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(4));frame.SetValue(Border.BackgroundProperty,Brushes.Transparent);
  var content=new FrameworkElementFactory(typeof(ContentPresenter));content.SetValue(ContentPresenter.ContentSourceProperty,"Content");content.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Center);content.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);frame.AppendChild(content);template.VisualTree=frame;
  var hover=new Trigger{Property=IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Border.BackgroundProperty,B(close?"closeHover":"hover"),"frame"));template.Triggers.Add(hover);
  var pressed=new Trigger{Property=ButtonBase.IsPressedProperty,Value=true};pressed.Setters.Add(new Setter(Border.BackgroundProperty,B(close?"closeHover":"tint"),"frame"));template.Triggers.Add(pressed);
  button.Template=template;button.Click+=delegate{action();};WindowChrome.SetIsHitTestVisibleInChrome(button,true);return button;
 }
 void Build(){
  Colors();
  var root=new DockPanel{Background=B("base")};
  var titleBar=new Border{Height=42,Background=B("base"),BorderBrush=B("line"),BorderThickness=new Thickness(0,0,0,1)};
  var titleContent=new DockPanel{LastChildFill=true,Margin=new Thickness(16,0,0,0)};
  var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  DockPanel.SetDock(controls,Dock.Right);titleContent.Children.Add(controls);
  controls.Children.Add(WindowButton("\uE921",delegate{SystemCommands.MinimizeWindow(this);}));
  maximizeButton=WindowButton(WindowState==WindowState.Maximized?"\uE923":"\uE922",delegate{WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;});controls.Children.Add(maximizeButton);
  controls.Children.Add(WindowButton("\uE8BB",delegate{Close();},true));
  var titleBrand=Line(new Image{Source=logo,Width=23,Height=23,Margin=new Thickness(0,0,9,0)},Text("Foxtran",14,"ink",true));
  titleBrand.VerticalAlignment=VerticalAlignment.Center;titleContent.Children.Add(titleBrand);titleBar.Child=titleContent;
  DockPanel.SetDock(titleBar,Dock.Top);root.Children.Add(titleBar);
  var rail=new DockPanel{Width=208,Background=B("rail")};
  Pin(root,rail,Dock.Left);
  var brand=Line(new Image{Source=logo,Width=36,Height=36,Margin=new Thickness(0,0,10,0)},Text("Foxtran",21,"ink",true));
  brand.Margin=new Thickness(20,25,0,31);Pin(rail,brand,Dock.Top);
  var version=Text("Foxtran   •   0.4.15",12,"muted");version.Margin=new Thickness(23,0,0,22);Pin(rail,version,Dock.Bottom);
  var nav=new StackPanel{Margin=new Thickness(11,0,11,0)};
  rail.Children.Add(nav);
  for(int i=0;i<pages.Length;i++){
   int id=i;bool active=id==page;
   var label=Text(pages[i],14,active?"accent":"ink",active);label.Margin=new Thickness(13,0,0,0);
   var bar=new Border{Width=3,Height=18,CornerRadius=new CornerRadius(2),Background=active?B("accent"):Brushes.Transparent,Margin=new Thickness(0,0,12,0)};
   var button=ButtonOf(Line(bar,Symbol(icons[i],active?"accent":"ink"),label),delegate{page=id;Build();});
   button.Padding=new Thickness(0,11,0,11);button.Margin=new Thickness(0,0,0,4);
   button.Background=active?B("tint"):Brushes.Transparent;button.BorderBrush=Brushes.Transparent;
   button.HorizontalContentAlignment=HorizontalAlignment.Left;
   nav.Children.Add(button);
  }
  var right=new DockPanel{Margin=new Thickness(28,0,25,0)};
  root.Children.Add(right);
  var header=new StackPanel{Margin=new Thickness(0,20,0,20)};
  header.Children.Add(Text(pages[page],27,"ink",true));header.Children.Add(Text(hints[page],13,"muted"));
  Pin(right,header,Dock.Top);
  var footer=new DockPanel{Margin=new Thickness(0,13,0,17)};
  var save=ButtonOf(L("Lưu thay đổi|Save changes"),delegate{
   try{
    if(c.Shortcut==c.ReadShortcut||c.Shortcut==c.SmartEditShortcut||c.ReadShortcut==c.SmartEditShortcut)throw new Exception(L("Chọn ba tổ hợp phím khác nhau.|Choose three different shortcuts."));
    if(!c.Google&&invalidSecret)throw new Exception(L("Nhập lại khóa API.|Re-enter your API key."));
    if(!c.Google&&String.IsNullOrWhiteSpace(c.Model))throw new Exception(L("Nhập model AI.|Enter a model."));
    if(!c.Google)c.Url();store(c,invalidSecret?null:token);status.Text=L("Đã lưu cài đặt.|Settings saved.");
    persisted=c.Copy();
   }catch(Exception ex){status.Text=c.Error(ex);}
  },true);
  save.MinWidth=144;save.Height=38;Pin(footer,save,Dock.Right);
  status=Text(!c.Google&&invalidSecret?"Nhập lại khóa API.|Re-enter your API key.":"",13,"muted");
  footer.Children.Add(status);Pin(right,footer,Dock.Bottom);
  body=new StackPanel{Margin=new Thickness(0,0,5,0)};
  right.Children.Add(new ScrollViewer{Style=(Style)templates["SlimViewer"],VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=body});
  switch(page){
   case 0:
    Switch("Icon dịch thay thế|Replace icon","Chỉ hiện trong vùng chỉnh sửa.|Only for editable text.",c.Floating,v=>{c.ReadIcon=c.ShowRead;c.Floating=v;});
    Switch("Icon dịch để đọc|Read icon","Tắt cả hai icon vẫn dùng được phím tắt.|Both shortcuts work even with icons off.",c.ShowRead,v=>c.ReadIcon=v);
    Switch("Khởi động cùng Windows|Start with Windows","",c.Startup,v=>c.Startup=v);
    Switch("Khởi động ẩn|Start minimized","Ẩn cửa sổ khi tự chạy cùng Windows.|Hide settings on Windows sign-in.",c.Hidden,v=>c.Hidden=v);
    Switch("Đóng xuống khay hệ thống|Minimize to tray on close","Giữ Foxtran chạy khi bấm nút X.|Keep Foxtran running when you close the window.",c.ToTray,v=>c.ToTray=v);
    Switch("Thông báo|Notifications","",c.Notifications,v=>c.Notifications=v);
break;
   case 1:Providers();break;
   case 2:Translation();break;
   case 3:SmartEditing();break;
   case 4:Keys();break;
   case 5:Appearance();break;
   case 6:
    Card("Foxtran 0.4.15","Dịch văn bản ngay trong ứng dụng Windows.|Translate text directly in Windows apps.",new Image{Width=56,Height=56,Source=logo});
    var author=ButtonOf(L("Mở Facebook|Open Facebook"),delegate{
     try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo{FileName="https://www.facebook.com/adfoxtheme/",UseShellExecute=true});}
     catch{status.Text=L("Không mở được trang Facebook.|Could not open the Facebook page.");}
    });
    Card("Tác giả|Author","Foxtheme",author);
    Card("Quyền riêng tư|Privacy","Đoạn bạn yêu cầu dịch được gửi tới nhà cung cấp đã chọn. Khóa API được mã hóa theo tài khoản Windows.|Text you request to translate goes to your selected provider. API keys are encrypted for your Windows account.",null);
#if PREVIEW
    Card("Công nghệ|Technology","Windows x64   ·   WPF   ·   .NET Framework",null);
#else
    Card("Công nghệ|Technology","Windows x64   ·   WPF   ·   Rust",null);
#endif
    break;
  }
  Content=new Border{Background=B("base"),BorderBrush=B("accent"),BorderThickness=new Thickness(1),Child=root};
  if(c.Animations&&IsVisible)body.BeginAnimation(OpacityProperty,new DoubleAnimation(.5,1,TimeSpan.FromMilliseconds(140)));
 }
 static BitmapSource BitmapImageOf(System.Drawing.Bitmap bmp){
  using(var ms=new MemoryStream()){
   bmp.Save(ms,System.Drawing.Imaging.ImageFormat.Png);ms.Position=0;
   var result=BitmapFrame.Create(ms,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
   result.Freeze();return result;
  }
 }
 public class Entry { public string Label{get;set;} public BitmapSource Flag{get;set;} public string Target{get;set;} }
 Entry Locale(LanguageChoice l){return Locale(l,c);}
 public static Entry Locale(LanguageChoice l,Config c){
  string[] codes={"vn","gb","th","cn","tw","jp","kr","fr","de","es","ru","pt","it","id"};
  string[] english={"Vietnamese","English","Thai","Chinese (Simplified)","Chinese (Traditional)","Japanese","Korean","French","German","Spanish","Russian","Portuguese","Italian","Indonesian"};
  int i=Array.IndexOf(codes,l.Code);
  using(var bm=new System.Drawing.Bitmap(25,17)){
   using(var g=System.Drawing.Graphics.FromImage(bm))l.Draw(g,0,0);
   return new Entry{Label=c.T(l.Name,i<0?l.Target:english[i]),Target=l.Target,Flag=BitmapImageOf(bm)};
  }
 }
 void Translation(){
  var entries=LanguageChoice.All.Select(Locale).OrderBy(e=>e.Label,StringComparer.Create(new System.Globalization.CultureInfo(c.T("vi-VN","en-US")),true)).ToArray();
  var list=new ComboBox{Height=36,Width=242,ItemsSource=entries,ItemTemplate=(DataTemplate)templates["flag"],SelectedValuePath="Target",SelectedValue=c.Language};
  TextSearch.SetTextPath(list,"Label");
  list.SelectionChanged+=delegate{var chosen=list.SelectedItem as Entry;if(chosen!=null){c.Language=chosen.Target;AutoSave();}};
  Card("Dịch sang|Translate to","Tự phát hiện ngôn ngữ nguồn.|Source language detected automatically.",list);
  if(c.Google){Card("Google Dịch|Google Translate","Ngôn ngữ nguồn được nhận diện tự động. Các tùy chọn định dạng chỉ áp dụng khi dịch bằng AI.|Source language is detected automatically. Formatting preferences apply to AI translation only.",null);return;}
  Switch("Giữ nguyên xuống dòng|Preserve line breaks","",c.Lines,v=>c.Lines=v);
  Switch("Giữ nguyên liên kết|Preserve links","",c.Links,v=>c.Links=v);
  Switch("Giữ nguyên mã nguồn|Preserve code","",c.Code,v=>c.Code=v);
  body.Children.Add(Text("Các tùy chọn định dạng được gửi dưới dạng hướng dẫn cho AI.|Formatting preferences are sent as instructions to the AI.",12,"muted"));
 }
  void Keys(){
   ShortcutCard(false); ShortcutCard(true);
   SmartEditShortcutCard();
   body.Children.Add(Text("Phím tắt này bật/tắt tính năng và chỉ áp dụng khi dùng Dịch bằng AI.|This shortcut toggles the feature and only applies to AI translation.",12.5,"muted"));
   body.Children.Add(Text("Cả ba phím tắt hoạt động khi Foxtran chạy ở khay hệ thống.|All three shortcuts work while Foxtran is running in the system tray.",13,"muted"));
 }
 void SmartEditShortcutCard(){
  var keys=new[]{"Ctrl + Alt + T","Ctrl + Alt + R","Ctrl + Alt + E","Ctrl + Alt + D","Ctrl + Shift + T","Alt + Q","Alt + T","Ctrl + Shift + Space"};
  int index=Array.IndexOf(keys,c.SmartEditShortcut);if(index<0)index=2;
  var caps=Line();
  Action update=delegate{
   caps.Children.Clear();
   foreach(var part in c.SmartEditShortcut.Split('+')){
    var key=Box(Text(part.Trim(),15,"ink",true),"field",12,6);key.Margin=new Thickness(0,0,8,0);caps.Children.Add(key);
   }
  };
  Card("Dịch và chỉnh sửa thông minh|Smart translate and edit","",Choose(keys,index,i=>{c.SmartEditShortcut=keys[i];update();}));
  update();Card("Bật/tắt tính năng|Toggle feature","",caps);
 }
 void ShortcutCard(bool read){
  var keys=new[]{"Ctrl + Alt + T","Ctrl + Alt + R","Ctrl + Alt + E","Ctrl + Alt + D","Ctrl + Shift + T","Alt + Q","Alt + T","Ctrl + Shift + Space"};
  var caps=Line();
  Action update=delegate{
   caps.Children.Clear();
   foreach(var part in (read?c.ReadShortcut:c.Shortcut).Split('+')){
    var key=Box(Text(part.Trim(),15,"ink",true),"field",12,6);key.Margin=new Thickness(0,0,8,0);caps.Children.Add(key);
   }
  };
  Card(read?"Dịch để đọc|Translate to read":"Dịch thay thế|Translate and replace","",Choose(keys,Array.IndexOf(keys,read?c.ReadShortcut:c.Shortcut),i=>{if(read)c.ReadShortcut=keys[i];else c.Shortcut=keys[i];update();}));
  update();Card(read?"Mở cửa sổ bản dịch|Open translation popup":"Thay văn bản đã chọn|Replace selected text","",caps);
 }
 Border Input(Control box){
  box.BorderThickness=new Thickness(0);box.Foreground=B("ink");box.Background=B("field");box.VerticalContentAlignment=VerticalAlignment.Center;
  var border=Box(box,"field",7,6);border.Width=267;border.Height=36;
  box.GotKeyboardFocus+=delegate{border.BorderBrush=B("accent");};box.LostKeyboardFocus+=delegate{border.BorderBrush=B("line");};
  return border;
 }
 void Providers(){
  var tabs=new UniformGrid{Columns=2,Margin=new Thickness(0,0,0,12)};
  foreach(bool google in new[]{true,false}){
   var label=Text(google?"Google Dịch|Google Translate":"Dịch bằng AI|AI translation",14,google==c.Google?"accent":"ink",true);
   label.Margin=new Thickness(10,0,0,0);
   var btn=ButtonOf(Line(Symbol(google?"\uE775":"\uE950",google==c.Google?"accent":"muted"),label),delegate{
    if(!testing&&google!=c.Google){c.Google=google;Build();AutoSave();}
   });
   btn.Height=44;btn.Margin=new Thickness(0,0,4,0);
   if(google==c.Google){btn.Background=B("tint");btn.BorderBrush=B("accent");}
   tabs.Children.Add(btn);
  }
  body.Children.Add(tabs);
  if(c.Google){
   Card("Google Dịch|Google Translate","Dịch trực tuyến, tự nhận diện ngôn ngữ nguồn. Không cần nhập khóa API.|Online translation with source language detection. No API key required.",null);
   var lang=LanguageChoice.All.FirstOrDefault(x=>x.Target==c.Language);
   Card("Dịch sang|Translate to",lang==null?"—":Locale(lang).Label,ButtonOf(L("Thay đổi|Change"),delegate{page=2;Build();}));
   var check=ButtonOf(L("Kiểm tra kết nối|Test connection"),TestConnection);check.IsEnabled=!testing;
   Card("Kết nối|Connection","Gửi thử “Hello” tới Google.|Send “Hello” to Google.",check);
   body.Children.Add(Text("Đoạn bạn yêu cầu dịch được gửi tới Google. Dịch vụ web không chính thức có thể giới hạn lượt dịch.|Selected text is sent to Google on request. The unofficial web service may limit requests.",12.5,"muted"));
   return;
  }
  var providers=new[]{"OpenAI","Gemini","DeepSeek","OpenRouter","Groq","Ollama","LM Studio",L("Tùy chỉnh|Custom")};
  int idx=Array.IndexOf(urls,c.BaseUrl);
  Card("Nhà cung cấp|Provider","",Choose(providers,idx<0?7:idx,i=>{
   if(c.BaseUrl!=urls[i])token="";
   c.BaseUrl=urls[i];c.Model=models[i];invalidSecret=false;Build();
  },267,true));
  var model=new TextBox{Text=c.Model,CaretBrush=B("ink")};model.TextChanged+=delegate{c.Model=model.Text.Trim();};
  Card("Mô hình|Model","",Input(model));
  var endpoint=new TextBox{Text=c.BaseUrl,CaretBrush=B("ink")};
  var password=new PasswordBox{Password=token,CaretBrush=B("ink")};
  var plain=new TextBox{Text=token,CaretBrush=B("ink")};
  var hidden=Input(password);var shown=Input(plain);hidden.Width=shown.Width=219;shown.Visibility=Visibility.Collapsed;
  password.PasswordChanged+=delegate{if(hidden.IsVisible){token=password.Password;invalidSecret=false;}};
  plain.TextChanged+=delegate{if(shown.IsVisible){token=plain.Text;invalidSecret=false;}};
  endpoint.TextChanged+=delegate{c.BaseUrl=endpoint.Text.Trim();token="";plain.Clear();password.Clear();invalidSecret=false;};
  Card("Địa chỉ API|Base URL","Đổi địa chỉ sẽ xóa khóa đang nhập.|Changing the URL clears the key.",Input(endpoint));
  var eye=ButtonOf(Symbol("\uE7B3","ink",16),delegate{
   bool reveal=hidden.IsVisible;
   if(reveal)plain.Text=token;else password.Password=token;
   hidden.Visibility=reveal?Visibility.Collapsed:Visibility.Visible;shown.Visibility=reveal?Visibility.Visible:Visibility.Collapsed;
  });
  eye.Width=40;eye.Padding=new Thickness(0);eye.Height=36;eye.Margin=new Thickness(8,0,0,0);eye.ToolTip=L("Ẩn hoặc hiện khóa|Show or hide key");
  Card("Khóa API|API key","",Line(hidden,shown,eye));
  var test=ButtonOf(L("Kiểm tra kết nối|Test connection"),TestConnection);test.IsEnabled=!testing;
  Card("Trạng thái|Status","Gửi thử “Hello” tới máy chủ.|Send “Hello” to the server.",test);
 }
  void SmartEditing(){
   Switch("Bật tính năng|Enable feature","",c.SmartEdit,v=>c.SmartEdit=v);
   var target=LanguageChoice.All.FirstOrDefault(x=>x.Target==c.Language);
   Card("Dịch sang|Translate to",target==null?"-":Locale(target).Label,ButtonOf(L("Thay đổi|Change"),delegate{page=2;Build();}));
   var modes=new[]{"Proofread","Rewrite","Paragraph"};
   var modeLabels=new[]{L("Dịch và sửa chính tả|Translate and proofread"),L("Dịch và viết lại hay hơn|Translate and rewrite better"),L("Dịch và viết thành đoạn văn|Translate into a paragraph")};
   int modeIndex=Array.IndexOf(modes,c.SmartEditMode);if(modeIndex<0)modeIndex=0;
   var voices=new[]{"Natural","Professional","Friendly","Formal","Concise"};
   var voiceLabels=new[]{L("Tự nhiên|Natural"),L("Chuyên nghiệp|Professional"),L("Thân thiện|Friendly"),L("Trang trọng|Formal"),L("Súc tích|Concise")};
   int voiceIndex=Array.IndexOf(voices,c.SmartVoice);if(voiceIndex<0)voiceIndex=0;
   var prompt=new TextBox{Style=(Style)templates["ReadingArea"],Text=c.SmartPrompt(),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Height=180,CaretBrush=B("ink"),Foreground=B("ink"),Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(6),HorizontalAlignment=HorizontalAlignment.Stretch};
   var promptFrame=Box(prompt,"field",7,6);promptFrame.HorizontalAlignment=HorizontalAlignment.Stretch;promptFrame.Margin=new Thickness(0,8,0,10);
   bool syncing=false;
   Action refreshPrompt=delegate{syncing=true;prompt.Text=c.SmartPrompt();prompt.CaretIndex=0;syncing=false;};
   prompt.TextChanged+=delegate{if(!syncing)c.SetSmartPrompt(prompt.Text);};
   Card("Kiểu chỉnh sửa|Editing style","Chọn cách AI xử lý nội dung được chọn.|Choose how AI should handle the selected text.",Choose(modeLabels,modeIndex,i=>{c.SmartEditMode=modes[i];refreshPrompt();},267));
   Card("Giọng văn|Writing tone","",Choose(voiceLabels,voiceIndex,i=>c.SmartVoice=voices[i],267));
   var promptContent=new StackPanel();
   promptContent.Children.Add(Text("Prompt|Prompt",14,"ink",true));
   var promptNote=Text("Có thể chỉnh prompt riêng cho từng kiểu chỉnh sửa.|An editable prompt is kept for each editing style.",12.5,"muted");promptNote.Margin=new Thickness(0,3,0,0);promptContent.Children.Add(promptNote);
   promptContent.Children.Add(promptFrame);
   var promptActions=new DockPanel{LastChildFill=true};
   var promptHint=Text("Khôi phục prompt mặc định cho kiểu đang chọn.|Restore the default prompt for the selected style.",12,"muted");promptHint.VerticalAlignment=VerticalAlignment.Center;promptActions.Children.Add(promptHint);
   var reset=ButtonOf(L("Về mặc định|Reset to default"),delegate{c.SetSmartPrompt("");refreshPrompt();});reset.Margin=new Thickness(10,0,0,0);DockPanel.SetDock(reset,Dock.Right);promptActions.Children.Add(reset);
   promptContent.Children.Add(promptActions);
   var promptCard=Box(promptContent);promptCard.Margin=new Thickness(0,0,0,9);body.Children.Add(promptCard);
  }
  async void TestConnection(){
  if(testing)return;testing=true;
  var draft=c.Copy();var secret=c.Google?null:token;Build();status.Text=L("Đang kiểm tra…|Checking…");
  try{await Task.Run(()=>draft.Translate("Hello",secret));status.Text=L("Kết nối thành công.|Connection successful.");}
  catch(Exception ex){status.Text=L("Kết nối thất bại. |Connection failed. ")+c.Error(ex);}
  finally{testing=false;if(IsVisible&&page==1){var note=status.Text;Build();status.Text=note;}}
 }
 Border Mini(string color,int width,int height,int x,int y){
  return new Border{Background=Hex(color),Width=width,Height=height,CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(x,y,0,0)};
 }
 void Appearance(){
  var choices=new UniformGrid{Columns=3,Margin=new Thickness(0,0,0,14)};
  foreach(string theme in new[]{"System","Light","Dark"}){
   bool active=c.Theme==theme,night=theme=="Dark";
   var preview=new Grid{Height=73,Width=124};
   preview.Children.Add(Mini(night?"363A40":"DCE6ED",124,72,0,0));
   preview.Children.Add(Mini(theme=="Light"?"BDCCD7":"202934",38,72,0,0));
   preview.Children.Add(Mini("04875C",28,7,5,16));
   preview.Children.Add(Mini(night?"AAC0CA":"7F97A6",33,4,46,12));
   for(int y=24;y<64;y+=15)preview.Children.Add(Mini(night?"515860":"FFFFFF",70,11,46,y));
   var stack=new StackPanel();stack.Children.Add(preview);
   var title=Text((active?"✓  ":"")+theme,14,active?"accent":"ink",true);
   title.HorizontalAlignment=HorizontalAlignment.Center;title.Margin=new Thickness(0,7,0,0);stack.Children.Add(title);
   var tile=ButtonOf(stack,delegate{c.Theme=theme;Build();AutoSave();});tile.Padding=new Thickness(3,11,3,8);
   tile.Margin=new Thickness(0,0,6,0);
   if(active){tile.Background=B("tint");tile.BorderBrush=B("accent");}
   choices.Children.Add(tile);
  }
  body.Children.Add(choices);
  var options=new[]{Locale(LanguageChoice.All.First(l=>l.Code=="vn")),Locale(LanguageChoice.All.First(l=>l.Code=="gb"))};
  options[0].Label="Tiếng Việt";options[1].Label="English";
  var langs=new ComboBox{Width=190,Height=35,ItemsSource=options,ItemTemplate=(DataTemplate)templates["flag"],SelectedIndex=c.Ui=="en"?1:0};
  langs.SelectionChanged+=delegate{if(langs.SelectedIndex>=0){c.Ui=langs.SelectedIndex==1?"en":"vi";Build();AutoSave();}};
  Card("Ngôn ngữ hiển thị|Display language","Không đổi ngôn ngữ bản dịch.|Does not change the target language.",langs);
  int[] sizes={28,34,40};
  var img=new Image{Margin=new Thickness(0,0,14,0),VerticalAlignment=VerticalAlignment.Center};
  Action refresh=delegate{using(var bm=bubble.Frame(c.Diameter)){img.Source=BitmapImageOf(bm);img.Width=img.Height=bm.Width;}};
  refresh();
  var pick=Choose(new[]{L("Nhỏ|Small")+" · 28 px",L("Vừa|Medium")+" · 34 px",L("Lớn|Large")+" · 40 px"},Array.IndexOf(sizes,c.Diameter),i=>{c.Diameter=sizes[i];refresh();},145);
  Card("Kích thước nút dịch|Translation button size","",Line(img,pick));
  Switch("Hiệu ứng chuyển động|Motion effects","",c.Animations,v=>c.Animations=v);
 }
}

















