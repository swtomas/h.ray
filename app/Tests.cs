class Tests{
 public static void Profiles(){
  var profiles=Feed.Parse(Console.In.ReadToEnd());
  var state=new State();var link=new Link();
  foreach(var server in profiles){
   using var test=Core.Run(Core.Build(state,server,33400,null).Item1,true);
   test.WaitForExit();
   if(test.ExitCode!=0){Console.WriteLine("Config rejected");continue;}
   link.Ping(state,server).GetAwaiter().GetResult();
   Console.WriteLine($"OK {server.Ping} · description={server.Config["meta"]?["serverDescription"]!=null && server.Info==server.Config["meta"]["serverDescription"].ToString()}");
  }
 }
 sealed class Probe:HttpMessageHandler{
  public int Count;
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
   Count++;return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
  }
 }
 public static void Offline(){
  var memory=new State{Feeds=[new Feed(),new Feed()],S=2};
  if(memory.PingOnOpen)throw new Exception("Ping default");
  memory.ChooseFeed(1);memory.S=3;memory.ChooseFeed(0);
  if(memory.S!=2)throw new Exception("First feed");
  memory.ChooseFeed(1);if(memory.S!=3)throw new Exception("Second feed");
  foreach(bool warm in new[]{true,false}){
   var handler=new Probe();using var client=new HttpClient(handler);
   Link.Measure(client,warm).GetAwaiter().GetResult();
   if(handler.Count!=(warm?2:1))throw new Exception("Ping warmup");
  }
  int calls=0;
  var states=new Queue<System.ServiceProcess.ServiceControllerStatus>([System.ServiceProcess.ServiceControllerStatus.Stopped,System.ServiceProcess.ServiceControllerStatus.StartPending,System.ServiceProcess.ServiceControllerStatus.Running]);
  ServiceGuard.WaitReady(states.Dequeue,()=>{calls++;return Task.CompletedTask;},CancellationToken.None).GetAwaiter().GetResult();
  ServiceGuard.WaitReady(()=>System.ServiceProcess.ServiceControllerStatus.Running,()=>throw new Exception("Duplicate start"),CancellationToken.None).GetAwaiter().GetResult();
  if(calls!=1)throw new Exception("Recovery");
 
  var server=Feed.Parse("""[{"outbounds":[{"protocol":"vless","settings":{"address":"node.example"},"streamSettings":{"security":"tls","tlsSettings":{"serverName":"sni.example"}}},{"protocol":"hysteria","settings":{"address":"node.example"},"streamSettings":{"security":"tls"}}]}]""").Single();
  var state=new State{Rules="""[{"domain":["example.org"],"outboundTag":"hr-main"}]"""};
  var (main,tunnel)=Core.Build(state,server,33400,"Ethernet");
  foreach(bool only in new[]{true,false}){
   var filterState=new State{Mode=2,Apps="chrome.exe, Discord, chrome",OnlyApps=only};
   var (local,request)=Core.Build(filterState,Feed.Parse("""[{"outbounds":[{"protocol":"socks","tag":"proxy","settings":{"address":"127.0.0.1","port":8888}}]}]""").Single(),33400,"Ethernet");
   var adapter=Core.Tun(request);
   if(adapter["routing"]["rules"][0]["process"].AsArray().Count!=2||
      adapter["routing"]["rules"][0]["outboundTag"].ToString()!=(only?"s0":"bypass")||
      local["routing"]["rules"][1]["process"][0].ToString()!="chrome")throw new Exception("Process policy");
   foreach(var cfg in new[]{local,adapter}){
    using var test=Core.Run(cfg,true);test.WaitForExit();if(test.ExitCode!=0)throw new Exception("Process config");
   }
  }
  int count=0;
  Link.PrepareEndpoints(main,new(),host=>{count++;return Task.FromResult(new[]{IPAddress.Parse("192.0.2.1")});}).GetAwaiter().GetResult();
  var outs=main["outbounds"];
  if(count!=1||outs[0]["settings"]["address"].ToString()!="192.0.2.1"||outs[0]["streamSettings"]["tlsSettings"]["serverName"].ToString()!="sni.example"||outs[1]["streamSettings"]["tlsSettings"]["serverName"].ToString()!="node.example"||server.Config["outbounds"][0]["settings"]["address"].ToString()!="node.example")throw new Exception("Bootstrap");
  if(Core.Tun(tunnel)["outbounds"].AsArray().Count!=1||main["routing"]["rules"].AsArray().Count!=2)throw new Exception("Routing");
 }
 public static void Run(){
  Offline();
  if(MainWindow.Duration(TimeSpan.FromSeconds(3599))!="59:59"||MainWindow.Duration(TimeSpan.FromSeconds(3600))!="01:00:00")throw new Exception("Timer");
  var described=Feed.Parse("""[{"remarks":"RU","meta":{"serverDescription":"YouTube без рекламы"},"outbounds":[{"protocol":"vless"}]}]""").Single();
  if(described.Info!="YouTube без рекламы")throw new Exception("Server description");
  using(var globe=new Globe{Size=new Size(400,400)})
  using(var bitmap=new Bitmap(400,400)){globe.DrawToBitmap(bitmap,globe.ClientRectangle);}
  var legacy=Feed.Parse("""[{"remarks":"Legacy","outbounds":[{"protocol":"vless","streamSettings":{"security":"tls","tlsSettings":{"serverName":"example.org"}},"settings":{"vnext":[{"address":"example.org","port":443,"users":[{"id":"d342223c-110b-4d5b-ab29-b7cf5085d971","encryption":"none"}]}]}}]}]""").Single();
  using(var check=Core.Run(Core.Build(new State(),legacy,33400,null).Item1,true)){check.WaitForExit();if(check.ExitCode!=0)throw new Exception("Legacy VLESS");}
  var server=Feed.Parse("""[{"remarks":"🇩🇪 Test","description":"Example","outbounds":[{"protocol":"freedom","tag":"proxy"}]}]""").Single();
  if(server.Info!="Example"||Flags.Split(server.Name).Item2!="Test")throw new Exception("Feed");
  var info=Feed.Parse("""[{"remarks":"A","description":"  ","outbounds":[{"protocol":"vless","streamSettings":{"network":"xhttp","security":"tls"}}]},{"remarks":"B","metadata":{"description":"Example"},"outbounds":[{"protocol":"freedom"}]}]""");
  if(info[0].Info!="vless · xhttp · tls"||info[1].Info!="Example")throw new Exception("Card details");
  var state=new State{Rules="""[{"domain":["example.org"],"outboundTag":"proxy"}]"""};
  var (main,tun)=Core.Build(state,server,33400,"Ethernet");
  foreach(var config in new[]{main,Core.Tun(tun),Core.Tun(tun with{Kill=true})}){
   using var test=Core.Run(config,true);test.WaitForExit();if(test.ExitCode!=0)throw new Exception(config.ToJsonString());
  }
  var p=Core.Run(Core.Build(state,server,33400,null).Item1);
  try{
   Task.Run(()=>Core.Ready(p,33398)).WaitAsync(TimeSpan.FromSeconds(12)).GetAwaiter().GetResult();
   var local=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);local.Start();
   var accept=local.AcceptTcpClientAsync();
   using var sock=new System.Net.Sockets.TcpClient("127.0.0.1",33398);
   var stream=sock.GetStream();stream.ReadTimeout=4000;
   stream.Write(Encoding.ASCII.GetBytes($"CONNECT {local.LocalEndpoint} HTTP/1.1\r\nHost: {local.LocalEndpoint}\r\n\r\n"));
   if(!new StreamReader(stream).ReadLine().Contains("200")||!accept.Wait(5000))throw new Exception("Proxy");
   accept.Result.Dispose();local.Stop();
  }finally{Core.Stop(p);}
 }
}
