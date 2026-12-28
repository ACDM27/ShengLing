using System;
using System.Windows.Forms;
partial class Voice{
 [STAThread]static void TestMain(){}
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
 [STAThread]public static void RunTests(){
  foreach(int floor in new[]{50,320,1100}){
   var d=new Endpoint();
   for(int i=0;i<60;i++)CheckNoise(!d.Push(floor));
   Check(!d.Speech,"steady noise "+floor);
   for(int i=0;i<45;i++)d.Push(i%2==0?3800:1700);
   bool end=false;
   for(int i=0;i<62;i++)end|=d.Push(floor);
   Check(end,"end "+floor);
  }
  var v=new Voice();var host=v.Handle;
  foreach(int k in new[]{32,119,13}){
   Profile.Current.FinishKey=k;
   var signal=v.ArmKey();
   Check(v.MatchKey(k),"submit matches "+k);Application.DoEvents();
   Check(signal.Done,"hotkey "+k);v.ReleaseKey();
   Check(!v.MatchKey(k),"free outside recording "+k);
  }
  Profile.Current=new Profile();
  Check(Shortcut.Validate(Shortcut.Defaults,true)==null,"defaults allow Esc and double Esc");
  Check(Shortcut.Validate(Shortcut.Defaults,false)!=null,"single Esc conflict");
  Check(Shortcut.Validate(new[]{113,113,27,27},true)!=null,"duplicate rejected");
  Check(Shortcut.Validate(new[]{113,32,27,115+256},false)!=null,"system reserved");
  Check(Shortcut.Name(544)=="Ctrl + 空格"&&Shortcut.Name(337)=="Alt + Q","chord labels");
  Check(Shortcut.Probe(32)==null,"space available");
  Profile.Current.StartKey=337;Profile.Current.FinishKey=544;Profile.Current.CancelKey=114;Profile.Current.StopKey=115;Profile.Current.DoubleStop=false;
  var rec=v.ArmKey();Check(!v.MatchKey(32)&&v.MatchKey(544),"exact modifier match");Application.DoEvents();Check(rec.Done,"Ctrl Space submit");v.ReleaseKey();
  Profile.Current.TalkMode=2;rec=v.ArmKey();Check(v.MatchKey(337),"toggle submit");Application.DoEvents();Check(rec.Done&&rec.Manual,"toggle manual");v.ReleaseKey();
  Profile.Current.TalkMode=1;rec=v.ArmKey();v.holdKey=81;v.holdMods=1;v.ReleaseHold(164);Application.DoEvents();Check(rec.Done,"release modifier submits");v.ReleaseKey();
  Profile.Current=new Profile();
  var f=new System.Drawing.Font("Microsoft YaHei UI",11);
  Check(Measure(new string('你',500),f,850)>200,"long Chinese");
  Check(Wrap(new string('W',500),f,850).Contains("\n"),"long URL");
  Check(IsProblem("→ 回复：没有找到目标窗口")&&IsProblem("Error: HTTP 401")&&!IsProblem("✓ 已完成"),"errors");
  Check(PreviewMs(7,true)==1000&&PreviewMs(7,false)==1400&&PreviewMs(300,true)>15000,"manual preview timing");
  Check(!Physical(16)&&!Physical(18)&&Physical(1)&&Physical(129),"ignore injected Alt");
  v.phase=2;v.token=new System.Threading.CancellationTokenSource();
  v.FinishAnswer(-1,"不要");Check(v.phase==0&&v.token==null,"reset after voice answer");
  bool invalid=false;
  try{v.WriteLine("a\nb");}catch(InvalidOperationException ex){invalid=ex.Message.Contains("控制字符");}
  Check(invalid,"single command per line");
  v.rawKeys=true;
  v.Receive("语音转写不可用（openai），仅支持文字输入：缺少 SAYHAND_UNUSED_BUILTIN_TRANSCRIBE");
  v.Receive("模式：实际操作");
  v.Receive("语音：不可用，请在终端输入");
  v.Receive("权限：非管理员，无法操作以管理员身份运行的窗口");
  Check(v.ready&&v.issue==""&&!v.title.Text.Contains("异常"),"startup diagnostics");
  v.active=true;v.nextRead=long.MaxValue;
  v.Receive("→ 无法操作以管理员身份运行的窗口");
  Check(v.issue.Contains("无法操作"),"real permission failure");
  v.failed=false;v.stopping=false;v.active=true;v.nextRead=0;v.issue="";v.logPath="fixture.jsonl";
  System.IO.File.WriteAllText(v.logPath,"{\"ev\":\"ask_failed\",\"error\":\"deadline has elapsed\"}\n");
  v.ReadErrors();v.Receive("✓ 已结束");v.Receive("任务共 1 步");
  Check(v.issue.Contains("模型请求超时")&&v.body.Text.Contains("模型请求超时"),"timeout persists after summary");
  v.Dispose();
  var ui=new Island();
  ui.Present("快捷操作","试用",false,false,false,false,false);
  double narrow=ui.Width;ui.Open(true);Check(ui.Width>narrow,"expanded island");
  ui.Present("正在听","空格提交",true,true,false,false,true);ui.Meter(1500);
  Check(ui.record&&ui.busy&&ui.expanded,"waveform mode");
  ui.Present("请核对操作",new string('文',500),true,false,false,true,true);
  ui.UpdateLayout();Check(ui.prompt&&ui.lastBody.Length==500&&ui.ActualHeight<=System.Windows.SystemParameters.WorkArea.Height,"confirmation and long text");
  ui.Minimize();Check(ui.IsVisible&&ui.expanded,"confirmation remains visible");
  ui.Present("正在操作","步骤一",true,false,false,false,true);
  ui.ToggleFold();
  ui.Present("正在操作","步骤二",true,false,false,false,true);
  Check(ui.IsVisible&&!ui.expanded&&ui.lastBody=="步骤二","manual fold retains progress");
  ui.ToggleFold();Check(ui.expanded&&!ui.foldedByUser,"explicit unfold");
  ui.Minimize();
  ui.Present("执行异常","超时",true,false,true,false,true);
  Check(!ui.IsVisible&&ui.hiddenByUser&&ui.lastBody=="超时","hidden during error");
  ui.Present("声令桌面","任务结束",false,false,false,false,true);
  Check(!ui.IsVisible,"hidden after completion");
  ui.Restore();Check(ui.IsVisible&&ui.expanded&&ui.lastBody=="任务结束","tray restore");
  ui.Minimize();ui.Wake();ui.Present("正在听","录音",true,true,false,false,true);
  Check(ui.IsVisible&&ui.record&&ui.expanded,"new input wakes");
  ui.Minimize();ui.Present("确认","确认内容",true,false,false,true,true);
  Check(ui.IsVisible&&ui.prompt&&ui.expanded,"confirmation wakes");
  ui.DockNow();Check(!ui.Docked&&ui.prompt,"never dock confirmation");
  ui.Present("快捷操作","待机",false,false,false,false,false);
  ui.DockNow();
  var timer=System.Diagnostics.Stopwatch.StartNew();
  while(timer.ElapsedMilliseconds<450){Application.DoEvents();System.Threading.Thread.Sleep(10);}
  Check(ui.Docked&&ui.Width==96&&ui.ActualHeight<13,"minimal top edge");
  ui.Peek();ui.UpdateLayout();
  Check(!ui.Docked&&ui.Width==narrow&&!ui.expanded,"pointer wake");
  ui.DockNow();ui.Present("正在听","测试",true,true,false,false,true);
  timer.Restart();while(timer.ElapsedMilliseconds<350){Application.DoEvents();System.Threading.Thread.Sleep(10);}
  Check(!ui.Docked&&ui.record&&ui.expanded,"recording interrupts slide");
  ui.Close();
  var settings=new Setup();
  var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
  for(int i=0;i<4;i++)typeof(Setup).GetMethod("Go",flags).Invoke(settings,new object[]{i});
  var draft=(Profile)typeof(Setup).GetMethod("Draft",flags).Invoke(settings,null);
  Check(draft.Model==Profile.Current.Model&&draft.Speech==Profile.Current.Speech&&draft.Manual==Profile.Current.Manual&&draft.FinishKey==Profile.Current.FinishKey&&draft.Execute==Profile.Current.Execute,"settings round trip");
  settings.Close();
 }
 static void CheckNoise(bool ok){if(!ok)throw new Exception("noise");}
}
class Tests{[STAThread]public static void Main(){Voice.RunTests();}}
