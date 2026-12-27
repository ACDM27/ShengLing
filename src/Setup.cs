using System;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

class Setup:Form {
 Color ink=Color.FromArgb(21,39,62),muted=Color.FromArgb(74,94,115),blue=Color.FromArgb(18,88,205),light=Color.FromArgb(235,242,253),teal=Color.FromArgb(100,227,210);
 Panel rail,main;
 Label[] steps=new Label[3]; Label feedback;
 Button next,back;
 int page,provider,speech;
 bool connected,busy,live;
 string[] keys={"","",""};
 string[] ids={"deepseek-flash","gpt-6.1-terra","gpt-6.1-terra"};
 string[] names={"DeepSeek","ChatGPT","OpenAI API"};
 string[] available=new string[0];
 string extra="",mic="";
 Process job;
 ComboBox models;
 TextBox key,other;
 float ScaleFactor=1;
 static Font F(float size,bool bold=false){return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 T Put<T>(Control p,T c,int x,int y,int w,int h)where T:Control{
  c.SetBounds(x,y,w,h);p.Controls.Add(c);return c;
 }
 Label L(Control p,string s,int x,int y,int w,int h,int size,Color color,bool bold=false){
  return Put(p,new Label{Text=s,AutoSize=false,Font=F(size,bold),ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false},x,y,w,h);
 }
 Button B(Control p,string s,int x,int y,int w,int h,bool on,Action fn){
  var b=Put(p,new Button{Font=F(15,true),Text=s,FlatStyle=FlatStyle.Flat,ForeColor=on?Color.White:blue,BackColor=on?blue:light,Cursor=Cursors.Hand,UseVisualStyleBackColor=false},x,y,w,h);
  b.FlatAppearance.BorderSize=0;b.Click+=(o,e)=>fn();return b;
 }
 TextBox Secret(string val,int y){
  var t=Put(main,new TextBox{UseSystemPasswordChar=true,Font=F(18),Text=val,MaxLength=512},0,y,501,34);
  var reveal=Put(main,new CheckBox{Text="显示",Font=F(14),ForeColor=muted},514,y,74,30);
  reveal.CheckedChanged+=(o,e)=>t.UseSystemPasswordChar=!reveal.Checked;return t;
 }
 void Notice(string s,bool error=false){feedback.ForeColor=error?Color.Firebrick:Color.FromArgb(0,112,98);feedback.Text=s;}
 void Wait(bool b){busy=b;main.Enabled=next.Enabled=back.Enabled=!b;UseWaitCursor=b;}
 public Setup(){
  Text="声令桌面  /  连接与设置";StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  AutoScaleMode=AutoScaleMode.None;BackColor=Color.White;ClientSize=new Size(922,596);Font=F(15);Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  var x=Profile.Current;provider=x.Deep?0:x.Api?2:1;keys[provider]=x.ApiKey;ids[provider]=x.Model;speech=x.Speech;live=x.Execute;extra=x.SpeechKey;
  rail=Put(this,new Panel{BackColor=ink},0,0,248,596);
  Put(rail,new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom},26,37,50,50);
  L(rail,"声令桌面",88,35,155,50,27,Color.White,true);
  L(rail,"用声音，指挥电脑",28,107,209,26,15,teal,true);
  for(int i=0;i<3;i++)steps[i]=L(rail,"",24,195+66*i,201,51,16,Color.White,true);
  L(rail,"右 Alt   唤起助手\nEsc × 2   停止任务",27,473,210,73,15,Color.FromArgb(185,210,231));
  main=Put(this,new Panel(),286,32,609,424);
  feedback=L(this,"",286,458,602,53,15,muted);
  back=B(this,"上一步",286,522,107,46,false,()=>{Remember();page--;Draw();});
  next=B(this,"下一步",709,522,176,46,true,()=>Advance());
  FormClosing+=(o,e)=>{if(recording!=null)recording.Cancel();try{if(job!=null&&!job.HasExited)job.Kill();}catch{}};
  Draw();
  using(var g=CreateGraphics())ScaleFactor=Math.Min(g.DpiX/96f,Math.Min((Screen.PrimaryScreen.WorkingArea.Width-28)/922f,(Screen.PrimaryScreen.WorkingArea.Height-60)/596f));
  if(Math.Abs(ScaleFactor-1)>.02f){Scale(new SizeF(ScaleFactor,ScaleFactor));ScaleFonts(this);}
 }
 void ScaleFonts(Control c){foreach(Control t in c.Controls){t.Font=F(t.Font.Size*ScaleFactor,t.Font.Bold);ScaleFonts(t);}}
 void Remember(){
  if(page==0){if(key!=null)keys[provider]=key.Text.Trim();ids[provider]=models.Text.Trim();}
  if(page==1&&other!=null)extra=other.Text.Trim();
 }
 void Draw(){
  main.SuspendLayout();while(main.Controls.Count>0)main.Controls[0].Dispose();
  Notice("");back.Visible=page>0;next.Text=page==2?"保存并启动":"下一步  →";
  string[] labels={"连接模型","选择输入方式","检查并启动"};
  for(int i=0;i<3;i++){steps[i].Text="   "+(i<page?"✓ ":"0"+(i+1))+"      "+labels[i];steps[i].BackColor=i==page?Color.FromArgb(41,66,97):ink;steps[i].ForeColor=i<=page?teal:Color.FromArgb(164,188,211);}
  L(main,new[]{"选择电脑操作模型","你想怎样下达指令？","声令桌面已准备就绪"}[page],0,0,605,53,28,ink,true);
  if(page==0)ModelPage();else if(page==1)InputPage();else Summary();
  if(Math.Abs(ScaleFactor-1)>.02f){foreach(Control c in main.Controls)c.Scale(new SizeF(ScaleFactor,ScaleFactor));ScaleFonts(main);}
  main.ResumeLayout();
 }
 void ModelPage(){
  key=null;
  L(main,"模型根据截图理解你的指令。选择一种连接方式即可。",0,54,600,33,16,muted);
  for(int j=0;j<3;j++){int n=j;B(main,names[n],n*198,103,185,46,n==provider,()=>{
    if(n==provider)return;Remember();connected=false;provider=n;available=new string[0];speech=n==0?1:0;Draw();
  });}
  if(provider==1){
    L(main,"使用 ChatGPT 订阅",0,167,585,34,18,ink,true);
    L(main,"在浏览器完成授权。已授权过 Sayhand 的用户可直接同步模型。\n登录信息由 Sayhand 保存在当前 Windows 用户下。",0,207,590,60,15,muted);
    B(main,"登录 ChatGPT",0,278,180,40,true,async ()=>await Link("login"));
    B(main,"同步模型",192,278,145,40,false,async ()=>await Link("models"));
    B(main,"切换账号",349,278,130,40,false,async ()=>await Link("login --new"));
  }else{
    L(main,names[provider]+"  API Key",0,162,225,34,16,ink,true);
    var url=provider==0?"https://platform.deepseek.com/api_keys":"https://platform.openai.com/api-keys";
    B(main,provider==0?"前往 DeepSeek 登录并创建密钥 ↗":"前往 OpenAI 创建密钥 ↗",280,159,301,36,false,()=>Browse(url));
    key=Secret(keys[provider],209);key.TextChanged+=(o,e)=>{connected=false;available=new string[0];Notice("");};
    L(main,provider==0?"粘贴密钥后同步支持截图的模型。API 按用量计费。":"使用支持截图和工具调用的模型。API 与订阅分开计费。",0,246,600,32,15,muted);
    B(main,provider==0?"验证并同步模型":"验证密钥和模型",0,286,184,40,true,async ()=>await Link(""));
    L(main,"密钥仅加密保存在当前 Windows 账号下。",198,283,400,45,14,muted);
  }
  L(main,"操作模型",0,354,104,42,16,ink,true);
  models=Put(main,new ComboBox{Font=F(17),DropDownStyle=provider==2?ComboBoxStyle.DropDown:ComboBoxStyle.DropDownList},106,358,475,36);
  models.Items.AddRange(available.Length==0?new string[]{ids[provider]}:available);
  models.SelectedIndex=Math.Max(0,models.FindStringExact(ids[provider]));
  if(provider==2)models.TextChanged+=(o,e)=>connected=false;
  if(connected)Notice("已连接 · "+names[provider]);
  else if(provider==1)Notice("点「登录 ChatGPT」或「同步模型」继续。");
  else Notice("填写密钥后，点「下一步」也会自动验证。");
 }
 void Browse(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{Notice("无法打开浏览器，请手动访问 "+url,true);}}
 async Task<bool> Link(string command){
  if(busy)return false;Remember();int mode=provider;string k=keys[mode],id=ids[mode];
  if(mode!=1&&(k.Length<8||System.Text.RegularExpressions.Regex.IsMatch(k,@"\s"))){Notice("请粘贴完整的 API Key，不能含空格。",true);return false;}
  if(mode==2&&!Profile.Valid(id)){Notice("请填写有效的模型 ID。",true);return false;}
  Wait(true);connected=false;Notice(command.StartsWith("login")?"请在浏览器完成授权，登录后将自动同步模型。":"正在验证连接…");
  try{
   var items=await Task.Run(()=>{
    if(mode==0)return Profile.Sync(k);
    if(mode==2){Profile.CheckApi(k,id);return new string[]{id};}
    return Profile.Models(Profile.Call(command+" --provider openai --auth chatgpt",command.StartsWith("login")?240:25,p=>job=p));
   });
   if(IsDisposed)return false;
   if(items.Length==0)throw new InvalidOperationException("未获取到可用模型，请重试。");
   available=items;models.Items.Clear();models.Items.AddRange(items);models.SelectedIndex=Math.Max(0,models.FindStringExact(id));connected=true;
   Notice("连接成功 · "+items.Length+" 个可选模型，当前为 "+models.Text);return true;
  }catch(Exception ex){if(!IsDisposed)Notice(Profile.Error(ex),true);return false;}finally{job=null;if(!IsDisposed)Wait(false);}
 }
 void InputPage(){
  other=null;
  L(main,"轻按右 Alt 调出输入。说完按收音键提交，右键托盘可设置。",0,55,600,40,16,muted);
  string[] modes={"键盘输入","DeepSeek 语音","小米 MiMo"};
  for(int j=0;j<3;j++){int n=j;B(main,modes[n],n*198,118,185,47,n==speech,()=>{if(n==speech)return;Remember();extra="";speech=n;Draw();});}
  bool reuse=speech==1&&provider==0;
  if(speech==0){
   L(main,"不需要麦克风或语音密钥",0,201,580,43,20,ink,true);
   L(main,"按右 Alt，在输入框键入指令，按 Enter 提交。\n之后可在托盘设置中启用语音。",0,255,580,70,16,muted);
  }else if(reuse){
   L(main,"已复用上一步的 DeepSeek 密钥",0,201,590,45,20,ink,true);
   L(main,"录音会发送到 DeepSeek 进行识别，按其 API 规则计费。\n无需单独安装录音或听写软件。",0,256,580,70,16,muted);
  }else{
   L(main,modes[speech]+" API Key",0,194,360,35,16,ink,true);
   B(main,"获取密钥 ↗",437,193,143,36,false,()=>Browse(speech==1?"https://platform.deepseek.com/api_keys":"https://platform.xiaomimimo.com/"));
   other=Secret(extra,247);
   L(main,"录音会发给所选语音服务，可能产生 API 费用。",0,294,580,44,15,muted);
  }
  if(speech!=0){
   B(main,"试说一句",0,359,145,44,false,()=>TryVoice());
   L(main,"可选 · 点击后开始录音，只显示转写，不操作电脑。",158,358,446,46,14,muted);
   Notice("下一步将检查默认麦克风。若设备不可用，可选键盘输入。");
  }
 }
 Profile Draft(){return new Profile{Manual=Profile.Current.Manual,FinishKey=Profile.Current.FinishKey,Deep=provider==0,Api=provider!=1,ApiKey=provider==1?"":keys[provider],Model=ids[provider],Speech=speech,SpeechKey=speech==0||speech==1&&provider==0?"":extra,Execute=live};}
 bool Enough(){Remember();if(speech!=0&&!(speech==1&&provider==0)&&extra.Length<8){Notice("请填写语音服务密钥，或选择键盘输入。",true);return false;}return true;}
 CancellationTokenSource recording;
 async void TryVoice(){
  if(!Enough())return;var x=Draft();Wait(true);recording=new CancellationTokenSource();var ct=recording.Token;
  try{
   Notice("正在听，请说一句话。停顿后自动结束，按 Esc 取消。");
   var data=await Task.Run(()=>Mic.Capture(ct,n=>{},false));ct.ThrowIfCancellationRequested();
   Notice("正在转写…");var r=await Task.Run(()=>SpeechService.Run(x,data,ct));if(!IsDisposed)Notice("识别结果 · "+r);
  }catch(Exception ex){if(!IsDisposed)Notice(ct.IsCancellationRequested?"已取消试音":Profile.Error(ex),true);}
  finally{recording.Dispose();recording=null;if(!IsDisposed)Wait(false);}
 }
 protected override bool ProcessCmdKey(ref Message m,Keys k){if(k==Keys.Escape&&recording!=null){recording.Cancel();return true;}return base.ProcessCmdKey(ref m,k);}
 void Summary(){
  var x=Draft();
  L(main,"确认服务和权限后，即可从系统托盘唤起助手。",0,56,590,36,16,muted);
  L(main,"操作模型     "+x.Provider+"   /   "+x.Model,0,109,588,38,17,ink,true);
  L(main,"输入方式     "+x.Input+"   ·   "+mic,0,152,588,38,16,ink);
  B(main,"先演练",0,213,272,46,!live,()=>{live=false;Draw();});
  B(main,"允许操作电脑",288,213,293,46,live,()=>{live=true;Draw();});
  L(main,live?"允许移动鼠标、输入文字和打开应用。发送、删除、付款等操作会要求确认。":"演练只预览动作，不控制鼠标键盘。可在托盘设置里切换。",0,272,583,59,16,ink);
  L(main,"两种模式都会把指令和屏幕截图发送至 "+(provider==0?"DeepSeek":"OpenAI")+"。请先关闭敏感窗口。连按两次 Esc 可停止任务。",0,342,585,71,15,muted);
  Notice("下次将直接启动。右键托盘图标可重新配置。");
 }
 async void Advance(){
  if(busy)return;Remember();
  if(page==0){if(!connected&&!await Link(provider==1?"models":""))return;Remember();if(!Profile.Valid(ids[provider])){Notice("请选择可用的模型。",true);return;}}
  else if(page==1){
   if(!Enough())return;mic="无需麦克风";
   if(speech!=0){Wait(true);Notice("正在检测默认麦克风…");try{await Task.Run(()=>Mic.Capture(CancellationToken.None,n=>{},true));mic="麦克风可用";}catch{Notice("麦克风不可用。请检查录音权限或切换键盘输入。",true);return;}finally{if(!IsDisposed)Wait(false);}}
  }else{
   try{Draft().Save();DialogResult=DialogResult.OK;Close();}catch{Notice("配置保存失败，请检查本地用户目录权限。",true);}return;
  }
  if(!IsDisposed){page++;Draw();}
 }
}
