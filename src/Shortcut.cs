using System;
using System.Windows.Input;
using System.Runtime.InteropServices;
using WinKey=System.Windows.Forms.Keys;

static class Shortcut {
 public static readonly string[] Labels={"开始输入","结束并提交","取消输入","停止任务"};
 public static readonly int[] Defaults={165,32,27,27};
 // The low byte is the Windows virtual key, the high byte holds MOD_* flags.
 public static int Mod(int v){
  if(v==164||v==165||v==18)return 1;
  if(v==162||v==163||v==17)return 2;
  if(v==160||v==161||v==16)return 4;
  if(v==91||v==92)return 8;
  return 0;
 }
 public static int KeyOf(KeyEventArgs e){return KeyInterop.VirtualKeyFromKey(e.Key==Key.System?e.SystemKey:e.Key==Key.ImeProcessed?e.ImeProcessedKey:e.Key);}
 public static int FromWpf(int key){return Mod(key)!=0?key:key|((int)Keyboard.Modifiers<<8);}
 public static string Name(int code){
  int v=code&255,m=code>>8;
  string key;
  switch(v){
   case 165:key="右 Alt";break;case 164:key="左 Alt";break;
   case 162:key="左 Ctrl";break;case 163:key="右 Ctrl";break;
   case 160:key="左 Shift";break;case 161:key="右 Shift";break;
   case 27:key="Esc";break;case 13:key="回车";break;case 32:key="空格";break;
   case 8:key="退格";break;
   default:key=v>=48&&v<=57?((char)v).ToString():((WinKey)v).ToString();break;
  }
  return ((m&2)!=0?"Ctrl + ":"")+((m&1)!=0?"Alt + ":"")+((m&4)!=0?"Shift + ":"")+((m&8)!=0?"Win + ":"")+key;
 }
 public static int[] Bindings(Profile p){return new[]{p.StartKey,p.FinishKey,p.CancelKey,p.StopKey};}
 public static string Start{get{return Name(Profile.Current.StartKey);}}
 public static string Cancel{get{return Name(Profile.Current.CancelKey);}}
 public static string Stop{get{return Name(Profile.Current.StopKey)+(Profile.Current.DoubleStop?" × 2":"");}}
 public static string Submit{get{var p=Profile.Current;return p.TalkMode==1?"松开 "+Start:p.TalkMode==2?"再按 "+Start:Name(p.FinishKey);}}
 public static string Validate(int[] codes,bool twice){
  for(int i=0;i<4;i++){
   int v=codes[i]&255,m=codes[i]>>8;
   if(v<8||v>254||v==91||v==92||m<0||m>15||(Mod(v)!=0&&m!=0)||v==229||v==231||v==144||v==20||v==145)
    return "请选择普通按键或带修饰键的组合。";
   if(v==123||(m==1&&(v==9||v==115||v==27||v==32))||(m==3&&(v==46||v==9))||(m==2&&v==27)||(m==6&&v==27)||(m==7&&(v==120||v==13))||((m&8)!=0&&("LDERIXVSAGU".Contains(((char)v).ToString())||v==9||v==32)))
    return Name(codes[i])+" 是系统或引擎保留键，请更换。";
   for(int j=0;j<i;j++)if(codes[i]==codes[j]&&!(i==3&&j==2&&twice))
    return Labels[j]+" 与 "+Labels[i]+" 重复，请更换。";
  }
  return null;
 }
 [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr h,int id,uint flags,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 public static string Probe(int code){
  int v=code&255;
  if(Mod(v)!=0)return null;
  const int id=0x4a31;
  if(!RegisterHotKey(IntPtr.Zero,id,(uint)(code>>8)|0x4000,(uint)v))return Name(code)+" 已被占用或无法注册，请更换。";
  UnregisterHotKey(IntPtr.Zero,id);return null;
 }
}
