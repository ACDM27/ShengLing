using System;
using System.IO;
using System.Text;
using System.Net;
using System.Threading;
using System.Web.Script.Serialization;
using System.Collections.Generic;
class SpeechService {
 public static string Run(Profile p,byte[] data,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  if(p.Speech==2)return Mimo.Text(data,ct,p.SpeechKey);
  if(p.Speech!=1)throw new InvalidOperationException("请先配置语音。");
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var r=(HttpWebRequest)WebRequest.Create("https://api.deepseek.com/v1/tools/asr");
  var boundary="Sayhand"+Guid.NewGuid().ToString("N");
  r.ServicePoint.Expect100Continue=false;r.AllowAutoRedirect=false;r.Method="POST";r.Timeout=25000;r.ReadWriteTimeout=25000;
  r.ContentType="multipart/form-data; boundary="+boundary;
  r.Headers["Authorization"]="Bearer "+(p.Deep?p.ApiKey:p.SpeechKey);
  byte[] start=Encoding.ASCII.GetBytes("--"+boundary+"\r\nContent-Disposition: form-data; name=\"file\"; filename=\"voice.wav\"\r\nContent-Type: audio/wav\r\n\r\n");
  byte[] end=Encoding.ASCII.GetBytes("\r\n--"+boundary+"--\r\n");
  r.ContentLength=start.Length+data.Length+end.Length;
  using(ct.Register(r.Abort)){
   using(var s=r.GetRequestStream()){s.Write(start,0,start.Length);s.Write(data,0,data.Length);s.Write(end,0,end.Length);}
   using(var res=r.GetResponse())using(var sr=new StreamReader(res.GetResponseStream())){
    var m=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(sr.ReadToEnd());
    if(!m.ContainsKey("text"))throw new InvalidOperationException("语音服务没有返回文字。");
    return Convert.ToString(m["text"]).Trim();
   }
  }
 }
}
