using System.IO.Pipes;
static class Proxy{
 const string Key=@"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
 [DllImport("wininet.dll")]static extern bool InternetSetOption(IntPtr h,int option,IntPtr buffer,int size);
 static void Update(){InternetSetOption(0,39,0,0);InternetSetOption(0,37,0,0);}
 public static void Set(int port){
  using var k=Registry.CurrentUser.CreateSubKey(Key);
  string addr="127.0.0.1:"+port;
  if(k.GetValue("hrayOwned")==null){
   k.SetValue("hrayOld",k.GetValue("ProxyServer",""));
   k.SetValue("hrayEnabled",k.GetValue("ProxyEnable",0));
  }
  k.SetValue("hrayOwned",addr);k.SetValue("ProxyServer",addr);k.SetValue("ProxyEnable",1);Update();
 }
 public static void Reset(){
  using var k=Registry.CurrentUser.CreateSubKey(Key);
  if(k.GetValue("hrayOwned") is not string addr)return;
  if(addr==k.GetValue("ProxyServer") as string){
   k.SetValue("ProxyEnable",k.GetValue("hrayEnabled",0));
   if(k.GetValue("hrayOld") is string old&&old!="")k.SetValue("ProxyServer",old);else k.DeleteValue("ProxyServer",false);
   Update();
  }
  foreach(var n in new[]{"hrayOld","hrayEnabled","hrayOwned"})k.DeleteValue(n,false);
 }
}
class Link{
 public Process Child;
 NamedPipeClientStream pipe;
 Task closed;
 static async Task WatchPipe(NamedPipeClientStream connection){
  try{
   using var reader=new StreamReader(connection,Encoding.UTF8,false,1024,true);
   var detail=await reader.ReadLineAsync();
   if(detail!=null)Diagnostics.Write("TUN service closed: "+detail);
  }catch(Exception e){if(connection.IsConnected)Diagnostics.Write("TUN channel"+Diagnostics.Error(e));}
 }
 public string Nic;
 int port;
 readonly Dictionary<string,string> addresses=new(StringComparer.OrdinalIgnoreCase);
 CancellationTokenSource attempt;
 internal static async Task PrepareEndpoints(J config,Dictionary<string,string> cache,Func<string,Task<IPAddress[]>> resolve){
  int pinned=0;
  foreach(var outbound in config["outbounds"].AsArray()){
   if(outbound["protocol"]?.ToString() is not ("vless" or "vmess" or "hysteria" or "trojan" or "shadowsocks" or "socks" or "http"))continue;
   if(outbound["settings"] is not J settings || settings["address"] is not JsonValue address)continue;
   var host=address.ToString();
   if(Uri.CheckHostName(host)!=UriHostNameType.Dns)continue;
   var stream=outbound["streamSettings"] as J;
   if(stream?["sockopt"]?["dialerProxy"]!=null||outbound["proxySettings"]!=null)continue;
   if(!cache.TryGetValue(host,out var ip)){
    var results=await resolve(host);
    var best=results.FirstOrDefault(x=>x.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork)??results.FirstOrDefault();
    if(best==null)throw new Exception("DNS не вернул адрес сервера");
    cache[host]=ip=best.ToString();
   }
   if(stream?["security"]?.ToString() is "tls" or "reality"){
    string key=stream["security"]+"Settings";
    stream[key]??=new J();
    if(string.IsNullOrEmpty(stream[key]["serverName"]?.ToString()))stream[key]["serverName"]=host;
   }
   settings["address"]=ip;pinned++;
  }
  Diagnostics.Write($"TUN bootstrap: endpoints resolved={pinned}");
 }
 static async Task<IPAddress[]> Lookup(string host){
  using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(6));
  try{return await Dns.GetHostAddressesAsync(host,timeout.Token);}
  catch(Exception e){Diagnostics.Write("Endpoint DNS failed"+Diagnostics.Error(e));throw new Exception("Не удалось определить адрес сервера до запуска TUN",e);}
 }
 public bool CanKeep=>pipe!=null&&closed?.IsCompleted==false;
 public bool Broken=>Child==null||Child.HasExited||closed?.IsCompleted==true;
 public void Close(bool keep=false){
  attempt?.Cancel();attempt?.Dispose();attempt=null;
  Diagnostics.Write($"Stopping connection; keep adapter={keep}");
  if(!keep){addresses.Clear();Proxy.Reset();pipe?.Dispose();pipe=null;closed=null;Nic=null;}
  Core.Stop(Child);Child=null;
 }
 public async Task Start(State s,Server server){
  Diagnostics.Write($"Start mode={s.Mode} (0=TUN, 1=proxy, 2=both); kill={s.Kill}");
  attempt=new CancellationTokenSource();var token=attempt.Token;
  if(s.Mode!=1&&pipe==null)await ServiceGuard.Ensure(token);
  token.ThrowIfCancellationRequested();
  if(pipe==null){
   port=Random.Shared.Next(20000,39000);
   Diagnostics.Write("Selecting outbound adapter");
   Nic=s.Mode==1?null:Core.Adapter();
  }
  Diagnostics.Write("Building config");
  var (config,tunnel)=Core.Build(s,server,port,Nic);
  if(Nic!=null){
   Diagnostics.Write("TUN bootstrap: resolving endpoint hostnames");
   await PrepareEndpoints(config,addresses,Lookup);
   token.ThrowIfCancellationRequested();
  }
  Diagnostics.Write("Starting local Xray");
  Child=Core.Run(config,report:Diagnostics.Write);
  await Core.Ready(Child,port-2);
  Diagnostics.Write("Local Xray ready");
  if(Nic!=null&&pipe==null){
   Diagnostics.Write("Pre-TUN: checking HTTP 204 over bound outbound");
   await Check(port-2);token.ThrowIfCancellationRequested();
   Diagnostics.Write("Pre-TUN: HTTP 204 OK");
   var opened=await Core.Open(tunnel);
   if(token.IsCancellationRequested){opened.Dispose();token.ThrowIfCancellationRequested();}
   pipe=opened;closed=WatchPipe(pipe);
  }
  Diagnostics.Write(Nic==null?"Checking HTTP 204":"Post-TUN: checking HTTP 204");
  server.Ping=(await Check(port-2,s.KeepAlive))+" мс";token.ThrowIfCancellationRequested();Diagnostics.Write("HTTP 204 OK");
  if(s.Mode!=0){Diagnostics.Write("Applying Windows proxy");Proxy.Set(port-1);}
 }
 static HttpClient Via(int p)=>new(new HttpClientHandler{Proxy=new WebProxy("http://127.0.0.1:"+p),AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(9)};
 static async Task<long> Check(int p,bool warm=false){
  using var client=Via(p);
  return await Measure(client,warm);
 }
 internal static async Task<long> Measure(HttpClient client,bool warm){
  async Task Request(){
  using var r=await client.GetAsync("https://www.gstatic.com/generate_204");
  if(r.StatusCode!=HttpStatusCode.NoContent)throw new HttpRequestException("Нет ответа HTTP 204",null,r.StatusCode);
  }
  if(warm)await Request();
  var sw=Stopwatch.StartNew();
  await Request();
  return sw.ElapsedMilliseconds;
 }
 public async Task<bool> Healthy(){if(Broken){Diagnostics.Write("Link lost; pipe closed="+closed?.IsCompleted+"; client exit="+(Child?.HasExited==true?Child.ExitCode:null));return false;}try{await Check(port-2);return true;}catch(Exception e){Diagnostics.Write("Health check"+Diagnostics.Error(e));return false;}}
 internal static (double Lon,double Lat,string Code)? ParseGeo(string json){
  var g=JsonNode.Parse(json);
  if(g is not J||g["success"]?.ToString()=="false")return null;
  var pair=g["loc"]?.ToString().Split(',');
  bool Number(string value,out double n)=>double.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n);
  if(!Number(pair?.ElementAtOrDefault(0)??g["latitude"]?.ToString(),out var lat)||lat is not (>=-90 and <=90)||
     !Number(pair?.ElementAtOrDefault(1)??g["longitude"]?.ToString(),out var lon)||lon is not (>=-180 and <=180))return null;
  return (lon,lat,(g["country_code"]??g["country"])?.ToString());
 }
 static async Task<(double Lon,double Lat,string Code)?> Lookup(HttpClient client){
  client.MaxResponseContentBufferSize=65536;
  foreach(var url in new[]{"https://ipwho.is/","https://ipinfo.io/json"}){
   try{
    using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(3));
    if(ParseGeo(await client.GetStringAsync(url,timeout.Token)) is {} point)return point;
   }catch(Exception e){Diagnostics.Write("Geo lookup"+Diagnostics.Error(e));}
  }
  return null;
 }
 public static async Task<(double Lon,double Lat)?> LocateOrigin(){
  using var client=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false});
  return await Lookup(client) is {} p?(p.Lon,p.Lat):null;
 }
 public async Task<(double Lon,double Lat,string Code)?> Geo(){
  using var client=Via(port-2);
  return await Lookup(client);
 }
 readonly HashSet<int> ports=new();
 public async Task Ping(State s,Server server){
  Process p=null;
  int n;
  do{n=40002+3*Random.Shared.Next(2600);}while(!ports.Add(n));
  try{
   p=Core.Run(Core.Build(s,server,n,Nic,true).Item1);
   await Core.Ready(p,n-2);server.Ping=(await Check(n-2,s.KeepAlive))+" мс";
  }catch{server.Ping="Недоступен";}finally{ports.Remove(n);Core.Stop(p);}
 }
}
