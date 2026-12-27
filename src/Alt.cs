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
 IntPtr OnAlt(int code,IntPtr message,IntPtr data){
  if(code>=0&&!closing&&Physical(Marshal.ReadInt32(data,8))){
   int key=Marshal.ReadInt32(data);
   bool down=(Marshal.ReadInt32(data,8)&128)==0;
   if(key==165 || (key==18&&(Marshal.ReadInt32(data,8)&1)!=0))AltState(down);
   else if(pressed&&down&&(key<166||key>183))combo=true;
  }
  return CallNextHookEx(altHook,code,message,data);
 }
 static bool Physical(int flags){return (flags&0x12)==0;}
 void AltState(bool down){
  if(down){
   if(pressed)return;
   pressed=true;combo=configuring;
   foreach(int k in new[]{16,91,92,163,164}){

    if(GetAsyncKeyState(k)<0)combo=true;
   }
   return;
  }
  if(!pressed)return;
  pressed=false;
  long now=clock.ElapsedMilliseconds;
  if(combo||closing||configuring||now-last<220||phase!=0)return;
  last=now;
  BeginInvoke(new Action(()=>{if(!closing&&!configuring&&phase==0)Listen();}));
 }
}
