using System;
using System.IO;
using System.Text;
using System.Net;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;
class Mimo {
 static Map Parse(string raw){return new JavaScriptSerializer().Deserialize<Map>(raw);}
 public static string Text(byte[] wav,CancellationToken cancel,string key){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;var req=(HttpWebRequest)WebRequest.Create("https://api.xiaomimimo.com/v1/chat/completions");
  req.ServicePoint.Expect100Continue=false;req.AllowAutoRedirect=false;req.Method="POST";req.ContentType="application/json";req.Timeout=20000;req.ReadWriteTimeout=20000;
  req.Headers["Authorization"]="Bearer "+key;
  byte[] data=Encoding.UTF8.GetBytes("{\"model\":\"mimo-v2.5-asr\",\"stream\":false,\"messages\":[{\"role\":\"user\",\"content\":[{\"type\":\"input_audio\",\"input_audio\":{\"format\":\"wav\",\"data\":\"data:audio/wav;base64,"+Convert.ToBase64String(wav)+"\"}}]}]}");
  using(cancel.Register(req.Abort)){
   using(var s=req.GetRequestStream())s.Write(data,0,data.Length);
   using(var resp=req.GetResponse())using(var r=new StreamReader(resp.GetResponseStream())){
    object v=((Map)((Map)((System.Collections.IList)Parse(r.ReadToEnd())["choices"])[0])["message"])["content"];
    if(v is string)return ((string)v).Trim();
    string t="";foreach(Map a in (System.Collections.IList)v)if(a.ContainsKey("text"))t+=a["text"];return t.Trim();
   }
  }
 }
}


class Endpoint {
 readonly double[] samples=new double[30];
 int count, voiced, quiet;
 double peak;
 public bool Speech {get{return voiced>=5;}}
 public bool Push(double level){
  samples[count++%samples.Length]=level;
  int n=Math.Min(count,samples.Length);
  var sorted=(double[])samples.Clone();Array.Sort(sorted,0,n);
  double noise=sorted[n/5];
  peak=Math.Max(level,peak*.985);
  bool strong=level>Math.Max(135,Math.Min(650,noise*1.9));
  if(strong && (level>noise*1.55 || peak>noise*1.75))voiced++;
  bool steady=n==30 && sorted[26]<noise*1.22+12;
  bool low=level<Math.Max(135,Math.Max(peak*.23,noise*1.55));
  if(low && (level<135 || level<peak*.42 || steady || level<noise*1.35 && peak>noise*1.7))quiet++;else quiet=0;
  return Speech && quiet>=25;
 }
}
class FinishSignal {public volatile bool Done; public bool Manual;}
class Mic {
 [StructLayout(LayoutKind.Sequential,Pack=2)] struct Format{public ushort tag,ch;public uint rate,bytes;public ushort align,bits,extra;}
 [StructLayout(LayoutKind.Sequential)] struct Header{public IntPtr data;public int size,used;public IntPtr user;public int flags,loops;public IntPtr next,reserved;}
 [DllImport("winmm.dll")]static extern int waveInOpen(out IntPtr h,int id,ref Format f,IntPtr cb,IntPtr obj,int flags);
 [DllImport("winmm.dll")]static extern int waveInPrepareHeader(IntPtr h,IntPtr p,int n);
 [DllImport("winmm.dll")]static extern int waveInUnprepareHeader(IntPtr h,IntPtr p,int n);
 [DllImport("winmm.dll")]static extern int waveInAddBuffer(IntPtr h,IntPtr p,int n);
 [DllImport("winmm.dll")]static extern int waveInStart(IntPtr h);
 [DllImport("winmm.dll")]static extern int waveInReset(IntPtr h);
 [DllImport("winmm.dll")]static extern int waveInClose(IntPtr h);
 static void Check(int n){if(n!=0)throw new InvalidOperationException("麦克风不可用 · "+n);}
 public static byte[] Capture(CancellationToken ct,Action<int> meter,bool probe,FinishSignal finish=null){
  Format f=new Format{tag=1,ch=1,rate=16000,bytes=32000,align=2,bits=16};IntPtr h;
  Check(waveInOpen(out h,-1,ref f,IntPtr.Zero,IntPtr.Zero,0));
  int n=Marshal.SizeOf(typeof(Header));var p=new IntPtr[12];var buf=new IntPtr[12];
  try{
   for(int i=0;i<p.Length;i++){
    p[i]=Marshal.AllocHGlobal(n);buf[i]=Marshal.AllocHGlobal(1600);
    Marshal.StructureToPtr(new Header{data=buf[i],size=1600},p[i],false);
    Check(waveInPrepareHeader(h,p[i],n));Check(waveInAddBuffer(h,p[i],n));
   }
   if(probe)return null;
   ct.ThrowIfCancellationRequested();Check(waveInStart(h));
   var m=new MemoryStream();var w=new BinaryWriter(m);m.Position=44;
   var b=new byte[1600];var detector=new Endpoint();
   var watch=Stopwatch.StartNew();
   for(int j=0;j<900;j++){
    int i=j%p.Length;
    while((Marshal.ReadInt32(p[i],IntPtr.Size*2+8)&1)==0){ct.ThrowIfCancellationRequested();if(finish!=null&&finish.Done&&watch.ElapsedMilliseconds>j*50+500)throw new InvalidOperationException("麦克风未返回音频，请检查输入设备");if(watch.ElapsedMilliseconds>48000)throw new InvalidOperationException("录音超时，已取消");Thread.Sleep(8);}
    ct.ThrowIfCancellationRequested();int size=Marshal.ReadInt32(p[i],IntPtr.Size+4);
    Marshal.Copy(buf[i],b,0,size);Check(waveInAddBuffer(h,p[i],n));m.Write(b,0,size);
    double power=0;for(int k=0;k<size-1;k+=2){double v=BitConverter.ToInt16(b,k);power+=v*v;}
    double rms=Math.Sqrt(power/Math.Max(1,size/2));
    bool ended=detector.Push(rms);
    if(j%3==0)meter((int)rms);
    bool forced=finish!=null&&finish.Done;
    if(forced || (ended && (finish==null||!finish.Manual))){
     if(m.Length<44+6400)throw new InvalidOperationException("录音不足 0.2 秒，请重新说出指令");
     int len=(int)m.Length-44;m.Position=0;w.Write(0x46464952);w.Write(len+36);w.Write(0x45564157);w.Write(0x20746d66);w.Write(16);w.Write(65537);w.Write(16000);w.Write(32000);w.Write((short)2);w.Write((short)16);w.Write(0x61746164);w.Write(len);return m.ToArray();
    }
    if(!detector.Speech&&j>160&&(finish==null||!finish.Manual))throw new InvalidOperationException("没有听到指令，已取消");
   }
   throw new InvalidOperationException("录音达到 45 秒，已取消");
  }finally{
   waveInReset(h);for(int i=0;i<p.Length;i++)if(p[i]!=IntPtr.Zero){waveInUnprepareHeader(h,p[i],n);Marshal.FreeHGlobal(buf[i]);Marshal.FreeHGlobal(p[i]);}waveInClose(h);
  }
 }
}
partial class Voice:Form{
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint flag);
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x08000000|0x80|0x20;return c;}}
 Label title=new Label(),body=new Label();
 NotifyIcon tray=new NotifyIcon();
 Process child=new Process();
 Stopwatch clock=Stopwatch.StartNew();
 CancellationTokenSource token;
 EventWaitHandle show=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\SayhandPortableShow");
 long hide;
 bool closing,ready,failed;
 int phase; static void Status(string s){}
 void Panel(string a,string b,int ms){
  Status(a);title.Text=a;hide=ms==0?0:clock.ElapsedMilliseconds+ms;
  body.Text=b;
  if(island==null||closing||configuring)return;
  bool bad=a.Contains("异常")||a.Contains("失败")||a.Contains("未能")||a.Contains("没有响应");
  bool running=active||recording!=null||a.StartsWith("正在转写")||a.Contains("秒后");
  if(a!="快捷操作"&&!a.StartsWith("声令桌面   ·")&&!a.StartsWith("正在启动")&&!(a.StartsWith("正在听")||a.StartsWith("正在转写")))AddEntry(a,b);
  island.Present(a,b,running,recording!=null,bad,false,true);
 }
 Island island;
 List<string> entries=new List<string>();
 void AddEntry(string name,string text){
  entries.Insert(0,DateTime.Now.ToString("HH:mm:ss")+"   "+name+"\r\n"+text);
  if(entries.Count>40)entries.RemoveAt(entries.Count-1);
 }
 bool editing;
 void History(){
  if(editing||configuring||phase!=0||confirming)return;
  editing=true;
  try{Surface.History("【最近指令】\r\n"+(transcript==""?"暂无":transcript)+"\r\n\r\n【异常详情】\r\n"+(issue==""?"暂无":issue)+"\r\n\r\n"+String.Join("\r\n\r\n",entries.ToArray()),()=>{entries.Clear();transcript=issue="";});}
  finally{editing=false;}
 }
 void IslandAction(string action){
  if(configuring||closing||editing)return;
  switch(action){
   case "mic":if(recording!=null)recording.Done=true;else if(token==null)Listen();break;
   case "type":if(phase==0)Listen(true);break;
   case "edit":if(phase==3||phase==0){string seed=transcript;if(token!=null)Cancel();Listen(true,seed);}break;
   case "stop":if(token!=null)Cancel();else if(active)StopOld("已手动停止");break;
   case "history":History();break;
   case "settings":if(phase==0&&(!active||failed))Settings();break;
   case "hide":island.Minimize();break;
  }
 }
 void ShowPrompt(){
  long id=serial;hide=0;
  island.Answer=yes=>Respond(id,yes?"确认":"不要");
  island.Present(MessageAction()?"发送前核对收件人和正文":"请核对即将执行的操作",pending,true,false,false,true,true);
 }
 string Hints(){
  var p=Profile.Current;
  if(p.Speech==0)return Shortcut.Start+" 输入文字，Enter 提交，Esc 取消。";
  return (p.TalkMode==1?"按住 ":"轻按 ")+Shortcut.Start+" 开始说话，"+Shortcut.Submit+" 提交。"+(p.Manual||p.TalkMode!=0?"停顿不会提交。":"停顿也会自动提交。");
 }
 void Idle(){if(!rawKeys){Panel("快捷键暂不可用","请右键托盘选择输入指令，或重启声令桌面",8000);return;}Panel("快捷操作",Hints(),4600);}
 void Cancel(){
  if(token!=null){ReleaseKey();token.Cancel();token=null;phase=0;Panel("已取消","没有发送指令",1500);}
 }
 long serial,askedAt;
 string pending="",original="",follow="";
 long followUntil;
 static string Decision(string text,bool send){
  var s=System.Text.RegularExpressions.Regex.Replace(text,@"[\s，,。.!！、]","");
  if(System.Text.RegularExpressions.Regex.IsMatch(s,"^(取消|不要|不发|不要发|别发|取消发送|不发送|停止|不确认|先别发|不要发送|算了)$"))return "不要";
  if(s=="确认"||s=="确认执行")return "确认";
  if(send&&System.Text.RegularExpressions.Regex.IsMatch(s,"^(发|发吧|发送|确认发送|可以发|可以发送|发出去|发送吧|可以发了|确认发出|发过去吧|帮我发送|可以发送了)$"))return "确认";
  return "";
 }
 void CloseCard(){
  serial++;confirming=false;pending="";

 }
 void FinishAnswer(long id,string answer){
  token=null;phase=0;
  Respond(id,answer);
 }
 void Respond(long id,string answer){
  if(!confirming||id!=serial||failed||stopping)return;
  if(token!=null)Cancel();
  CloseCard();progress=clock.ElapsedMilliseconds;
  try{WriteLine(answer);Panel(answer=="确认"?"已确认 · 等待执行结果":"已请求取消",Shortcut.Start+" 可发起下一条指令",3000);}
  catch{Panel("未能提交确认","请检查 Sayhand 是否仍在运行",6000);}
 }
 bool MessageAction(){return pending.Contains("发送给【")||pending.Contains("发消息给");}
 void Ask(string text){
  CloseCard();pending=text;askedAt=clock.ElapsedMilliseconds;long id=serial;
  active=confirming=true;ShowPrompt();
 }
 bool active,confirming,stopping;
 long progress,stopAt;
 int denied;
 void WriteLine(string text){
   if(text.IndexOfAny(new[]{'\n','\r','\0'})>=0)throw new InvalidOperationException("指令中含有无效控制字符");
   byte[] bytes=Encoding.UTF8.GetBytes(text+"\n");
   var pipe=child.StandardInput.BaseStream;pipe.Write(bytes,0,bytes.Length);pipe.Flush();
 }
 void StopOld(string why){
  if(!active||stopping)return;
  stopping=true;stopAt=clock.ElapsedMilliseconds;
  try{WriteLine("停止");}
  catch{stopping=false;failed=true;Panel("未能停止任务","请"+Shortcut.Stop+"，再从托盘退出重开",0);return;}
  if(phase==0&&!why.Contains("切换")&&!why.Contains("手动"))Problem("执行",why);else if(phase==0)Panel("正在停止上一任务",why,8000);
  reason=why;
 }
 static int PreviewMs(int length,bool manual){
  return Math.Min(20000,(manual&&length<=12?1000:1400)+Math.Max(0,length-20)*65);
 }
 double asrDuration;
 string reason="";
 void Watch(){
  if(stopping&&clock.ElapsedMilliseconds-stopAt>5000){
   stopping=false;failed=true;active=false;Cancel();
   Panel("旧任务没有响应","请"+Shortcut.Stop+"，再从托盘退出重开",0);
  }
  if(active&&!confirming&&!stopping&&clock.ElapsedMilliseconds-progress>45000)
    StopOld("45 秒未收到操作进度，请检查目标窗口或网络");
 }
 void Receive(string s){
   // The wrapper handles speech. These capability lines describe the CLI only.
   if(!active && (s.StartsWith("语音转写不可用") && s.Contains("SAYHAND_UNUSED_BUILTIN_TRANSCRIBE")
     || s.StartsWith("语音：不可用，请在终端输入")
     || s.StartsWith("权限：非管理员，无法操作以管理员身份运行的窗口")))return;
   if(s.StartsWith("任务共")||s.StartsWith("✓")){nextRead=0;ReadErrors();}
   if(s.StartsWith("需要确认："))issue="";
   if(!stopping&&phase==0&&!confirming&&IsProblem(s)&&!s.StartsWith("已取消")&&!s.StartsWith("■ 已停止")&&!s.Contains("已停止当前任务")&&!s.StartsWith("○ 会话已关闭")){
    if(s.StartsWith("任务共")&&issue!=""){active=false;return;}
    progress=clock.ElapsedMilliseconds;
    Problem("执行",s);
    if(s.StartsWith("✓")||s.StartsWith("任务共"))active=false;
    if(!s.Contains("没有权限操作")&&!s.Contains("管理员身份运行")&&!s.Contains("Windows 拒绝了输入"))return;
   }
   if(!ready&&(s.Contains("模式：")||s.Contains("快捷键："))){ready=true;if(phase==0)Idle();}
   if(s.StartsWith("■ 已停止")||s.StartsWith("○ 会话已关闭")||s.Contains("已停止当前任务")){
     CloseCard();follow="";bool was=stopping;active=confirming=stopping=false;denied=0;
     if(phase==0){if(was && !reason.Contains("切换")&&!reason.Contains("手动"))Problem("执行",reason);else if(issue=="")Panel("任务已停止",was?reason:s,8500);}return;
   }
   if(stopping)return;
   if(s.StartsWith("需要确认：")){Ask(s.Substring(5));return;}if(s.StartsWith("→ 回复：")&&s.Contains("请选择联系人")){follow=original;followUntil=clock.ElapsedMilliseconds+90000;}if(confirming&&(s.StartsWith("✓")||s.StartsWith("任务共")))return;
   if(s.StartsWith("已确认")||s.StartsWith("已取消")){CloseCard();progress=clock.ElapsedMilliseconds;if(s.StartsWith("已确认"))Panel("已确认 · 正在执行",Shortcut.Stop+" 停止",5000);}
   if(s.StartsWith("✓")||s.StartsWith("任务共")||s.StartsWith("已取消")){
     active=confirming=false;denied=0;if(phase==0&&issue!=""&&!s.StartsWith("已取消")){Problem("执行",issue);return;}if(phase==0&&!s.StartsWith("任务共"))Panel("声令桌面",s,3200);return;
   }
   if(s.StartsWith("→")){
     progress=clock.ElapsedMilliseconds;
     if(s.Contains("没有权限操作")||s.Contains("管理员身份运行")||s.Contains("Windows 拒绝了输入")){
       if(s.Contains("管理员")||s.Contains("没有权限")||++denied>=2){
         StopOld("Windows 拒绝输入。请切回普通窗口，再按 "+Shortcut.Start+" 发新指令");return;
       }
       if(phase==0)Problem("执行",s);return;
     }
     if(!s.Contains("未执行")&&!s.Contains("失败"))denied=0;
     if(phase==0&&active&&issue=="")Panel(!Profile.Current.Execute?"演练预览":s.Contains("失败")?"操作失败":"正在操作   ·   "+Shortcut.Stop+" 停止",s,12000);
   }else if(s.StartsWith("以管理员身份运行本程序"))StopOld("目标窗口权限更高。请切回普通窗口，再按 "+Shortcut.Start);
   else if(phase==0&&(s.Contains("已暂停")||s.Contains("错误")||s.Contains("失败")||s.StartsWith("Error:")))Panel("操作遇到问题",s,8500);
 }
 async void Listen(bool keyboard=false,string seed="",bool fromKey=false){if(configuring||editing)return;
  island.Wake();
  if(!ready||failed){Panel("声令桌面尚未就绪","请等待启动完成，或退出托盘程序后重新启动",4000);return;}
  if(token!=null){Cancel();return;}
  if(active&&!confirming&&(follow==""||clock.ElapsedMilliseconds>=followUntil))StopOld("已切换到新的语音指令");if(failed)return;
  issue="";transcript="";long request=serial;bool answering=confirming;var src=new CancellationTokenSource();token=src;var ct=src.Token;
  try{
   string text;
   keyboard=keyboard||Profile.Current.Speech==0;
   if(keyboard){
    phase=1;editing=true;island.Hide();
    try{text=Surface.Compose(seed);}finally{editing=false;}
    ct.ThrowIfCancellationRequested();
    if(text==null){Cancel();return;}
   }else{
   phase=1;var signal=ArmKey();island.byButton=!fromKey;
   Panel("正在听   ·   "+Profile.Current.Input,(fromKey?Shortcut.Submit:KeyName())+" 提交   /   "+Shortcut.Cancel+" 取消   /   "+(signal.Manual?"手动收音":"停顿自动提交")+"   ·   最长 45 秒",0);
   byte[] wav=await Task.Run(()=>Mic.Capture(ct,v=>BeginInvoke(new Action(()=>{if(token==src&&phase==1)island.Meter(v);})),false,signal));ReleaseKey(signal);
   ct.ThrowIfCancellationRequested();phase=2;var asr=Stopwatch.StartNew();Panel("正在转写   ·   "+Profile.Current.Input,Shortcut.Cancel+" 取消",0);
   text=await Task.Run(()=>SpeechService.Run(Profile.Current,wav,ct));ct.ThrowIfCancellationRequested();asrDuration=asr.Elapsed.TotalSeconds;
   }
   text=text.Replace("\r"," ").Replace("\n"," ").Trim();
   transcript=text;if(text.Length==0||text.Trim('。','！','!',' ','，','？')=="")throw new InvalidOperationException("未识别到有效指令");
   transcript=text;issue="";
   if(text.Length>500)throw new InvalidOperationException("指令超过 500 字，请分段说。右键托盘查看全文");
   if((answering&&request!=serial)||(!answering&&confirming)){Panel("确认状态已变化","请重新核对后再说",3000);return;}
   if(answering){
    string decision=Decision(text,MessageAction());
    if(decision!=""){FinishAnswer(request,decision);return;}
    if(!MessageAction()||!System.Text.RegularExpressions.Regex.IsMatch(text,"^(改成|改为|修改|换成|收件人改|内容改|改发给|应该是)")){
     Panel("仍在等待确认","未执行。请点击按钮，或按 "+Shortcut.Start+" 说“确认”或“取消”",4500);return;
    }
    text="修改要求："+text+"。原发送许可无效，先核对再重新询问。";
   }else if(follow!=""&&clock.ElapsedMilliseconds<followUntil&&System.Text.RegularExpressions.Regex.IsMatch(text,"^(选|第|是|就发给|发给|给|.{1,10}(部|组|中心|团队|那个)|[一二三四五六七八九0-9])")){
    text="上次请求："+follow+"。本次对收件人的补充："+text+"。先核对，再询问发送。";
   }
   if(text.TrimEnd('。','！','!')=="取消"){Cancel();return;}
   phase=3;
   island.Wake(); // Always expose the transcript before submission.
   int previewMs=PreviewMs(text.Length,(Profile.Current.Manual||Profile.Current.TalkMode!=0)&&!keyboard);
   string timing=keyboard?"":"转写 "+asrDuration.ToString("0.0")+" 秒 · ";
   Panel(timing+(previewMs/1000.0).ToString("0.0")+" 秒后"+(Profile.Current.Execute?"执行":"演练")+" · "+Shortcut.Cancel+" 取消",text,0);
   await Task.Delay(previewMs,ct);
   ct.ThrowIfCancellationRequested();
   while(stopping)await Task.Delay(80,ct);ct.ThrowIfCancellationRequested();if(failed||(answering&&serial!=request)||(!answering&&confirming))return;if(answering)CloseCard();original=text;follow="";
   if(logPath!=null){try{offset=new FileInfo(logPath).Length;}catch(IOException){logPath=null;}}
   stopTap=-10000;WriteLine(text);active=true;confirming=false;denied=0;progress=clock.ElapsedMilliseconds;
   Panel(Profile.Current.Execute?"等待模型响应   ·   "+Shortcut.Stop+" 停止":"演练中   ·   不操作鼠标和键盘",text,15000);
  }catch(OperationCanceledException){}
  catch(Exception ex){
   if(!ct.IsCancellationRequested){
    
    string why=Profile.Error(ex);
    if(ex is IOException)why=phase==3?"操作引擎通信中断，请重启声令桌面":"读取数据失败，请检查设备或网络连接";
    if(ex is WebException&&((WebException)ex).Status==WebExceptionStatus.Timeout)why="语音服务响应超时，请检查网络后重试";
    Problem(phase==1?"录音":phase==2?"转写": "提交",why);
   }
  }finally{if(token==src){ReleaseKey();token=null;phase=0;}src.Dispose();}
 }
 void Tick(object o,EventArgs e){
  long now=clock.ElapsedMilliseconds;
  ReadErrors();Watch();if(confirming&&clock.ElapsedMilliseconds-askedAt>120000){Respond(serial,"不要");}if(show.WaitOne(0)&&!configuring)Reveal();

  island.DockWhenIdle(ready&&!failed&&!active&&!confirming&&!stopping&&phase==0&&!configuring&&!editing&&token==null);
  if(phase==0&&!configuring&&!editing){

   if(hide>1&&island.IsVisible&&island.expanded&&island.Reading&&!confirming)
    hide=Math.Max(hide,now+1500);
   if(hide>0&&now>=hide&&(confirming||hide==1||!island.Reading)){
    hide=0;
    if(confirming)ShowPrompt();
    else if(active){if(island.expanded&&!island.hiddenByUser)island.ToggleFold();}
    else if(!island.hiddenByUser)island.Present("快捷操作",Hints(),false,false,false,false,false);
   }
  }
 }
 void Output(object o,DataReceivedEventArgs e){
  if(closing||configuring||o!=child||String.IsNullOrWhiteSpace(e.Data))return;
  string s=e.Data.Trim();
  BeginInvoke(new Action(()=>{if(!closing&&!configuring&&o==child)Receive(s);}));
 }
 bool configuring;
 void End(){
  try{if(!child.HasExited){child.Kill();child.WaitForExit(3000);}}catch{}
  child.Dispose();
 }
 void Reveal(){
  if(editing||configuring||closing)return;
  if(confirming&&phase==0)ShowPrompt();
  else if(active||failed||phase!=0||island.problem||(island.hiddenByUser&&island.lastTitle=="声令桌面")){
   island.Restore();
   if(phase==0&&!failed)hide=clock.ElapsedMilliseconds+8000;
  }else {island.Wake();Idle();}
 }
 void Quit(){
  closing=true;if(rawKeys)UnhookWindowsHookEx(altHook);Cancel();CloseCard();island.Close();tray.Visible=false;tray.Dispose();End();Application.ExitThread();
 }
 void Connect(){
  logPath=null;offset=0;ready=failed=active=confirming=stopping=false;
  Panel("正在启动   ·   "+Profile.Current.Provider,Profile.Current.Input+"   /   "+Profile.Current.Model,0);
  child=new Process();child.StartInfo=Profile.Start(Profile.Current.Execute?"run --execute":"run");child.StartInfo.RedirectStandardInput=true;
  child.OutputDataReceived+=Output;child.ErrorDataReceived+=Output;
  child.Start();child.BeginOutputReadLine();child.BeginErrorReadLine();
 }
 void Settings(int page=0){
  if(configuring||editing)return;
  if((active&&!failed)||token!=null){tray.ShowBalloonTip(3000,"声令桌面","请先取消输入或停止任务，再更改设置。",ToolTipIcon.Info);return;}
  configuring=true;soloKey=holdKey=holdMods=0;stopTap=-10000;island.Hide();End();
  new Setup(page).ShowDialog();
  configuring=false;Connect();
 }
 void Run(){
  FormBorderStyle=FormBorderStyle.None;TopMost=true;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
  var handle=Handle;island=new Island{AutoDock=Profile.Current.AutoDock};island.Send=IslandAction;island.KeepOpen=()=>{
   if(!confirming&&phase==0&&island.expanded)hide=clock.ElapsedMilliseconds+(island.problem?15000:6000);
  };
  island.Closing+=(o,e)=>{if(!closing){e.Cancel=true;if(phase==0&&!confirming)island.Minimize();else if(!confirming&&island.expanded)island.ToggleFold();}};
  tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);tray.Text="声令桌面";tray.Visible=true;
  tray.MouseClick+=(o,e)=>{if(e.Button==MouseButtons.Left&&!configuring)Reveal();};
  var menu=new ContextMenuStrip();
  var startItem=menu.Items.Add("输入指令",null,(o,e)=>Listen());
  menu.Opening+=(o,e)=>startItem.Text="输入指令   ·   "+Shortcut.Start;
  var visibility=menu.Items.Add("显示或隐藏悬浮条",null,(o,e)=>{if(island.IsVisible&&!confirming&&phase==0)island.Minimize();else Reveal();});
  menu.Opening+=(o,e)=>{visibility.Text=island.IsVisible&&phase==0&&!confirming?"隐藏到托盘":"显示悬浮条";visibility.Enabled=!configuring&&!editing;};
  var dockOption=new ToolStripMenuItem("空闲时自动收至顶部"){Checked=Profile.Current.AutoDock,CheckOnClick=true};
  dockOption.Click+=(o,e)=>{
   var p=Profile.Current;bool previous=p.AutoDock;
   try{p.AutoDock=dockOption.Checked;p.Save();island.AutoDock=p.AutoDock;if(!p.AutoDock&&island.Docked)island.Peek();}
   catch{p.AutoDock=previous;dockOption.Checked=previous;tray.ShowBalloonTip(3000,"声令桌面","无法保存自动挂起设置",ToolTipIcon.Warning);}
  };
  menu.Opening+=(o,e)=>dockOption.Enabled=!configuring&&!editing&&!active&&phase==0;
  menu.Items.Add(dockOption);
  AddSpeechMenu(menu);menu.Items.Add("账号与设置",null,(o,e)=>Settings());
  menu.Items.Add("退出声令桌面",null,(o,e)=>Quit());tray.ContextMenuStrip=menu;
  StartKeys();Connect();
  var t=new System.Windows.Forms.Timer(){Interval=15};t.Tick+=Tick;t.Start();
  var health=new System.Windows.Forms.Timer(){Interval=1200};health.Tick+=(o,e)=>{if(!configuring&&child.HasExited&&!failed){failed=true;Cancel();CloseCard();Problem("引擎","进程已退出，退出码 "+child.ExitCode+"。"+issue);}};health.Start();
  Application.Run();
 }
 [STAThread]static int Main(string[] args){
  SetProcessDPIAware();Application.EnableVisualStyles();
  try{
   bool first;using(var m=new Mutex(true,"SayhandPortableDesktop",out first)){
    if(!first){EventWaitHandle ev;if(EventWaitHandle.TryOpenExisting("Local\\SayhandPortableShow",out ev))ev.Set();return 0;}
    Profile.Load();Profile.Prepare();
    var x=Profile.Current;
    if(!File.Exists(Profile.Data)||args.Length>0||(x.Api?String.IsNullOrEmpty(x.ApiKey):!Profile.Signed())){
     if(new Setup().ShowDialog()!=true)return 0;
    }
    if(Process.GetProcessesByName("sayhand").Length>0){
     MessageBox.Show("配置已保存。请先从托盘退出正在运行的声令桌面或 Sayhand，再双击启动，避免两个助手同时控制桌面。","声令桌面");return 0;
    }
    new Voice().Run();return 0;
   }
  }catch(Exception ex){MessageBox.Show("无法启动，请完整解压并保留 engine 文件夹。\n"+Profile.Error(ex),"声令桌面");return 1;}
 }
}
