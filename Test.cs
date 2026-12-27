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
  var v=new Voice();
  foreach(int k in new[]{32,119,13}){
   Profile.Current.FinishKey=k;
   var signal=v.ArmKey();
   var m=Message.Create(v.Handle,0x312,(IntPtr)v.keyId,IntPtr.Zero);
   v.WndProc(ref m);Check(signal.Done,"hotkey "+k);v.ReleaseKey();
  }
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
 }
 static void CheckNoise(bool ok){if(!ok)throw new Exception("noise");}
}
class Tests{[STAThread]public static void Main(){Voice.RunTests();}}
