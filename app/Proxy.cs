using System;
using Microsoft.Win32;
using System.Runtime.InteropServices;
static class Proxy{
 const string Key=@"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
 [DllImport("wininet.dll")]static extern bool InternetSetOption(IntPtr h,int option,IntPtr buffer,int size);
 static void Update(){InternetSetOption(IntPtr.Zero,39,IntPtr.Zero,0);InternetSetOption(IntPtr.Zero,37,IntPtr.Zero,0);}
 public static void Set(int port){
  using(var k=Registry.CurrentUser.CreateSubKey(Key)){
   string addr="127.0.0.1:"+port;
   if(k.GetValue("hrayOwned")==null){
    k.SetValue("hrayOld",k.GetValue("ProxyServer",""));
    k.SetValue("hrayEnabled",k.GetValue("ProxyEnable",0));
   }
   k.SetValue("hrayOwned",addr);k.SetValue("ProxyServer",addr);k.SetValue("ProxyEnable",1);Update();
  }
 }
 public static void Reset(){
  using(var k=Registry.CurrentUser.CreateSubKey(Key)){
   var addr=k.GetValue("hrayOwned") as string;
   if(addr==null)return;
   if(addr==k.GetValue("ProxyServer") as string){
    k.SetValue("ProxyEnable",k.GetValue("hrayEnabled",0));
    var old=k.GetValue("hrayOld") as string;
    if(!string.IsNullOrEmpty(old))k.SetValue("ProxyServer",old);else k.DeleteValue("ProxyServer",false);
    Update();
   }
   foreach(var n in new[]{"hrayOld","hrayEnabled","hrayOwned"})k.DeleteValue(n,false);
  }
 }
}
