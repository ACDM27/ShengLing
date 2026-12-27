using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Text.RegularExpressions;

partial class Voice {
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 FinishSignal recording;
 int keyId=100;
 string logPath;
 long offset,nextRead;
 void ReadErrors(){
  if(!active||phase!=0||configuring||stopping||failed||clock.ElapsedMilliseconds<nextRead)return;
  nextRead=clock.ElapsedMilliseconds+700;
  try{
   if(logPath==null){
    var files=System.IO.Directory.GetFiles(System.IO.Path.Combine(Profile.Home,"logs"),"run-*-"+child.Id+".jsonl");
    foreach(string path in files)
     if(System.IO.File.GetLastWriteTime(path)>=child.StartTime.AddSeconds(-1)&&(logPath==null||System.IO.File.GetLastWriteTime(path)>System.IO.File.GetLastWriteTime(logPath)))logPath=path;
    if(logPath==null)return;
   }
   using(var f=new System.IO.FileStream(logPath,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.ReadWrite|System.IO.FileShare.Delete)){
    if(offset>f.Length)offset=0;
    if(offset==f.Length)return;
    f.Position=Math.Max(offset,f.Length-131072);
    var bytes=new byte[(int)(f.Length-f.Position)];
    int n=f.Read(bytes,0,bytes.Length),start=0;
    for(int i=0;i<n;i++){
     if(bytes[i]!=10)continue;
     string line=System.Text.Encoding.UTF8.GetString(bytes,start,i-start);
     start=i+1;offset=f.Position-n+start;
     if(!line.Contains("ask_failed"))continue;
     var row=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(line);
     if(row==null||Convert.ToString(row["ev"])!="ask_failed")continue;
     string error=Convert.ToString(row["error"]);
     if(error.Contains("deadline has elapsed"))error="模型请求超时，未在规定时间内收到响应。请检查网络或稍后重试。";
     if(error.Length>0&&!issue.Contains(error))Problem("模型请求",error);
    }
   }
  }catch(System.IO.IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(InvalidOperationException){}catch(System.Collections.Generic.KeyNotFoundException){}catch(InvalidCastException){}catch(FormatException){}
 }
 string transcript="",issue="";
 string KeyName(){return Profile.Current.FinishKey==119?"F8":Profile.Current.FinishKey==13?"回车":"空格";}
 FinishSignal ArmKey(){
  keyId=100+(keyId%30000)+1;
  if(!RegisterHotKey(Handle,keyId,0x4000,(uint)Profile.Current.FinishKey))
   throw new InvalidOperationException(KeyName()+" 注册失败，可能已被占用，请右键托盘更换收音键");
  return recording=new FinishSignal{Manual=Profile.Current.Manual};
 }
 void ReleaseKey(FinishSignal signal=null){
  if(recording==null||(signal!=null&&recording!=signal))return;
  UnregisterHotKey(Handle,keyId);recording=null;
 }
 protected override void WndProc(ref Message m){

  if(m.Msg==0x312 && m.WParam.ToInt32()==keyId && recording!=null){
   recording.Done=true;return;
  }
  base.WndProc(ref m);
 }
 static string Wrap(string text,Font font,int width){
  return Regex.Replace(text,@"[!-~]{20,}",match=>{
   var result=new System.Text.StringBuilder();
   string line="";
   foreach(char c in match.Value){
    if(TextRenderer.MeasureText(line+c,font).Width>width-24){
     result.AppendLine(line);line="";
    }
    line+=c;
   }
   return result.Append(line).ToString();
  });
 }
 static int Measure(string text,Font font,int width){
  return TextRenderer.MeasureText(text,font,new Size(width-10,Int32.MaxValue),
    TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl).Height+font.Height;
 }
 static bool IsProblem(string s){
  return Regex.IsMatch(s,@"失败|错误|无法|未能|没能|未执行|未完成|未找到|找不到|没有找到|拒绝|无权限|没有权限|超时|已暂停|未授权|不可用|未登录|额度不足|余额不足|不支持|未成功|不能操作|^Error:|^✗|^×|^❌|\b(failed|timeout|unauthorized|forbidden)\b",RegexOptions.IgnoreCase);
 }
 void Problem(string stage,string raw){
  string msg=raw??"";
  foreach(string secret in new[]{Profile.Current.ApiKey,Profile.Current.SpeechKey})
   if(!String.IsNullOrEmpty(secret))msg=msg.Replace(secret,"***");
  msg=Regex.Replace(msg,@"(?i)(Bearer\s+|sk-)[\w.\-]+","***");
  if(msg!=issue && issue!="" && (stage=="执行"||stage=="模型请求") && !issue.Contains(msg))msg=issue+Environment.NewLine+msg;
  issue=msg.Length>4096?msg.Substring(0,2000)+" … "+msg.Substring(msg.Length-2000):msg;
  Panel(stage+"异常   ·   Esc 隐藏   /   右键托盘查看详情","【原因】"+issue,18000);
 }
 void AddSpeechMenu(ContextMenuStrip menu){
  var keys=new ToolStripMenuItem("说完提交键");
  foreach(int value in new[]{32,119,13}){
   int k=value;
   var option=new ToolStripMenuItem(k==32?"空格":k==119?"F8":"回车");
   option.Click+=(o,e)=>Change(k,Profile.Current.Manual);
   keys.DropDownOpening+=(o,e)=>option.Checked=Profile.Current.FinishKey==k;
   keys.DropDownItems.Add(option);
  }
  menu.Items.Add(keys);
  var manual=new ToolStripMenuItem("仅手动收音（停顿不提交）");
  menu.Opening+=(o,e)=>{manual.Checked=Profile.Current.Manual;manual.Enabled=keys.Enabled=token==null&&!configuring;};
  manual.Click+=(o,e)=>Change(Profile.Current.FinishKey,!Profile.Current.Manual);
  menu.Items.Add(manual);
  menu.Items.Add("查看最近指令与异常详情",null,(o,e)=>{
   var f=new Form{Text="声令桌面 · 最近一次指令",StartPosition=FormStartPosition.CenterScreen,Size=new Size(740,470),TopMost=true};
   var box=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Font=new Font("Microsoft YaHei UI",12),Text="【识别原文 / 输入】\r\n"+(transcript==""?"暂无":transcript)+"\r\n\r\n【异常信息】\r\n"+(issue==""?"暂无":issue)};
   f.Controls.Add(box);SetWindowDisplayAffinity(f.Handle,17);f.Show();box.Select(0,0);
  });
 }
 void Change(int key,bool manual){
  if(token!=null||configuring)return;
  var p=Profile.Current;int old=p.FinishKey;bool mode=p.Manual;
  try{p.FinishKey=key;p.Manual=manual;p.Save();Panel("收音设置已保存",KeyName()+" 提交 · "+(manual?"仅手动收音":"停顿也会自动提交"),3500);}
  catch{p.FinishKey=old;p.Manual=mode;Problem("设置","无法保存，请检查本地配置目录写入权限");}
 }
}
