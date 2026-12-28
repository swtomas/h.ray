using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
class Proxy {
 public static int Count;
 public static void Reset(){Count++;}
}
class ShutdownTest {
 public static int Main(string[] args){
  if(args.Length>0){
   using(var signal=args[0]=="legacy"?null:new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\h.ray-exit-"+Process.GetCurrentProcess().Id)){
    Console.WriteLine("ready");
    if(signal==null){Thread.Sleep(20000);return 1;}
    return signal.WaitOne(20000)?42:1;
   }
  }
  var exe=Path.GetFullPath(@"tests\output\h.ray.exe");
  foreach(string mode in new[]{"normal","legacy"}){
   using(var proc=Process.Start(new ProcessStartInfo(exe,mode){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})){
    if(proc.StandardOutput.ReadLine()!="ready")throw new Exception();
    Setup.CloseClients(exe+".different");
    if(proc.HasExited)throw new Exception("Path guard");
    Setup.CloseClients(exe);
    if(!proc.WaitForExit(1000)|| (mode=="normal"?(proc.ExitCode!=42||Proxy.Count!=0):Proxy.Count!=1))throw new Exception(mode);
    Console.WriteLine(mode+" OK");
   }
  }
  return 0;
 }
}
