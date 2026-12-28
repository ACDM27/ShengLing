using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Collections.Generic;

partial class Island:Surface {
 public Action<string> Send;
 public Action<bool> Answer;
 public bool expanded,byButton;
 public bool hiddenByUser {get;private set;}
 public bool foldedByUser {get;private set;}
 public bool Reading {get{return IsMouseOver||IsMouseCaptureWithin;}}
 public void Wake(){
  Undock(false);hiddenByUser=false;foldedByUser=false;
 }
 public void ToggleFold(){
  if(prompt)return;
  foldedByUser=expanded;
  Open(!expanded);
  if(KeepOpen!=null)KeepOpen();
 }
 void SyncPulse(){
  if(IsVisible&&expanded&&busy)pulse.Start();else pulse.Stop();
 }
 public void Restore(){
  Wake();Open(true);if(!IsVisible)Show();Fit();SyncPulse();
 }

 public string lastTitle="",lastBody="";
 public bool busy,record,problem,prompt;
 double center,anchor;
 bool pinned;
 public Action KeepOpen;
 StackPanel content,head;
 TextBlock state,elapsed,detail;
 Button fold,primary,stop,typing;
 Border logo;
 Rectangle[] bars=new Rectangle[34];
 DispatcherTimer pulse=new DispatcherTimer();
 DateTime started;
 int step;
 double volume;
 public Island():base(true){
  Title="声令桌面";SizeToContent=SizeToContent.Height;
  var area=SystemParameters.WorkArea;center=area.Left+area.Width/2;anchor=area.Top+2;
  head=Row();head.VerticalAlignment=VerticalAlignment.Center;
  logo=Mark();DragFrom(logo);logo.ToolTip="拖动悬浮条";
  state=T("声令桌面",15,Ink,true);state.TextWrapping=TextWrapping.NoWrap;state.TextTrimming=TextTrimming.CharacterEllipsis;
  detail=T("",11,Grey);detail.TextTrimming=TextTrimming.CharacterEllipsis;detail.TextWrapping=TextWrapping.NoWrap;
  var descriptions=Col(state,Gap(detail,0,1));descriptions.VerticalAlignment=VerticalAlignment.Center;
  var hold=Box(descriptions,White,0);DragFrom(hold);
  primary=IconBtn("\uE720","开始说话 · "+Shortcut.Start,()=>Send("mic"),true);
  typing=IconBtn("\uE765","文字输入",()=>Send("type"));
  stop=IconBtn("\uE71A","停止",()=>Send("stop"));
  fold=IconBtn("\uE70D","展开",ToggleFold);
  foreach(var b in new[]{typing,primary,stop,fold})head.Children.Add(Gap(b,5));
  var row=Pair(Gap(hold,49,0,6),head);row.Height=42;logo.HorizontalAlignment=HorizontalAlignment.Left;row.Children.Add(logo);
  content=Col();
  shell.Child=Gap(Col(row,content),11,8,11,8);
  InitDock();Top=anchor;
  DragEnded=()=>{RememberPosition();rest.Restart();Fit();};

  SizeChanged+=(o,e)=>Fit();
  pulse.Interval=TimeSpan.FromMilliseconds(85);
  pulse.Tick+=(o,e)=>{
   if(!IsVisible||!busy)return;
   if(elapsed!=null)elapsed.Text=(DateTime.Now-started).ToString(@"mm\:ss");
   if(!record||!expanded)return;
   step++;
   for(int i=0;i<bars.Length;i++)if(bars[i]!=null)bars[i].Height=4+volume*(.3+.7*Math.Abs(Math.Sin(i*.67+step*.32)))*(1-.45*Math.Abs(i-16)/17);
   volume*=.92;
  };
  IsVisibleChanged+=(o,e)=>SyncPulse();
  Closed+=(o,e)=>pulse.Stop();
  Open(false);
 }
 void RememberPosition(){center=Left+Width/2;anchor=Top;pinned=true;}
 Rect Area(){
  if(!pinned)return SystemParameters.WorkArea;
  var src=PresentationSource.FromVisual(this);
  if(src==null)return SystemParameters.WorkArea;
  var m=src.CompositionTarget.TransformToDevice;
  var r=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)(center*m.M11),(int)((anchor+32)*m.M22))).WorkingArea;
  return new Rect(r.X/m.M11,r.Y/m.M22,r.Width/m.M11,r.Height/m.M22);
 }
 void Fit(){
  if(Docked||motion.IsEnabled)return;
  var a=Area();Left=Math.Max(a.Left-5,Math.Min(center-Width/2,a.Right-Width+5));
  Top=Math.Max(a.Top-5,Math.Min(anchor,a.Bottom-ActualHeight+5));
 }
 public void Meter(int level){volume=Math.Min(36,3+Math.Sqrt(level)*.68);}
 public void Present(string a,string b,bool running,bool listening,bool bad,bool confirm,bool show){
  if(!busy||listening!=record||a.StartsWith("等待模型响应"))started=DateTime.Now;
  lastTitle=a;lastBody=b;busy=running;record=listening;problem=bad;prompt=confirm;
  if(confirm)Wake();
  if(hiddenByUser){SyncPulse();return;}
  Open(confirm||(show&&!foldedByUser));
  if(!IsVisible)Show();
 }
 public void Open(bool wide){
  Undock(false);
  bool change=expanded!=wide;expanded=wide;
  var p=Profile.Current;
  Width=Math.Min(Area().Width+4,wide?548:363);
  shell.CornerRadius=new CornerRadius(wide?22:30);
  fold.Content=Glyph(wide?"\uE70E":"\uE70D");fold.ToolTip=wide?"收起":"展开";System.Windows.Automation.AutomationProperties.SetName(fold,fold.ToolTip.ToString());
  fold.Visibility=prompt?Visibility.Collapsed:Visibility.Visible;
  primary.Content=Glyph(record?"\uE73E":p.Speech==0?"\uE765":"\uE720",17,White);
  primary.ToolTip=record?"结束录音并提交":p.Speech==0?"输入指令":"开始说话 · "+Shortcut.Start;
  primary.Visibility=!busy||record||prompt?Visibility.Visible:Visibility.Collapsed;
  typing.Visibility=!busy&&p.Speech!=0?Visibility.Visible:Visibility.Collapsed;
  stop.Visibility=busy&&!prompt?Visibility.Visible:Visibility.Collapsed;
  stop.Background=C("#FFEDF0");stop.Content=Glyph("\uE71A",16,Red);
  bool preview=lastTitle.Contains("秒后");
  state.Text=preview?"核对指令":problem?"需要注意":prompt?"等待确认":record?"正在听":busy?lastTitle.Split('·')[0].Trim():"声令桌面";
  state.Foreground=C(problem?Red:Ink);
  System.Windows.Automation.AutomationProperties.SetName(primary,primary.ToolTip.ToString());
  detail.Text=record?(byButton?Shortcut.Name(p.FinishKey):Shortcut.Submit)+" 提交":preview||lastTitle.StartsWith("正在转写")?Shortcut.Cancel+" 取消":prompt?Shortcut.Start+" 语音确认":busy?Shortcut.Stop+" 停止":(p.Execute?"实际操作":"演练模式")+"  ·  "+Shortcut.Start;
  detail.ToolTip=detail.Text;
  content.Children.Clear();content.Visibility=wide?Visibility.Visible:Visibility.Collapsed;
  if(wide){
   var pad=Col();content.Children.Add(Gap(pad,5,10,5,6));
   pad.Children.Add(new Border{Background=C(Line),Height=1});
   if(record){
    var wave=Row();wave.Height=47;wave.HorizontalAlignment=HorizontalAlignment.Center;
    for(int i=0;i<bars.Length;i++){bars[i]=new Rectangle{RadiusX=2,RadiusY=2,Height=5,Width=4,Fill=C(i%3==0?"#71B7FF":Blue),Margin=M(3)};wave.Children.Add(bars[i]);}
    pad.Children.Add(Gap(wave,0,6));
   }
   elapsed=T("",13,Blue,true);
   var caption=T(lastTitle,13,problem?Red:Blue,true);
   pad.Children.Add(Gap(Pair(caption,elapsed),1,13,0,7));
   var info=T(lastBody,15,Ink);
   var reading=Scroll(info,Math.Min(420,Math.Max(100,Area().Height-315)));
   pad.Children.Add(Box(reading,problem?"#FFF2F3":"#F4F8FF",12,13));
   if(prompt){
    pad.Children.Add(Gap(T(Shortcut.Start+" 说“确认”或“取消”，发送前也可说“改成…”",12,Grey),1,10));
    var no=Btn("取消",()=>Answer(false),false,88);
    var yes=Btn(lastTitle.StartsWith("发送")?"确认发送":"确认执行",()=>Answer(true),true,114);
    var buttons=Row(no,Gap(yes,8));buttons.HorizontalAlignment=HorizontalAlignment.Right;pad.Children.Add(Gap(buttons,0,12));
   }else{
    var meta=T(p.Provider+"  /  "+p.Model+"\n"+p.Input+(p.Speech==0?"":p.TalkMode==1?"  ·  按住说话":p.TalkMode==2?"  ·  同键启停":p.Manual?"  ·  手动收音":"  ·  停顿提交"),12,Grey);
    var tools=Row(IconBtn("\uE81C","本次会话记录",()=>Send("history")),Gap(IconBtn("\uE713","模型与设置",()=>Send("settings")),6),Gap(IconBtn("\uE921","隐藏到托盘",()=>Send("hide")),6));
    if(busy){
     tools.Children.Clear();
     tools.Children.Add(T(record?"点击 ✓ 提交":preview?"":"请稍候",13,Grey));
    }
    if((problem&&!busy||preview)&&!prompt)tools.Children.Insert(0,Gap(Btn("修改",()=>Send("edit"),false,60,36),0,0,6));
    pad.Children.Add(Gap(Pair(meta,tools),2,12));
   }
  }
  Fit();SyncPulse();if(change&&wide)Fade(content);
 }
 public void Minimize(){if(prompt)return;CancelSlide();hiddenByUser=true;Hide();SyncPulse();}
}
