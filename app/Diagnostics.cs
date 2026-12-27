using System.ServiceProcess;
using System.ComponentModel;

static class Diagnostics {
 static readonly object gate=new();
 static readonly string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"h.ray","logs");
 static readonly string file=Path.Combine(dir,"diagnostic.log");
 public static volatile bool Enabled;
 public static void Set(bool enabled){
  Enabled=enabled;
  if(enabled){
   Write($"logging enabled; Windows={Environment.OSVersion.Version}; x64={Environment.Is64BitProcess}");
   Inspect();
  }
 }
 public static void Inspect(){
  if(!Enabled)return;
  try{
   using var svc=new ServiceController("hray");
   Write($"service hray={svc.Status}");
  }catch(Exception e){Write("query service "+Error(e));}
  foreach(var name in new[]{"xray.exe","wintun.dll"}){
   string path=Path.Combine(AppContext.BaseDirectory,name);
   Write(name+" present="+File.Exists(path));
  }
 }
 public static string Error(Exception e){
  string value="";
  for(;e!=null;e=e.InnerException){
   value+=$" {e.GetType().Name} HRESULT=0x{e.HResult:X8}";
   if(e is Win32Exception w)value+=" Win32="+w.NativeErrorCode;
   if(e is HttpRequestException h)value+=" HTTP="+h.StatusCode+" "+h.HttpRequestError;
   if(e is JsonException j)value+=$" line={j.LineNumber} byte={j.BytePositionInLine}";
  }
  return value;
 }
 // Only known diagnostic terms enter the log. Never copy raw request or config text.
 static readonly string[] terms={"failed to start","failed to load","failed to build","failed to create","failed to open","failed to set","invalid","not supported","not found","not permitted","removed","required","access is denied","access denied","отказано в доступе","cannot find","already exists","already in use","permission","timeout","timed out","bind","listen","socket","route","routing","gateway","tun","adapter","wintun","interface","wfp","filter","firewall","driver","dll","dns","ipv4","ipv6","address","network","outbound","inbound","connection refused","certificate","tls","handshake","panic","fatal"};
 public static string Classify(string text){
  var labels=terms.Where(t=>text.Contains(t,StringComparison.OrdinalIgnoreCase));
  var codes=System.Text.RegularExpressions.Regex.Matches(text,@"(?i)\b(?:0x[0-9a-f]{8}|(?:errno|win32|error code)[:= ]+\d{1,6})\b").Select(m=>m.Value);
  return string.Join(", ",labels.Concat(codes.Take(3)));
 }
 public static void Write(string message){
  if(!Enabled)return;
  lock(gate){
   try{
    Directory.CreateDirectory(dir);
    if(File.Exists(file)&&new FileInfo(file).Length>512*1024)File.Move(file,file+".1",true);
    File.AppendAllText(file,$"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz}  {message}\r\n");
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 public static void Open(){
  try{
   Directory.CreateDirectory(dir);
   Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});
  }catch{MessageBox.Show("Не удалось открыть папку "+dir);}
 }
}
