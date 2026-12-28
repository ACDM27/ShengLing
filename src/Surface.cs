using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Effects;
using System.Runtime.InteropServices;
using System.Windows.Markup;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

class Surface:Window {
 public const string Blue="#1663EA",Ink="#112A4E",Grey="#546D8F",Pale="#EAF2FF",Line="#DCE7F6",White="#FFFFFF",Red="#BB3449";
 public static SolidColorBrush C(string color){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));b.Freeze();return b;}
 public static Thickness M(double x,double y=0){return new Thickness(x,y,x,y);}
 public static TextBlock T(string text,double size=14,string color=Ink,bool bold=false){
  return new TextBlock{Text=text,FontSize=size,Foreground=C(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
 }
 public static StackPanel Row(params UIElement[] items){var p=Col(items);p.Orientation=Orientation.Horizontal;return p;}
 public static StackPanel Col(params UIElement[] items){var p=new StackPanel();foreach(var i in items)p.Children.Add(i);return p;}
 public static Border Box(UIElement item,string color=White,double radius=12,double pad=0,string edge=null){
  return new Border{Background=C(color),Child=item,CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad),BorderBrush=C(edge??color),BorderThickness=new Thickness(edge==null?0:1)};
 }
 public static Grid Pair(UIElement left,UIElement right){
  var g=new Grid();g.ColumnDefinitions.Add(new ColumnDefinition());g.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});g.Children.Add(left);Grid.SetColumn(right,1);g.Children.Add(right);return g;
 }
 public static T Gap<T>(T item,double l=0,double top=0,double r=0,double bottom=0)where T:FrameworkElement{item.Margin=new Thickness(l,top,r,bottom);return item;}
 static ControlTemplate template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Border Name='pad' CornerRadius='10' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}'>
 <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border>
 <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='pad' Property='BorderBrush' Value='#639AFF'/><Setter TargetName='pad' Property='Opacity' Value='.83'/></Trigger>
 <Trigger Property='IsPressed' Value='True'><Setter TargetName='pad' Property='Opacity' Value='.63'/></Trigger>
 <Trigger Property='IsEnabled' Value='False'><Setter TargetName='pad' Property='Opacity' Value='.46'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
 public static Button Btn(object text,Action go,bool primary=false,double w=0,double h=38){
  var b=new Button{Content=text,FontSize=14,FontWeight=FontWeights.SemiBold,Height=h,Padding=M(w==0?15:3),Foreground=C(primary?White:Blue),Background=C(primary?Blue:Pale),BorderBrush=Brushes.Transparent,BorderThickness=new Thickness(1),Template=template,Cursor=Cursors.Hand};
  if(w>0)b.Width=w;
  b.Click+=(o,e)=>go();return b;
 }
 public static TextBlock Glyph(string glyph,int size=18,string ink=Ink){
  var t=T(glyph,size,ink);t.FontFamily=new FontFamily("Segoe MDL2 Assets");return t;
 }
 public static Button IconBtn(string glyph,string label,Action go,bool on=false){
  var b=Btn(Glyph(glyph,17,on?White:Ink),go,on,36,36);b.ToolTip=label;
  System.Windows.Automation.AutomationProperties.SetName(b,label);return b;
 }
 public static Border Mark(){
  var p=Row();p.HorizontalAlignment=HorizontalAlignment.Center;p.VerticalAlignment=VerticalAlignment.Center;
  foreach(int h in new[]{8,17,24,14,8})p.Children.Add(new Rectangle{Width=2.7,Height=h,RadiusX=1.4,RadiusY=1.4,Fill=Brushes.White,Margin=M(1.2)});
  var b=Box(p);b.Width=b.Height=38;b.Background=new LinearGradientBrush(Color.FromRgb(60,165,255),Color.FromRgb(30,76,232),60);return b;
 }
 [DllImport("user32.dll")]static extern bool SetWindowDisplayAffinity(IntPtr handle,uint f);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int n);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int n,int v);
 public Border shell;
 public Surface(bool floating=false){
  FontFamily=new FontFamily("Microsoft YaHei UI");Foreground=C(Ink);FontSize=14;
  WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;
  ShowInTaskbar=!floating;ShowActivated=!floating;Topmost=true;WindowStartupLocation=floating?WindowStartupLocation.Manual:WindowStartupLocation.CenterScreen;
  shell=Box(null,White,22,0,"#CDDEF7");shell.Margin=new Thickness(16);shell.Effect=new DropShadowEffect{BlurRadius=19,ShadowDepth=4,Opacity=.2,Color=Color.FromRgb(18,68,144)};
  Content=shell;UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  SourceInitialized+=(o,e)=>{var h=new WindowInteropHelper(this).Handle;SetWindowDisplayAffinity(h,17);if(floating)SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000080);};
 }
 public Action DragEnded;
 public void DragFrom(FrameworkElement e){e.Cursor=Cursors.SizeAll;e.MouseLeftButtonDown+=(s,a)=>{if(a.LeftButton==MouseButtonState.Pressed){DragMove();if(DragEnded!=null)DragEnded();}};}
 public static void Fade(UIElement el){el.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.4,1,TimeSpan.FromMilliseconds(170)));}
 public static ScrollViewer Scroll(UIElement text,double max){return new ScrollViewer{Content=text,MaxHeight=max,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};}
 public static void History(string text,Action clear){
  var f=new Surface{Title="声令桌面 · 会话记录",Width=Math.Min(640,SystemParameters.WorkArea.Width),SizeToContent=SizeToContent.Height};
  var input=new TextBox{Text=text,TextWrapping=TextWrapping.Wrap,IsReadOnly=true,FontSize=15,Height=Math.Min(415,SystemParameters.WorkArea.Height-220),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,BorderThickness=new Thickness(0),Background=C("#F4F8FF"),Foreground=C(Ink)};
  var h=T("会话记录",21,Ink,true);f.DragFrom(h);
  f.shell.Child=Gap(Col(Pair(h,IconBtn("\uE711","关闭",()=>f.Close())),Gap(Box(input,"#F4F8FF",12,14,Line),0,16,0,18),Pair(T("仅保留本次运行的最近 40 条动态",12,Grey),Btn("清空记录",()=>{clear();input.Text="暂无记录";}))),24,24,24,24);
  f.ShowDialog();
 }
 public static string Compose(string seed){
  var f=new Surface{Title="声令桌面 · 文字指令",Width=Math.Min(580,SystemParameters.WorkArea.Width),SizeToContent=SizeToContent.Height};
  var input=new TextBox{Text=seed,TextWrapping=TextWrapping.Wrap,AcceptsReturn=false,FontSize=16,MaxLength=500,MinHeight=100,MaxHeight=250,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,BorderThickness=new Thickness(0),Background=C("#F4F8FF"),Foreground=C(Ink)};
  var header=T("输入指令",20,Ink,true);f.DragFrom(header);
  var submit=Btn("提交指令",()=>{if(input.Text.Trim().Length>0)f.DialogResult=true;},true,110);submit.IsDefault=true;
  var cancel=Btn("取消",()=>f.Close(),false,80);cancel.IsCancel=true;
  f.shell.Child=Gap(Col(header,Gap(Box(input,"#F4F8FF",12,14,Line),0,16,0,18),Pair(T("Enter 提交  ·  Esc 取消",12,Grey),Row(Gap(cancel,0,0,10),submit))),24,24,24,24);
  f.PreviewKeyDown+=(o,e)=>{int k=Shortcut.KeyOf(e);if(Shortcut.Mod(k)==0&&Shortcut.FromWpf(k)==Profile.Current.CancelKey){e.Handled=true;f.Close();}};
  f.ContentRendered+=(o,e)=>{input.Focus();input.CaretIndex=input.Text.Length;};
  return f.ShowDialog()==true?input.Text:null;
 }
}
