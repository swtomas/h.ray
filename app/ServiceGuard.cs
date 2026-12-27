using System.ServiceProcess;
using System.ComponentModel;

sealed class ServiceUnavailable(string message,Exception cause=null):Exception(message,cause);
static class ServiceGuard{
 public static async Task Ensure(CancellationToken token){
  using var service=new ServiceController("hray");
  try{
   await WaitReady(()=>{service.Refresh();return service.Status;},async ()=>{
    Diagnostics.Write("hray stopped; trying to start service");
    try{service.Start();}
    catch(InvalidOperationException ex)when(ex.InnerException is Win32Exception {NativeErrorCode:1056}){}
    catch(InvalidOperationException ex)when(ex.InnerException is Win32Exception {NativeErrorCode:5}){
     Diagnostics.Write("hray: requesting permission to start");
     using var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"sc.exe"),"start hray"){
      UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden});
     await p.WaitForExitAsync(token);
     Diagnostics.Write("SC start exit="+p.ExitCode);
     if(p.ExitCode!=0&&p.ExitCode!=1056)throw new Win32Exception(p.ExitCode);
    }
   },token);
  }catch(OperationCanceledException){throw;}
  catch(Exception e){
   Diagnostics.Write("Service recovery failed"+Diagnostics.Error(e));
   int code=(e.GetBaseException() as Win32Exception)?.NativeErrorCode??0;
   throw new ServiceUnavailable(code switch{
    1223=>"Запуск службы отменён",
    1060=>"Служба не установлена. Переустановите h.ray",
    1058=>"Служба hray отключена в Windows",
    _=>"Служба hray не запустилась. Проверьте журнал"
   },e);
  }
 }
 internal static async Task WaitReady(Func<ServiceControllerStatus> query,Func<Task> start,CancellationToken token){
  bool requested=false;
  for(int i=0;i<80;i++){
   token.ThrowIfCancellationRequested();
   var status=query();
   if(i==0)Diagnostics.Write("Service startup: "+status);
   if(status==ServiceControllerStatus.Running)return;
   if(status==ServiceControllerStatus.Stopped){
    if(requested)throw new InvalidOperationException("Service stopped after start");
    requested=true;await start();
   }
   await Task.Delay(200,token);
  }
  throw new System.TimeoutException();
 }
}
