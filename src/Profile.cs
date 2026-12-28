using System;
using System.IO;
using System.Text;
using System.Net;
using System.Diagnostics;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Collections.Generic;

public class Profile {
 public bool Api=true,Deep=true,Execute;
 public string Model="deepseek-flash",ApiKey="",SpeechKey="";
 public int Speech=1, StartKey=165, FinishKey=32, CancelKey=27, StopKey=27, TalkMode=0; public bool AutoDock=true,DoubleStop=true; public bool Manual;
 public string Provider{get{return Deep?"DeepSeek":Api?"OpenAI API":"ChatGPT";}}
 public string Input{get{return Speech==1?"DeepSeek ASR":Speech==2?"小米 MiMo":"键盘输入";}}
 public static Profile Current=new Profile();
 public static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SayhandVoice","Desktop");
 public static string Engine=Path.Combine(Application.StartupPath,"engine");
 public static string Settings{get{return Path.Combine(Home,"settings.toml");}}
 public static string Data{get{return Path.Combine(Home,"profile.bin");}}
 public static bool Valid(string s){return s!=null&&Regex.IsMatch(s,@"^[a-zA-Z0-9][a-zA-Z0-9._:-]{1,110}$");}
 public static void Load(){
  try{
   var bytes=ProtectedData.Unprotect(File.ReadAllBytes(Data),null,DataProtectionScope.CurrentUser);
   var x=new JavaScriptSerializer().Deserialize<Profile>(Encoding.UTF8.GetString(bytes));
   if(x!=null&&Valid(x.Model)&&x.Speech>=0&&x.Speech<=2)Current=x;
  }catch{}
 }
 public void Save(){
  var b=ProtectedData.Protect(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(this)),null,DataProtectionScope.CurrentUser);
  var tmp=Data+".new";File.WriteAllBytes(tmp,b);
  if(File.Exists(Data))File.Replace(tmp,Data,null);else File.Move(tmp,Data);
  Current=this;Prepare();
 }
 public static void Prepare(){
  Directory.CreateDirectory(Home);
  var template=File.ReadAllText(Path.Combine(Engine,"settings.toml"));
  if(Current.Deep)template=template.Replace("provider = \"openai\"","provider = \"deepseek\"").Replace("model = \"deepseek-flash\"","model = \""+Current.Model+"\"").Replace("key_env = \"DEEPSEEK_API_KEY\"","key_env = \"SAYHAND_VOICE_MODEL_KEY\"");
  else template=template.Replace("auth = \"chatgpt\"","auth = \""+(Current.Api?"api_key":"chatgpt")+"\"").Replace("model = \"gpt-6.1-terra\"","model = \""+Current.Model+"\"");
  File.WriteAllText(Settings,template);
  foreach(string f in Directory.GetFiles(Path.Combine(Engine,"prompts"),"*",SearchOption.AllDirectories)){
   string dest=Path.Combine(Home,f.Substring(Engine.Length+1));Directory.CreateDirectory(Path.GetDirectoryName(dest));File.Copy(f,dest,true);
  }
 }
 public static ProcessStartInfo Start(string command){
  var p=new ProcessStartInfo(Path.Combine(Engine,"sayhand.exe"),command+" --config \""+Settings+"\""){WorkingDirectory=Home,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  p.EnvironmentVariables.Remove("OPENAI_API_KEY");p.EnvironmentVariables.Remove("DEEPSEEK_API_KEY");p.EnvironmentVariables.Remove("SAYHAND_VOICE_MODEL_KEY");
  if(Current.Api&&command.StartsWith("run"))p.EnvironmentVariables["SAYHAND_VOICE_MODEL_KEY"]=Current.ApiKey;
  return p;
 }
 public static string Call(string cmd,int seconds,Action<Process> track=null){
  using(var p=Process.Start(Start(cmd))){
   if(track!=null)track(p);
   var output=p.StandardOutput.ReadToEndAsync();var err=p.StandardError.ReadToEndAsync();
   if(!p.WaitForExit(seconds*1000)){try{p.Kill();}catch{}throw new TimeoutException();}
   if(p.ExitCode!=0){var e=err.Result;throw new InvalidOperationException(e.Contains("未登录")?"请先登录 ChatGPT，在浏览器中完成授权。":e.Contains("未授权")?"登录时请允许 Sayhand 使用订阅额度。":e.Contains("另一个账号")?"请用「切换账号」更换登录。":"连接未完成，请检查网络或重新登录。");}
   return output.Result;
  }
 }
 public static bool Signed(){try{return Regex.IsMatch(Call("check --provider openai --auth chatgpt",10),@"模型：[^\r\n]*，已登录");}catch{return false;}}
 public static string[] Vision(string json){
  var list=new List<string>();
  foreach(Dictionary<string,object> entry in (System.Collections.IEnumerable)new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json)["data"]){
   var id=entry["id"] as string;if(!Valid(id))continue;
   bool ok=id=="deepseek-flash";
   if(entry.ContainsKey("input_modalities")){ok=false;foreach(string s in (System.Collections.IEnumerable)entry["input_modalities"])if(s=="image")ok=true;}
   if(ok&&!list.Contains(id))list.Add(id);
  }
  if(list.Count==0)throw new InvalidOperationException("未找到支持截图的模型，请核对账号权限。");
  return list.ToArray();
 }
 public static string[] Sync(string key){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var r=(HttpWebRequest)WebRequest.Create("https://api.deepseek.com/models");
  r.AllowAutoRedirect=false;r.Timeout=15000;r.ReadWriteTimeout=15000;r.Headers["Authorization"]="Bearer "+key;
  using(var res=(HttpWebResponse)r.GetResponse())using(var sr=new StreamReader(res.GetResponseStream()))return Vision(sr.ReadToEnd());
 }
 public static string[] Models(string txt){
  var a=new List<string>();foreach(string line in txt.Split('\n')){
   var m=Regex.Match(line,@"^\s*\*?\s*([a-zA-Z0-9][a-zA-Z0-9_.:-]+)\s+.+");if(m.Success&&!a.Contains(m.Groups[1].Value))a.Add(m.Groups[1].Value);
  }return a.ToArray();
 }
 public static void CheckApi(string key,string model){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var r=(HttpWebRequest)WebRequest.Create("https://api.openai.com/v1/models/"+Uri.EscapeDataString(model));
  r.AllowAutoRedirect=false;r.Timeout=12000;r.ReadWriteTimeout=12000;r.Headers["Authorization"]="Bearer "+key;
  using(var response=(HttpWebResponse)r.GetResponse())if(response.StatusCode!=HttpStatusCode.OK)throw new InvalidOperationException("模型不可用。");
 }
 public static string Error(Exception e){
  var web=e as WebException;
  if(web!=null){var res=web.Response as HttpWebResponse;if(res!=null){int n=(int)res.StatusCode;res.Dispose();return n==401?"密钥无效，请重新填写。":n==403?"当前账号无权使用此服务。":n==404?"模型不可用，请检查名称和权限。":n==429?"请求受限，请检查额度或稍后再试。":"请求失败，HTTP "+n;}return "无法连接服务，请检查网络。";}
  if(e is TimeoutException)return "等待超时，请重新连接。";
  if(e is InvalidOperationException&&e.Message.Length<65)return e.Message;
  return "检测未通过，请检查配置和网络后重试。";
 }
}
