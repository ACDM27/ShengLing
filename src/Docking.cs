using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

partial class Island {
 public bool Docked {get;private set;}
 public bool AutoDock=true;
 readonly Stopwatch rest=Stopwatch.StartNew();
 readonly Stopwatch slide=new Stopwatch();
 readonly DispatcherTimer motion=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(15)};
 readonly TranslateTransform shift=new TranslateTransform();
 Border tab;
 double origin,edge;
 bool hovering;
 void InitDock(){
  shell.RenderTransform=shift;
  var grip=Box(null,"#ECF6FF",2);
  grip.Width=35;grip.Height=2;grip.VerticalAlignment=VerticalAlignment.Center;grip.HorizontalAlignment=HorizontalAlignment.Center;
  tab=Box(grip,Blue,0);
  tab.CornerRadius=new CornerRadius(0,0,7,7);
  tab.Background=new LinearGradientBrush(Color.FromRgb(55,157,255),Color.FromRgb(24,87,230),0);
  tab.Height=9;tab.Width=96;tab.Cursor=Cursors.Hand;
  System.Windows.Automation.AutomationProperties.SetName(tab,"移入显示声令桌面");
  tab.MouseEnter+=(o,e)=>Peek();
  tab.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;Peek();};
  MouseMove+=(o,e)=>{if(!Docked&&!motion.IsEnabled)rest.Restart();};
  MouseLeave+=(o,e)=>{if(!Docked&&!motion.IsEnabled)rest.Restart();};
  PreviewMouseDown+=(o,e)=>{if(!Docked){CancelSlide();rest.Restart();}};
  motion.Tick+=(o,e)=>{
   double t=Math.Min(1,slide.Elapsed.TotalMilliseconds/230.0);
   double k=1-Math.Pow(1-t,3);
   Top=origin+(edge-origin)*k;
   shift.Y=-ActualHeight*k;
   if(t>=1)FinishDock();
  };
  Closed+=(o,e)=>motion.Stop();
 }
 void CancelSlide(){
  if(!motion.IsEnabled)return;
  motion.Stop();shift.Y=0;Fit();
 }
 public void DockWhenIdle(bool eligible){
  if(!AutoDock){CancelSlide();return;}
  if(Docked||motion.IsEnabled)return;
  if(!eligible||!AutoDock||busy||record||prompt||expanded||hiddenByUser||!IsVisible||IsMouseCaptureWithin){
   rest.Restart();return;
  }
  if(hovering){
   // Include the gap between the physical screen edge and the rounded bar.
   var pos=PointFromScreen(new Point(System.Windows.Forms.Cursor.Position.X,System.Windows.Forms.Cursor.Position.Y));
   if(pos.X>=0&&pos.X<=ActualWidth&&pos.Y>=-5&&pos.Y<=ActualHeight){rest.Restart();return;}
  }
  if(rest.ElapsedMilliseconds<(hovering?2200:3800))return;
  if(IsMouseOver&&rest.ElapsedMilliseconds<12000)return;
  DockNow();
 }
 public void DockNow(){
  if(Docked||motion.IsEnabled||busy||record||prompt||expanded||hiddenByUser||!IsVisible)return;
  var area=Area();origin=Top;edge=area.Top;
  shift.BeginAnimation(TranslateTransform.YProperty,null);
  if(!SystemParameters.ClientAreaAnimation){FinishDock();return;}
  slide.Restart();motion.Start();
 }
 void FinishDock(){
  motion.Stop();
  Docked=true;hovering=false;
  center=Left+Width/2;anchor=edge+2;
  shift.Y=0;Content=tab;Width=tab.Width;
  Left=center-Width/2;Top=edge;SyncPulse();
 }
 public void Peek(){
  if(!Docked||hiddenByUser)return;
  Undock(true);
 }
 void Undock(bool animate){
  CancelSlide();rest.Restart();
  if(!Docked)return;
  Docked=false;hovering=animate;
  Content=shell;Width=Math.Min(Area().Width+4,363);
  Fit();
  if(animate&&SystemParameters.ClientAreaAnimation){
   var a=new DoubleAnimation(-84,0,TimeSpan.FromMilliseconds(190)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
   shift.BeginAnimation(TranslateTransform.YProperty,a);
  }
 }
}
