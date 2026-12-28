using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Threading;
using System.Threading.Tasks;

partial class Setup:Surface {
 int page,provider,speech;
 bool connected,busy,live,manual,closed;
 string[] keys={"","",""},voiceKeys={"","",""};
 string[] ids={"deepseek-flash","gpt-6.1-terra","gpt-6.1-terra"};
 string[] names={"DeepSeek","ChatGPT","OpenAI API"};
 string[] modes={"键盘输入","DeepSeek","小米 MiMo"};
 string[] available=new string[0];
 string[] headings={"操作模型","语音与输入","快捷键","执行权限"};
 string[] hints={"选择理解屏幕、规划步骤和操作电脑的模型。","选择如何把你的指令转换为文字。","点击右侧按键框，再按单键或组合键。提交键仅在录音中生效。","决定助手可以如何操作这台电脑。"};
 string[] icons={"\uE8B8","\uE720","\uE765","\uE72E"};
 Process job;
 CancellationTokenSource recording;
 StackPanel panel,nav;
 ScrollViewer scroll;
 TextBlock feedback,headline,sub;
 Button save,prev;
 ComboBox models;
 public Setup(int initialPage=0){
  var p=Profile.Current;provider=p.Deep?0:p.Api?2:1;keys[provider]=p.ApiKey??"";ids[provider]=p.Model;speech=p.Speech;live=p.Execute;voiceKeys[speech]=p.SpeechKey??"";manual=p.Manual;bindings=Shortcut.Bindings(p);twice=p.DoubleStop;mode=p.TalkMode;BindKeys();
  Title="声令桌面 · 设置";Width=Math.Min(906,SystemParameters.WorkArea.Width);Height=Math.Min(640,SystemParameters.WorkArea.Height);
  var rail=Col();rail.Width=177;
  var brand=Row(Mark(),Gap(T("声令桌面",20,Ink,true),10));DragFrom(brand);
  rail.Children.Add(Gap(brand,6,8,0,36));
  nav=Col();rail.Children.Add(nav);
  var side=new DockPanel();var ver=Col(T("Windows  ·  0.4.3",12,Grey),Gap(T("设置仅保存在本机",12,Grey),0,5));Gap(ver,8,0,0,12);
  DockPanel.SetDock(ver,Dock.Bottom);side.Children.Add(ver);side.Children.Add(rail);
  var left=Box(side,"#F1F6FF",19,16);left.CornerRadius=new CornerRadius(20,0,0,20);DockPanel.SetDock(left,Dock.Left);
  var right=new DockPanel();var layout=new DockPanel();layout.Children.Add(left);layout.Children.Add(Gap(right,28,24,28,22));shell.Child=layout;
  headline=T("",24,Ink,true);sub=T("",14,Grey);var title=Col(headline,Gap(sub,0,7));DragFrom(title);
  var header=Gap(Pair(title,IconBtn("\uE711","关闭，不保存",()=>Close())),0,0,0,18);DockPanel.SetDock(header,Dock.Top);right.Children.Add(header);
  feedback=T("",13,Grey);prev=Btn("上一步",()=>Go(page-1),false,82);save=Btn("保存设置",()=>SaveAll(),true,114);
  var next=Btn("下一步",()=>Go(page+1),false,82);next.Name="NextPage";
  var bottom=Col(Gap(new Border{Height=1,Background=C(Line)},0,10,0,12),Pair(Gap(Scroll(feedback,68),0,0,9),Row(prev,Gap(next,7),Gap(save,7))));
  nextPage=next;
  DockPanel.SetDock(bottom,Dock.Bottom);right.Children.Add(bottom);
  panel=Col();scroll=Scroll(panel,800);right.Children.Add(scroll);
  Closed+=(o,e)=>{closed=true;if(recording!=null)recording.Cancel();try{if(job!=null&&!job.HasExited)job.Kill();}catch{}};
  PreviewKeyDown+=(o,e)=>{if(!e.Handled&&e.Key==Key.Escape){if(recording!=null)recording.Cancel();else Close();e.Handled=true;}};
  Go(initialPage);
 }
 Button nextPage;
 void Wait(bool b){busy=b;nav.IsEnabled=panel.IsEnabled=prev.IsEnabled=nextPage.IsEnabled=save.IsEnabled=!b;}
 void Notice(string s,bool error=false){feedback.Text=s;feedback.Foreground=C(error?Red:Grey);}
 void Go(int index){
  if(busy||index<0||index>3)return;
  if(page==0&&provider==2&&models!=null&&models.IsEditable)ids[2]=models.Text.Trim();
  EndCapture();page=index;panel.Children.Clear();nav.Children.Clear();scroll.ScrollToTop();headline.Text=headings[page];sub.Text=hints[page];Notice("");
  prev.Visibility=page==0?Visibility.Collapsed:Visibility.Visible;nextPage.Visibility=page==3?Visibility.Collapsed:Visibility.Visible;
  for(int i=0;i<4;i++){
   int n=i;string color=n==page?Blue:Grey;
   var b=Btn(Row(Glyph(icons[n],17,color),Gap(T(headings[n],15,color,true),13)),()=>Go(n),false,0,48);
   b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Background=C(n==page?White:"#F1F6FF");b.BorderBrush=C(n==page?Line:"#F1F6FF");
   nav.Children.Add(Gap(b,0,0,0,6));
  }
  if(page==0)ModelPage();else if(page==1)InputPage();else if(page==2)KeysPage();else PermissionPage();
  Fade(panel);
 }
 void Group(string label,FrameworkElement child){
  var h=T(label,14,Ink,true);panel.Children.Add(Gap(h,0,0,0,9));panel.Children.Add(Gap(child,0,0,0,17));
 }
 Grid Options(string[] options,string[] desc,int selected,Action<int> change){
  var g=new Grid();
  for(int i=0;i<options.Length;i++){
   int n=i;g.ColumnDefinitions.Add(new ColumnDefinition());bool pick=n==selected;
   var line=Pair(T(options[n],15,pick?Blue:Ink,true),pick?Glyph("\uE73E",14,Blue):T(""));
   var b=Btn(Col(line,Gap(T(desc[n],12,Grey),0,5)),()=>{if(!pick){change(n);Go(page);}},false,0,76);
   b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Background=C(pick?"#EFF6FF":White);b.BorderBrush=C(pick?Blue:Line);b.Padding=M(12,6);
   Gap(b,i==0?0:4,0,i==options.Length-1?0:4);Grid.SetColumn(b,i);g.Children.Add(b);
  }
  return g;
 }
 FrameworkElement Secret(string value,Action<string> update,string url){
  var pwd=new PasswordBox{Password=value,FontSize=16,BorderThickness=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center};
  var visible=new TextBox{Visibility=Visibility.Collapsed,FontSize=15,BorderThickness=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center};
  pwd.PasswordChanged+=(o,e)=>update(pwd.Password.Trim());
  visible.TextChanged+=(o,e)=>{if(visible.IsVisible)pwd.Password=visible.Text;};
  var inside=new Grid();inside.Children.Add(pwd);inside.Children.Add(visible);
  Button reveal=null;reveal=Btn("显示",()=>{
   bool on=pwd.Visibility==Visibility.Visible;
   if(on)visible.Text=pwd.Password;
   visible.Visibility=on?Visibility.Visible:Visibility.Collapsed;pwd.Visibility=on?Visibility.Collapsed:Visibility.Visible;
   reveal.Content=on?"隐藏":"显示";
  },false,60,32);
  return Pair(Box(Pair(Gap(inside,9,0,6),reveal),White,10,4,Line),Gap(Btn("获取密钥 ↗",()=>Browse(url),false,108,42),10));
 }
 void Browse(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{Notice("无法打开浏览器，请检查默认浏览器。",true);}}
 void ModelPage(){
  Group("连接方式",Options(names,new[]{"API 密钥","订阅授权","API 密钥"},provider,i=>{provider=i;connected=false;available=new string[0];}));
  if(provider==1){
   var account=Col(T("ChatGPT 订阅",16,Ink,true),Gap(T("在浏览器完成授权。已登录的账号可以直接同步模型。",13,Grey),0,6),Gap(Row(Btn("登录 ChatGPT",async()=>await Link("login"),true),Gap(Btn("同步模型",async()=>await Link("models")),8),Gap(Btn("切换账号",async()=>await Link("login --new")),8)),0,14));
   panel.Children.Add(Gap(Box(account,"#F6F9FE",14,16,Line),0,0,0,19));
  }else{
   Group(names[provider]+" · API Key",Secret(keys[provider],v=>{keys[provider]=v;connected=false;available=new string[0];},provider==0?"https://platform.deepseek.com/api_keys":"https://platform.openai.com/api-keys"));
   panel.Children.Add(Gap(Pair(T("密钥由 Windows 加密保存。API 按用量计费。",13,Grey),Btn("验证并同步",async()=>await Link(""),true)),0,0,0,16));
  }
  models=new ComboBox{IsEditable=provider==2,Height=40,FontSize=15,Foreground=C(Ink),Background=C(White),BorderBrush=C(Line),Padding=M(10,6),VerticalContentAlignment=VerticalAlignment.Center};
  models.ItemsSource=available.Length==0?new[]{ids[provider]}:available;models.SelectedItem=ids[provider];if(models.SelectedIndex<0)models.SelectedIndex=0;
  models.SelectionChanged+=(o,e)=>{if(models.SelectedItem!=null)ids[provider]=models.SelectedItem.ToString();};
  models.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((o,e)=>{if(provider==2&&models.IsEditable&&models.IsKeyboardFocusWithin){ids[provider]=models.Text.Trim();connected=false;}}));
  if(provider!=2)models.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ComboBox'>
   <Grid><ToggleButton Focusable='False' IsChecked='{Binding IsDropDownOpen,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}'>
   <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='#F6F9FE' CornerRadius='10' BorderBrush='#CFDEF5' BorderThickness='1'><Path Margin='0,0,16,0' VerticalAlignment='Center' HorizontalAlignment='Right' Stroke='#1663EA' StrokeThickness='1.7' Data='M0,0 L5,5 L10,0'/></Border></ControlTemplate></ToggleButton.Template></ToggleButton>
   <ContentPresenter Margin='14,0,38,0' VerticalAlignment='Center' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}'/>
   <Popup Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False'>
   <Border Background='White' BorderBrush='#CFDEF5' BorderThickness='1' Padding='6' CornerRadius='8' MinWidth='{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}'>
   <ScrollViewer MaxHeight='210' VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer></Border></Popup></Grid></ControlTemplate>");
  Group("当前操作模型",models);
  panel.Children.Add(T("语音转写单独设置，切换操作模型不会自动更换语音服务。",13,Grey));
  Notice(connected?"模型已同步":"选择服务后可同步模型列表");
 }
 async Task<bool> Link(string command){
  if(busy)return false;
  if(page==0&&provider==2)ids[2]=models.Text.Trim();
  int mode=provider;string k=keys[mode],id=ids[mode];
  if(mode!=1&&(k.Length<8||System.Text.RegularExpressions.Regex.IsMatch(k,@"\s"))){Notice("请填写完整的 API Key。",true);return false;}
  if(mode==2&&!Profile.Valid(id)){Notice("请填写有效的模型 ID。",true);return false;}
  Wait(true);connected=false;Notice(command.StartsWith("login")?"请在浏览器完成授权…":"正在验证连接…");
  try{
   var items=await Task.Run(()=>{
    if(mode==0)return Profile.Sync(k);
    if(mode==2){Profile.CheckApi(k,id);return new string[]{id};}
    return Profile.Models(Profile.Call(command+" --provider openai --auth chatgpt",command.StartsWith("login")?240:25,p=>job=p));
   });
   if(closed)return false;
   if(items.Length==0)throw new InvalidOperationException("未获取到可用模型，请重试。");
   available=items;ids[mode]=Array.IndexOf(items,id)>=0?id:items[0];connected=true;
   if(page==0){models.ItemsSource=items;models.SelectedItem=ids[mode];}
   Notice("已同步 "+items.Length+" 个模型");return true;
  }catch(Exception ex){if(!closed)Notice(Profile.Error(ex),true);return false;}finally{job=null;if(!closed)Wait(false);}
 }
 void InputPage(){
  Group("输入来源",Options(modes,new[]{"文字指令","语音转文字","语音转文字"},speech,i=>speech=i));
  if(speech==0){panel.Children.Add(Box(T("使用开始键唤起输入框。按 Enter 提交，Esc 取消。",15),Pale,12,17));return;}
  if(speech==1&&provider==0)panel.Children.Add(Gap(Box(T("使用操作模型的 DeepSeek 密钥，无需重复填写。"),Pale,12,16),0,0,0,16));
  else Group(modes[speech]+" · API Key",Secret(voiceKeys[speech],v=>voiceKeys[speech]=v,speech==1?"https://platform.deepseek.com/api_keys":"https://platform.xiaomimimo.com/"));
  panel.Children.Add(Box(Col(Pair(T("默认麦克风",15,Ink,true),Btn("试说一句",()=>TryVoice(),true)),Gap(T("试音时停顿自动结束，Esc 取消。录音会发往 "+modes[speech]+"，仅转写，不执行。可能产生 API 费用。",13,Grey),0,12)),"#F6F9FE",12,16,Line));
  Notice("收音键和手动模式可在「快捷键」中调整");
 }
 void PermissionPage(){
  Group("操作权限",Options(new[]{"演练模式","实际操作"},new[]{"只预览，不操作电脑","允许点击和输入"},live?1:0,i=>live=i==1));
  var x=Draft();
  Group("配置概览",Box(Col(Pair(T("桌面操作",14,Grey),T(x.Provider+"  /  "+x.Model,14,Ink,true)),Gap(Pair(T("输入方式",14,Grey),T(x.Input,14,Ink,true)),0,14),Gap(Pair(T("录音结束",14,Grey),T(speech==0?"不使用麦克风":mode==1?"松开提交":mode==2?"同键启停":manual?"手动提交":"自动或手动",14,Ink,true)),0,14)),"#F6F9FE",12,18,Line));
  panel.Children.Add(T("两种模式都会把屏幕截图和指令发送至 "+(provider==0?"DeepSeek":"OpenAI")+"。请关闭敏感窗口。发送、删除或付款时，请认真核对确认内容。",14,Grey));
  Notice("保存后重新连接操作引擎");
 }
 Profile Draft(){return new Profile{AutoDock=Profile.Current.AutoDock,Manual=manual,StartKey=bindings[0],FinishKey=bindings[1],CancelKey=bindings[2],StopKey=bindings[3],DoubleStop=twice,TalkMode=mode,Deep=provider==0,Api=provider!=1,ApiKey=provider==1?"":keys[provider],Model=ids[provider],Speech=speech,SpeechKey=speech==0||speech==1&&provider==0?"":voiceKeys[speech],Execute=live};}
 bool Enough(){
  if(speech!=0&&(speech==1&&provider==0?keys[0]:voiceKeys[speech]).Length<8){Go(1);Notice("请填写语音服务密钥，或选键盘输入。",true);return false;}return true;
 }
 async void TryVoice(){
  if(!Enough()||busy)return;var x=Draft();Wait(true);recording=new CancellationTokenSource();var ct=recording.Token;
  try{
   Notice("正在听，请说一句话。停顿自动结束，Esc 取消。");
   var data=await Task.Run(()=>Mic.Capture(ct,n=>{},false));ct.ThrowIfCancellationRequested();
   Notice("正在转写…");var r=await Task.Run(()=>SpeechService.Run(x,data,ct));if(!closed)Notice("识别结果 · "+r);
  }catch(Exception ex){if(!closed)Notice(ct.IsCancellationRequested?"已取消试音":Profile.Error(ex),true);}
  finally{recording.Dispose();recording=null;if(!closed)Wait(false);}
 }
 async void SaveAll(){
  if(busy)return;
  EndCapture();
  var conflict=CheckBindings(true);
  if(conflict!=null){Go(2);Notice(conflict,true);return;}
  if(page==0&&provider==2)ids[2]=models.Text.Trim();
  var old=Profile.Current;
  bool same=System.IO.File.Exists(Profile.Data)&&provider==(old.Deep?0:old.Api?2:1)&&keys[provider]==(old.ApiKey??"")&&ids[provider]==old.Model;
  if(!same&&!connected){
   if(page!=0)Go(0);
   if(!await Link(provider==1?"models":""))return;
   if(closed)return;
   Notice("已验证，请核对所选模型后再次保存。");return;
  }
  if(!Profile.Valid(ids[provider])){Go(0);Notice("请填写有效模型。",true);return;}
  if(!Enough())return;
  if(!System.IO.File.Exists(Profile.Data)&&page!=3){Go(3);Notice("请核对操作权限后保存。");return;}
  Wait(true);
  try{
   if(speech!=0){Notice("检查麦克风…");await Task.Run(()=>Mic.Capture(CancellationToken.None,n=>{},true));}
   if(closed)return;
   Draft().Save();DialogResult=true;
  }catch(Exception ex){if(!closed)Notice(Profile.Error(ex),true);}finally{if(!closed)Wait(false);}
 }
}
