using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Threading.Tasks;
using Microsoft.Win32;

sealed class ReadWindow:Window {
 readonly Config cfg;
 readonly Action<string> remember;
 string original;
 readonly TextBox sourceBox;
 readonly ComboBox language;
 readonly TextBox result;
 readonly TextBlock message;
 readonly Button translate,copy,pin;
 bool pinned,closed,closing,pendingDismiss;
 int generation;
 string L(string vi,string en){return cfg.T(vi,en);}
 Brush B(string name){return (Brush)Resources[name];}
 Button ActionButton(string label,Action callback){
  var b=new Button{Content=label,Height=38,Padding=new Thickness(11,4,11,4),HorizontalContentAlignment=HorizontalAlignment.Center};
  b.Click+=delegate{callback();};return b;
 }
 TextBox Area(string value,bool translated=false){
  var box=new TextBox{Text=value,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   Style=(Style)FindResource("ReadingArea"),FontSize=translated?18:15,Padding=new Thickness(12,9,8,9),Background=Brushes.Transparent,BorderThickness=new Thickness(0)};
  System.Windows.Documents.TextElement.SetFontFamily(box,new FontFamily("Segoe UI"));
  box.SetResourceReference(ForegroundProperty,"ink");return box;
 }
 void PaintTheme(){
  SettingsWindow.SetPalette(Resources,SettingsWindow.IsDark(cfg));
 }
 void Changed(object sender,UserPreferenceChangedEventArgs e){
  if(cfg.Theme=="System")Dispatcher.BeginInvoke((Action)delegate{if(!closed)PaintTheme();});
 }
 public ReadWindow(Config c,string text,Action<string> save,string note=null){
  cfg=c;original=text??"";remember=save;
  Title=L("Dịch để đọc","Translate to read");Width=580;Height=540;
  WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
  ShowInTaskbar=false;Topmost=true;Opacity=.985;Background=Brushes.Transparent;
  FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");FontSize=14;
  var asm=GetType().Assembly;
  using(var stream=asm.GetManifestResourceStream("Theme.xaml"))Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
  PaintTheme();
  var shell=new Border{Margin=new Thickness(9),Padding=new Thickness(15,11,15,12),CornerRadius=new CornerRadius(16),BorderThickness=new Thickness(1),
   Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=14,ShadowDepth=2,Opacity=.25}};
  shell.SetResourceReference(Border.BackgroundProperty,"base");shell.SetResourceReference(Border.BorderBrushProperty,"line");
  var layout=new DockPanel();shell.Child=layout;Content=shell;
  var top=new DockPanel{Background=Brushes.Transparent,Margin=new Thickness(0,0,0,10)};
  var close=ActionButton("\uE8BB",Dismiss);
  pin=ActionButton("\uE718",TogglePin);
  close.ToolTip=L("Đóng","Close");pin.ToolTip=L("Ghim cửa sổ","Pin window");
  foreach(var b in new[]{close,pin}){
   b.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");b.Width=32;b.Height=30;b.Padding=new Thickness(0);
   b.Margin=new Thickness(5,0,0,0);DockPanel.SetDock(b,Dock.Right);top.Children.Add(b);
  }
  var logo=new Image{Height=25,Width=25,Margin=new Thickness(0,0,9,0)};
  using(var stream=asm.GetManifestResourceStream("fox.ico"))logo.Source=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames.Last();
  top.Children.Add(logo);
  var title=new TextBlock{Text=Title,VerticalAlignment=VerticalAlignment.Center,FontSize=18,FontWeight=FontWeights.SemiBold};
  title.SetResourceReference(ForegroundProperty,"ink");top.Children.Add(title);
  top.MouseLeftButtonDown+=delegate{if(Mouse.LeftButton==MouseButtonState.Pressed)DragMove();};
  DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
  bool manual=String.IsNullOrWhiteSpace(original);
  sourceBox=Area(original);
  sourceBox.IsReadOnly=!manual;
  sourceBox.MaxLength=20000;
  var source=PanelFor(sourceBox);source.Height=98;
  DockPanel.SetDock(source,Dock.Top);layout.Children.Add(source);
  var choices=new DockPanel{Margin=new Thickness(0,10,0,10)};
  translate=ActionButton(L("Dịch","Translate"),Run);
  translate.Width=124;translate.Margin=new Thickness(10,0,0,0);
  translate.Background=new SolidColorBrush(Color.FromRgb(191,72,11));translate.Foreground=Brushes.White;
  translate.BorderBrush=Brushes.Transparent;translate.IsDefault=true;
  DockPanel.SetDock(translate,Dock.Right);choices.Children.Add(translate);
  var entries=LanguageChoice.All.Select(l=>SettingsWindow.Locale(l,c)).OrderBy(x=>x.Label,StringComparer.Create(new System.Globalization.CultureInfo(c.T("vi-VN","en-US")),true)).ToArray();
  language=new ComboBox{ItemsSource=entries,Height=38,SelectedValuePath="Target",ItemTemplate=(DataTemplate)FindResource("flag"),SelectedValue=cfg.ReadLanguage};
  if(language.SelectedIndex<0)language.SelectedValue="Tiếng Việt";
  TextSearch.SetTextPath(language,"Label");
  language.SelectionChanged+=delegate{
   var entry=language.SelectedItem as SettingsWindow.Entry;if(entry==null||closed)return;
   string target=entry.Target;
   generation++;translate.IsEnabled=!String.IsNullOrWhiteSpace(original);result.Clear();copy.IsEnabled=false;message.Text="";
   message.Text=cfg.Google?L("Google Dịch","Google Translate"):cfg.Model;
   cfg.ReadLanguage=target;
   try{remember(target);}catch{message.Text=L("Không lưu được ngôn ngữ.","Could not save language.");}
  };
  choices.Children.Add(language);DockPanel.SetDock(choices,Dock.Top);layout.Children.Add(choices);
  var footer=new DockPanel{Margin=new Thickness(0,9,0,0)};
  message=new TextBlock{Text=c.Google?L("Google Dịch","Google Translate"):c.Model,VerticalAlignment=VerticalAlignment.Center,FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis};
  message.SetResourceReference(ForegroundProperty,"muted");message.ToolTipOpening+=delegate{message.ToolTip=message.Text;};message.ToolTip=message.Text;
  copy=ActionButton(L("Sao chép","Copy"),CopyResult);copy.IsEnabled=false;
  DockPanel.SetDock(copy,Dock.Right);footer.Children.Add(copy);footer.Children.Add(message);DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);
  result=Area("",true);layout.Children.Add(PanelFor(result));
  if(!manual&&note!=null)message.Text=note;
  if(manual){
   translate.IsEnabled=false;
   result.Text=(note??L("Chưa nhận được chữ từ Telegram.","No text received from Telegram."))+"\n\n"+L("Bạn có thể dán chữ vào ô phía trên.","You can paste text in the field above.");
   message.Text=L("Chờ văn bản","Waiting for text");
   sourceBox.TextChanged+=delegate{
    original=sourceBox.Text;generation++;copy.IsEnabled=false;
    translate.IsEnabled=!String.IsNullOrWhiteSpace(original);
    result.Clear();message.Text=L("Kiểm tra nội dung trước khi dịch.","Review the text before translating.");
   };
   Loaded+=delegate{sourceBox.Focus();};
  }
  KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape){e.Handled=true;Dismiss();}};
  Closing+=delegate{closing=true;};
  Deactivated+=delegate{QueueDismiss();};
  SystemEvents.UserPreferenceChanged+=Changed;
  Closed+=delegate{closed=true;generation++;SystemEvents.UserPreferenceChanged-=Changed;};
 }
 Border PanelFor(UIElement child){
  var p=new Border{CornerRadius=new CornerRadius(9),BorderThickness=new Thickness(1),Child=child};
  p.SetResourceReference(Border.BackgroundProperty,"card");p.SetResourceReference(Border.BorderBrushProperty,"line");return p;
 }
 public void Dismiss(){
  if(closing||closed)return;
  closing=true;
  Close();
 }
 // WM_ACTIVATE may be nested inside WM_CLOSE. Never close synchronously there.
 void QueueDismiss(){
  if(closing||closed||pinned||pendingDismiss||language.IsDropDownOpen||Dispatcher.HasShutdownStarted)return;
  pendingDismiss=true;
  Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,(Action)delegate{
   pendingDismiss=false;
   if(!closing&&!closed&&!pinned&&!IsActive&&!language.IsDropDownOpen&&IsVisible)Dismiss();
  });
 }
 void TogglePin(){
  pinned=!pinned;pin.Content=pinned?"\uE77A":"\uE718";
  pin.SetResourceReference(BackgroundProperty,pinned?"tint":"card");
  pin.ToolTip=pinned?L("Bỏ ghim","Unpin"):L("Ghim cửa sổ","Pin window");
 }
 void CopyResult(){
  try{Clipboard.SetText(result.Text);message.Text=L("Đã sao chép","Copied");}
  catch{message.Text=L("Clipboard đang bận.","Clipboard is busy.");}
 }
 async void Run(){
  int ticket=++generation;
  string input=original;
  if(String.IsNullOrWhiteSpace(input))return;
  var current=cfg.Copy();current.Language=(string)language.SelectedValue;
  translate.IsEnabled=copy.IsEnabled=false;result.Clear();message.Text=L("Đang dịch…","Translating…");
  try{
   string answer=await Task.Run(()=>current.Translate(input,current.Google?null:current.Key()));
   if(ticket!=generation)return;
   result.Text=answer;result.ScrollToHome();copy.IsEnabled=true;message.Text=current.Google?L("Google Dịch","Google Translate"):current.Model;
  }catch(Exception ex){if(ticket==generation){message.Text=L("Dịch thất bại","Translation failed");result.Text=current.Error(ex);}}
  finally{if(ticket==generation)translate.IsEnabled=true;}
 }
 public void OpenAt(System.Drawing.Point point){
  var area=System.Windows.Forms.Screen.FromPoint(point).WorkingArea;
  var source=HwndSource.FromHwnd(new WindowInteropHelper(this).EnsureHandle());
  var m=source.CompositionTarget.TransformFromDevice;
  double x=point.X*m.M11,y=point.Y*m.M22;
  Width=Math.Min(Width,area.Width*m.M11);Height=Math.Min(Height,area.Height*m.M22);
  Left=Math.Max(area.Left*m.M11,Math.Min(x+6,area.Right*m.M11-Width));
  Top=Math.Max(area.Top*m.M22,y+Height+8<area.Bottom*m.M22?y+8:Math.Min(y-Height-8,area.Bottom*m.M22-Height));
  Show();Activate();
 }
}






