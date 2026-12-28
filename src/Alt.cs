using System;
using System.Runtime.InteropServices;
partial class Voice {
 delegate IntPtr AltProc(int code,IntPtr message,IntPtr data);
 [DllImport("user32.dll")]static extern IntPtr SetWindowsHookEx(int id,AltProc callback,IntPtr module,uint thread);
 [DllImport("kernel32.dll")]static extern IntPtr GetModuleHandle(string name);
 [DllImport("user32.dll")]static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
 [DllImport("user32.dll")]static extern bool UnhookWindowsHookEx(IntPtr hook);
 AltProc callback;
 IntPtr altHook;
 bool rawKeys;
 void StartKeys(){
  callback=OnAlt;
  altHook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
  rawKeys=altHook!=IntPtr.Zero;
 }
 static bool Physical(int flags){return (flags&0x12)==0;}
 int soloKey,holdKey,holdMods;
 long stopTap=-10000;
 readonly bool[] owned=new bool[256];
 int Modifiers(){
  int m=0;
  foreach(int k in new[]{160,161,162,163,164,165,91,92})
   if(GetAsyncKeyState(k)<0)m|=Shortcut.Mod(k);
  return m;
 }
 IntPtr OnAlt(int code,IntPtr message,IntPtr data){
  if(code>=0&&!closing&&Physical(Marshal.ReadInt32(data,8))){
   int key=Marshal.ReadInt32(data);
   bool down=(Marshal.ReadInt32(data,8)&128)==0;
   if(key>0&&key<256){
    if(owned[key]){
     if(!down){owned[key]=false;ReleaseHold(key);}
     return new IntPtr(1);
    }
    if(configuring||editing){soloKey=0;return CallNextHookEx(altHook,code,message,data);}
    if(!down){
     ReleaseHold(key);
     if(key==soloKey){soloKey=0;MatchKey(key);}
    }else if(Shortcut.Mod(key)!=0){
     if(soloKey!=key){
      soloKey=0;
      var p=Profile.Current;
      if((Modifiers()&~Shortcut.Mod(key))==0){
       if(p.StartKey==key&&p.TalkMode==1&&p.Speech!=0&&phase==0&&holdKey==0)MatchKey(key);
       else if(key!=holdKey)soloKey=key;
      }
     }
    }else{
     soloKey=0;
     if(holdKey!=0&&Shortcut.Mod(holdKey)!=0){
      var current=Profile.Current;
      if(key==current.CancelKey||key==current.FinishKey){
       holdKey=holdMods=0;owned[key]=true;PostKey(key==current.CancelKey?2:1);return new IntPtr(1);
      }
      holdKey=0;PostKey(2);
     }else if(MatchKey(key|(Modifiers()<<8))){
      owned[key]=true;return new IntPtr(1);
     }
    }
   }
  }
  return CallNextHookEx(altHook,code,message,data);
 }
 void ReleaseHold(int key){
  if(holdKey!=0&&(key==holdKey||(holdMods&Shortcut.Mod(key))!=0)){
   holdKey=holdMods=0;PostKey(1);
  }
 }
 bool MatchKey(int code){
  var p=Profile.Current;
  if(code==p.CancelKey&&(token!=null||confirming)){PostKey(2);return true;}
  if(code==p.StopKey&&active&&!stopping){
   long now=clock.ElapsedMilliseconds;
   if(!p.DoubleStop||now-stopTap<=500){stopTap=-10000;PostKey(3);}
   else stopTap=now;
   return true;
  }
  stopTap=-10000;
  if(code==p.CancelKey&&island!=null&&island.problem&&island.expanded){PostKey(4);return true;}
  if(recording!=null&&(code==p.FinishKey||(code==p.StartKey&&p.TalkMode==2))){PostKey(1);return true;}
  if(code==p.StartKey&&phase==0&&holdKey==0){
   if(p.TalkMode==1&&p.Speech!=0){holdKey=code&255;holdMods=code>>8;}
   PostKey(0);return true;
  }
  return false;
 }
 void PostKey(int action){
  BeginInvoke(new Action(()=>{
   if(closing||configuring||editing)return;
   if(action==0&&phase==0)Listen(false,"",true);
   else if(action==1&&recording!=null)recording.Done=true;
   else if(action==2){if(token!=null)Cancel();else if(confirming)Respond(serial,"不要");}
   else if(action==3&&active){if(token!=null)Cancel();StopOld("已手动停止");}
   else if(action==4)hide=1;
  }));
 }
}
