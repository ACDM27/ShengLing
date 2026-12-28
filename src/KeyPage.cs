using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

partial class Setup {
 int[] bindings;
 bool twice;
 int capture=-1,solo,mode;
 Button[] fields=new Button[4];
 string CheckBindings(bool probe){
  string err=Shortcut.Validate(bindings,twice);
  if(err!=null)return err;
  if(probe)foreach(int key in bindings){err=Shortcut.Probe(key);if(err!=null)return err;}
  return null;
 }
 void BindKeys(){
  PreviewKeyDown+=(sender,e)=>{
   if(capture<0)return;
   e.Handled=true;
   if(e.IsRepeat)return;
   int key=Shortcut.KeyOf(e);
   if(Shortcut.Mod(key)!=0){solo=solo==0?key:-1;return;}
   ApplyKey(Shortcut.FromWpf(key));
  };
  PreviewKeyUp+=(sender,e)=>{
   if(capture<0)return;
   e.Handled=true;
   int v=Shortcut.KeyOf(e);
   if(v==solo)ApplyKey(v);
   else if(solo<0&&Keyboard.Modifiers==ModifierKeys.None){solo=0;Notice("组合键还需包含一个普通按键。",true);}
  };
  Deactivated+=(o,e)=>EndCapture();
 }
 void EndCapture(){
  if(capture>=0){fields[capture].Content=Shortcut.Name(bindings[capture]);fields[capture].Background=C(Pale);fields[capture].Foreground=C(Blue);}
  capture=-1;solo=0;
 }
 void ApplyKey(int code){
  int n=capture;int backup=bindings[n];bindings[n]=code;
  string error=CheckBindings(false)??Shortcut.Probe(code);
  if(error!=null)bindings[n]=backup;
  EndCapture();
  Notice(error??("已录入 "+Shortcut.Name(code)+"，保存后生效。"),error!=null);
 }
 void KeysPage(){
  var box=Col();
  for(int i=0;i<4;i++){
   int n=i;
   var key=Btn(Shortcut.Name(bindings[i]),()=>{
    bool cancel=capture==n;EndCapture();
    if(cancel){Notice("已取消录入");return;}
    capture=n;fields[n].Focus();fields[n].Content="请按键…";fields[n].Background=C(Blue);fields[n].Foreground=C(White);
    Notice("按下单键或组合键。再点一次取消录入。");
   },false,216,35);
   fields[i]=key;
   var line=Row(T(Shortcut.Labels[i],14,Ink,true));
   if(i==3){
    var dbl=new CheckBox{Content="连按两次",IsChecked=twice,Foreground=C(Grey),FontSize=13,VerticalAlignment=VerticalAlignment.Center};
    dbl.Click+=(o,e)=>{EndCapture();twice=dbl.IsChecked==true;var err=CheckBindings(false);if(err!=null){twice=!twice;dbl.IsChecked=twice;}Notice(err??"保存后生效",err!=null);};
    line.Children.Add(Gap(dbl,14));
   }
   box.Children.Add(Gap(Pair(line,key),3,i==0?0:6,3));
  }
  panel.Children.Add(Gap(Box(box,"#F7FAFF",14,12,Line),0,0,0,12));
  panel.Children.Add(Gap(Pair(T("录音方式",14,Ink,true),Btn("恢复默认设置",()=>{bindings=(int[])Shortcut.Defaults.Clone();twice=true;mode=0;manual=true;Go(2);Notice("已恢复默认快捷键，保存后生效。");},false,124,32)),0,0,0,8));
  panel.Children.Add(Options(new[]{"分键提交","按住说话","同键启停"},new[]{"单独按提交键","松开开始键提交","再按开始键提交"},mode,i=>mode=i));
  var automatic=new CheckBox{Content="停顿自动提交（不勾选时仅手动收音）",IsChecked=!manual,Foreground=C(Grey),IsEnabled=mode==0};
  automatic.Click+=(o,e)=>{EndCapture();manual=automatic.IsChecked!=true;};
  if(mode!=0)automatic.IsChecked=false;
  panel.Children.Add(Gap(automatic,2,14));
  Notice("保存时检测冲突。单键启动会占用该键。");
 }
}
