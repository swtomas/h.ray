using static Globe;
using System.ServiceProcess;
partial class MainWindow:Form{
 readonly State s;
 readonly HomeCanvas globe;
 readonly Icon normal,connected;
 readonly Link link=new();
 ModeSelector mode;
 readonly Stopwatch uptime=new();
 readonly System.Windows.Forms.Timer clockTick=new(){Interval=250};
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);int dark=1;DwmSetWindowAttribute(Handle,20,ref dark,sizeof(int));
 }
 public static string Duration(TimeSpan t)=>(t.TotalHours>=1?$"{(int)t.TotalHours:00}:":"")+$"{t.Minutes:00}:{t.Seconds:00}";
 void UpdatePower(){
  if(uptime.IsRunning)status.Text=Duration(uptime.Elapsed);
  string label=uptime.IsRunning?"Подключено":wanted?"Подключение...":"Подключиться";
  globe.SetPower(label);
  var icon=uptime.IsRunning?connected:normal;
  if(Icon!=icon)Icon=tray.Icon=icon;
 }
 readonly Panel stage=new(){Dock=DockStyle.Fill};
 readonly List<SoftButton> nav=new();
 ScrollPage page;
 readonly Label status=new(){ForeColor=Color.FromArgb(172,172,172),TextAlign=ContentAlignment.MiddleCenter,AutoEllipsis=true};
 readonly ToolTip tips=new();
 NotifyIcon tray;
 bool wanted,busy,quit;
 int revision;
 DateTime retry;
 [STAThread] static void Main(string[] args){
  if(args.Contains("--service")){ServiceBase.Run(new Agent());return;}
  if(args.Contains("--profiles")){Tests.Profiles();return;}
  if(args.Contains("--preview")){Preview();return;}
  if(args.Contains("--offline")){Tests.Offline();return;}
  if(args.Contains("--test")){Tests.Run();return;}
  bool login=args.Contains("--login");
  using var restore=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\h.ray-restore");
  using var single=new Mutex(true,@"Local\h.ray-main",out var first);if(!first){if(!login)restore.Set();return;}
  ApplicationConfiguration.Initialize();
  try{
   Proxy.Reset();
   using var window=new MainWindow();
   using var shutdown=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\h.ray-exit-"+Environment.ProcessId);
   window.clockTick.Tick+=(_,_)=>{
    if(shutdown.WaitOne(0)){window.quit=true;window.Close();return;}
    if(restore.WaitOne(0))window.Restore();
   };
   window.FormClosed+=(_,_)=>Application.ExitThread();
   window.BeginStartup(login);
   Application.Run();
  }
  catch(Exception e){MessageBox.Show(e.Message,"h.ray");}
 }
 static SoftButton Btn(string title,Action click,int width=400,bool primary=false){
  var b=new SoftButton{Text=title,Width=width,Height=44,BackColor=primary?Color.White:Color.FromArgb(42,42,42),ForeColor=primary?Bg:Color.White,AutoEllipsis=true};
  b.Click+=(_,_)=>click();return b;
 }
 static Label Txt(string text,int h=32)=>new(){Text=text,Width=400,Height=h,ForeColor=Color.Silver,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};
 static TextBox Box(string text,int h=32)=>new(){Width=400,Height=h,Text=text,Multiline=h>32,BackColor=Color.FromArgb(47,47,47),ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle};
 void Highlight(int index){
  for(int i=0;i<nav.Count;i++){
   nav[i].Active=i==index;nav[i].ForeColor=i==index?Color.White:Color.Silver;
   nav[i].BackColor=Color.FromArgb(43,43,43);nav[i].Invalidate();
  }
 }
 void Home(){
  globe.Slide(false,true);
  page?.Dispose();page=null;globe.Visible=true;Highlight(1);RefreshUI();
 }
 static void Preview(){
  ApplicationConfiguration.Initialize();
  var state=new State();
  state.Feeds.Add(new Feed{Title="h.ray  /  Premium",Note="Доступ к серверам в Европе и России.\nПодключение до пяти устройств.",Usage="download=53687091200; total=107374182400; expire=1816941600",Hours=6,Servers=[new Server("🇸🇪 Швеция","Стокгольм · основной сервер",new J()){Ping="48 мс"},new Server("🇳🇱 Нидерланды","vless · xhttp · tls",new J()){Ping="76 мс"}]});
  using(var hidden=new MainWindow(new State{Start=true,StartInTray=true})){
   hidden.BeginStartup(true);Application.DoEvents();
   if(hidden.Visible||!hidden.tray.Visible)throw new Exception("Tray startup");
   hidden.Opacity=0;hidden.ShowInTaskbar=false;hidden.Restore();
   if(!hidden.Visible)throw new Exception("Tray restore");
   hidden.tray.Dispose();
  }
  using var f=new MainWindow(state);
  void Save(string name){
   f.CreateControl();f.PerformLayout();
   using var bitmap=new Bitmap(f.Width,f.Height);f.DrawToBitmap(bitmap,new Rectangle(Point.Empty,f.Size));
   bitmap.Save("app/obj/"+name+".png");
  }
  f.ShowInTaskbar=false;f.Opacity=0;f.Show();Save("small");f.globe.CheckDrag();
  var trayMenu=f.tray.ContextMenuStrip;
  trayMenu.PerformLayout();
  using(var b=new Bitmap(trayMenu.Width,trayMenu.Height)){trayMenu.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save("app/obj/tray.png");}
  static void Pump(int ms){var watch=Stopwatch.StartNew();while(watch.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(5);}}
  f.globe.Slide(true);Pump(300);Save("short");
  f.globe.Slide(false,true);
  for(int i=0;i<6;i++)state.Feeds[0].Servers.Add(new Server("🇩🇪 Германия "+(i+1),"vless · xhttp · tls",new J()){Ping="52 мс"});
  f.globe.Slide(true);Pump(125);Save("opening");Pump(205);Save("servers");
  for(int n=0;n<8;n++)f.globe.Wheel(new HandledMouseEventArgs(MouseButtons.None,0,20,20,-120));
  if(!f.globe.AtBottom)throw new Exception("Wheel scrolling failed");
  Save("scrolled");
  f.Settings();Save("settings");
  var original=f.Size;
  f.Size=new(300,500);f.page.MoveBy(2000);Save("settings-bottom");
  if(f.page.Top>=0||f.page.Bottom!=f.stage.Height)throw new Exception("Settings scroll failed");
  f.Size=original;
  var currentPage=f.page;
  f.SetMode(0);Save("tun-settings");
  if(f.page!=currentPage||state.Mode!=0||f.mode.Selected!=0||f.wanted)throw new Exception("Mode selector");
  f.SetMode(1);
  var inputs=f.page.Controls.OfType<TextBox>().Where(x=>x.Multiline).ToList();
  inputs[0].Text="[";
  if(state.Rules!="[]")throw new Exception("Settings validation");
  inputs[0].Text="""[{"domain":["example.org"],"outboundTag":"direct"}]""";
  if(state.Rules!=inputs[0].Text)throw new Exception("Settings update");
  if(Diagnostics.Classify("Failed to open Wintun secret.example").Contains("secret"))throw new Exception("Log filter");
  f.Feeds();Save("feeds");
  state.Feeds[0].Servers[0]=new Server("🇷🇺 Россия","YouTube без рекламы",new J()){Ping="75 мс"};
  f.Home();f.uptime.Start();f.UpdatePower();f.globe.FocusCountry("RU",37,55,(-74,40));
  f.OfferUpdate("1.1");Save("update");f.updatePanel.Dispose();
  var timing=new List<double>();
  using(var b=new Bitmap(f.globe.Width,f.globe.Height)){
   var frame=Stopwatch.StartNew();
   for(int i=0;i<125;i++){
    long start=Stopwatch.GetTimestamp();
    f.globe.DrawToBitmap(b,f.globe.ClientRectangle);
    timing.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    Thread.Sleep(Math.Max(0,(int)((i+1)*16-frame.Elapsed.TotalMilliseconds)));
   }
   timing.Sort();Console.WriteLine($"Render ms p50={timing[62]:F2} p95={timing[118]:F2} max={timing[^1]:F2}");
  }
  f.UpdatePower();if(f.tray.Icon!=f.connected||f.Icon!=f.connected)throw new Exception("Badge");Save("connected");f.globe.CheckDrag();Pump(860);f.globe.Hold();Pump(330);Save("holding");state.Feeds[0].Servers[0]=new Server("🇯🇵 Япония","vless · tls",new J()){Ping="95 мс"};f.RefreshUI();f.globe.FocusCountry("JP",139,35,(37,55));
  var clock=Stopwatch.StartNew();while(clock.ElapsedMilliseconds<2750){Application.DoEvents();Thread.Sleep(16);}
  Save("region");state.Feeds[0].Servers[0]=new Server("🇸🇪 Швеция","vless · xhttp · tls",new J()){Ping="48 мс"};f.RefreshUI();f.globe.FocusCountry("SE",18,59,(37,55));Thread.Sleep(2700);Save("sweden");f.globe.Reset();f.uptime.Reset();f.UpdatePower();Thread.Sleep(480);Save("reverse");Thread.Sleep(2200);Save("returned");if(f.tray.Icon!=f.normal||f.Icon!=f.normal)throw new Exception("Badge reset");f.Size=new(1063,582);Save("wide");f.tray.Dispose();
 }
 public MainWindow(State demo=null){
  preview=demo!=null;s=demo??State.Read();globe=new(s);
  normal=Icon=Icon.ExtractAssociatedIcon(Path.Combine(AppContext.BaseDirectory,"h.ray.exe"))??(Icon)SystemIcons.Application.Clone();
  connected=Badge.Create(normal);
  Disposed+=(_,_)=>{normal.Dispose();connected.Dispose();};
  if(demo==null)Diagnostics.Set(s.Logging);
  Text="h.ray";Font=new Font("Segoe UI",10);BackColor=Bg;ForeColor=Color.White;StartPosition=FormStartPosition.CenterScreen;
  Size=new(1024,760);MinimumSize=new(300,460);AutoScaleMode=AutoScaleMode.Dpi;
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(0,8,0,10),ColumnCount=1,RowCount=3};
  Controls.Add(layout);
  foreach(var n in new[]{46,0,56})layout.RowStyles.Add(new(n==0?SizeType.Percent:SizeType.Absolute,n==0?100:n));
  var top=new Panel{Dock=DockStyle.Fill,Margin=new Padding(15,3,15,3)};layout.Controls.Add(top);
  var logo=Txt("h.ray",42);logo.Font=new Font(Font.FontFamily,20,FontStyle.Bold);logo.ForeColor=Color.White;
  var version=Txt(Updates.Current);version.ForeColor=Color.FromArgb(172,172,172);
  top.Controls.AddRange([logo,version,status]);
  status.TextAlign=ContentAlignment.MiddleRight;
  void LayoutHeader(){
   logo.Bounds=new(0,0,logo.PreferredWidth,top.Height);
   version.Bounds=new(logo.Right,0,version.PreferredWidth,top.Height);
   status.Bounds=new(version.Right,0,Math.Max(1,top.Width-version.Right),top.Height);
  }
  top.Resize+=(_,_)=>LayoutHeader();LayoutHeader();
  stage.Margin=Padding.Empty;
  layout.Controls.Add(stage);stage.Controls.Add(globe);
  stage.Resize+=(_,_)=>FitPage();
  globe.Toggle+=Toggle;globe.OpenFeed+=Feeds;globe.SelectServer+=SelectServer;
  globe.Measure+=()=>_=Measure();globe.Opened+=()=>_=MeasureAfterOpen();
  edits.Tick+=(_,_)=>Restart();Disposed+=(_,_)=>edits.Dispose();
  clockTick.Tick+=(_,_)=>UpdatePower();clockTick.Start();Disposed+=(_,_)=>clockTick.Dispose();
  var bottom=new Bubble{Size=new(174,46)};
  nav.AddRange([Btn("",Feeds),Btn("",Home),Btn("",Settings)]);
  string[] names=["Подписки","Главная","Настройки"];
  for(int i=0;i<3;i++){
   var b=nav[i];b.Navigation=i;b.Bounds=new(5+i*55,5,54,36);b.AccessibleName=names[i];tips.SetToolTip(b,names[i]);bottom.Controls.Add(b);
  }
  layout.Controls.Add(bottom);Highlight(1);
  var menu=new ContextMenuStrip{ShowImageMargin=false,BackColor=Color.Black,ForeColor=Color.White,Font=Font,Renderer=new TrayRenderer(),Padding=new Padding(4)};
  menu.Items.Add("Показать окно",null,(_,_)=>Restore());
  var toggleItem=menu.Items.Add("Подключить",null,(_,_)=>{if(!wanted&&s.Selected()==null)Restore();Toggle();});
  menu.Opening+=(_,_)=>{toggleItem.Text=wanted?"Отключить":"Подключить";toggleItem.Enabled=wanted||!busy;};
  menu.Items.Add("Выход",null,(_,_)=>{quit=true;Close();});
  foreach(ToolStripItem item in menu.Items){item.AutoSize=false;item.Size=new(180,34);}
  Disposed+=(_,_)=>{tips.Dispose();menu.Dispose();};
  tray=new(){Icon=Icon,Text="h.ray",Visible=true,ContextMenuStrip=menu};tray.DoubleClick+=(_,_)=>Restore();
  Disposed+=(_,_)=>{lifetime.Cancel();lifetime.Dispose();};
  tray.BalloonTipClicked+=(_,_)=>{Restore();if(updatePanel!=null)Home();};
  FormClosing+=(_,e)=>{if(!quit&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();return;}wanted=false;revision++;link.Close();tray.Dispose();};
  RefreshUI();
  var watch=new System.Windows.Forms.Timer{Interval=5000};int count=0;
  watch.Tick+=async(_,_)=>{
   if(busy)return;
   watch.Stop();
   try{
    if(wanted&&DateTime.UtcNow>=retry&&(link.Broken||++count%6==0&&!await link.Healthy())&&wanted&&!busy){
     if(s.Switch&&s.Current()?.Servers.Count>1){s.S=(s.S+1)%s.Current().Servers.Count;s.Save();RefreshUI();}
     await Connect(true);
    }
    if(!wanted&&DateTime.UtcNow-located>TimeSpan.FromMinutes(5))Locate();
    var expired=s.Feeds.FirstOrDefault(x=>DateTime.UtcNow>x.Updated.AddHours(x.Hours));
    if(expired!=null&&!busy&&page==null&&!globe.Expanded){expired.Updated=DateTime.UtcNow;await Import(expired.Url,true);}
   }finally{watch.Start();}
  };Disposed+=(_,_)=>watch.Dispose();if(!preview)watch.Start();
 }
 void BeginStartup(bool login){
  bool hidden=login&&s.StartInTray;
  if(!hidden)Show();
  _=Handle;
  BeginInvoke(async ()=>{
   if(preview||IsDisposed)return;
   if(s.CheckUpdates)_=CheckUpdates(false);
   Locate();
   if((hidden||s.Connect)&&s.Selected()!=null)await Connect();
   else await PingSelected();
  });
 }
 async Task PingSelected(){
  var current=s.Selected();if(current==null||wanted)return;
  current.Ping="…";RefreshUI();await link.Ping(s,current);if(!IsDisposed)RefreshUI();
 }
 void Restore(){Show();WindowState=FormWindowState.Normal;Activate();}
 void RefreshUI(){globe.Invalidate();if(mode!=null&&!mode.IsDisposed)mode.Selected=s.Mode;}
 void Toggle(){
  if(globe.Expanded)globe.Slide(false);
  if(wanted){Disconnect();return;}
  if(busy)return;
  if(s.Selected()==null){Feeds();return;}
  _=Connect();
 }
 Task<(double Lon,double Lat)?> origin;
 DateTime located;
 async void Locate(){
  if(preview||origin?.IsCompleted==false)return;
  located=DateTime.UtcNow;origin=Link.LocateOrigin();
  var position=await origin;if(!IsDisposed&&position is {} p)globe.SetOrigin(p);
 }
 void Disconnect(){
  edits.Stop();pendingRestart=false;wanted=false;revision++;uptime.Reset();UpdatePower();globe.Reset();link.Close();Locate();status.Text="";tips.SetToolTip(status,null);
 }
 async Task Connect(bool reconnect=false){
  if(busy||s.Selected()==null)return;
  if(!wanted&&(origin==null||DateTime.UtcNow-located>TimeSpan.FromMinutes(1)||origin.IsCompletedSuccessfully&&origin.Result==null))Locate();
  int id=++revision;busy=wanted=true;
  uptime.Reset();UpdatePower();globe.Hold();status.Text="";tips.SetToolTip(status,null);
  try{
   link.Close(reconnect&&s.Kill&&link.Nic!=null&&link.CanKeep);
   var start=origin==null?null:await origin;
   if(id!=revision)return;
   await link.Start(s,s.Selected());
   if(id!=revision){link.Close();return;}
   RefreshUI();uptime.Restart();UpdatePower();
   try{
    var g=await link.Geo();if(id!=revision)return;
    if(g is {} exit)globe.FocusCountry(exit.Code,exit.Lon,exit.Lat,start);
    else{globe.Reset();Diagnostics.Write("Exit coordinates unavailable");}
   }catch(Exception geoError){if(id==revision)globe.Reset();Diagnostics.Write("Country lookup"+Diagnostics.Error(geoError));}
  }catch(Exception e){
   if(id!=revision){link.Close();return;}
   Diagnostics.Write("Connection failed"+Diagnostics.Error(e));
   link.Close(s.Kill&&link.CanKeep);uptime.Reset();UpdatePower();retry=DateTime.UtcNow.AddSeconds(10);
   if(e is ServiceUnavailable){wanted=false;pendingRestart=false;UpdatePower();}
   status.Text=e is System.TimeoutException?"Тайм-аут подключения":e.Message;
   tips.SetToolTip(status,status.Text);
  }finally{busy=false;if(pendingRestart&&wanted&&!IsDisposed){pendingRestart=false;_=Connect();}}
 }
 void FitPage(){
  if(page==null||page.IsDisposed)return;
  page.Width=Math.Min(page.Tag is true?510:428,stage.Width-12);
  int fieldWidth=Math.Max(150,page.Width-12);
  void FitChildren(Control container){
   foreach(Control child in container.Controls){
    if(child is FlowLayoutPanel){FitChildren(child);continue;}
    child.Width=fieldWidth;
    if(child is Switch)child.Height=fieldWidth<320?46:30;
    if(child is Label label&&label.Height>=38&&label.Font.Size<14)label.Height=fieldWidth<320?66:46;
   }
  }
  FitChildren(page);
  page.Left=(stage.Width-page.Width)/2;
  page.Fit();
 }
 void Sheet(string title,Action<FlowLayoutPanel> fill){
  globe.Slide(false,true);page?.Dispose();globe.Visible=false;
  Highlight(title=="Настройки"?2:title=="Подписки"?0:1);
  var p=page=new ScrollPage{Anchor=AnchorStyles.Top|AnchorStyles.Left,FlowDirection=FlowDirection.TopDown,WrapContents=false,Width=428,Height=stage.Height,Left=(stage.Width-428)/2};
  stage.Controls.Add(p);
  var h=Txt(title,45);h.ForeColor=Color.White;h.Font=new Font(Font.FontFamily,16,FontStyle.Bold);p.Controls.Add(h);
  fill(p);FitPage();
 }
 async Task Import(string url,bool silent=false){
  try{
   var f=await Feed.Load(url,s.HW);
   int i=s.Feeds.FindIndex(x=>x.Url==f.Url);
   if(i<0){s.Feeds.Add(f);if(s.Feeds.Count==1){s.F=s.S=0;}}
   else{
    var previous=s.Feeds[i];
    int last=i==s.F?s.S:previous.LastServer;
    var old=previous.Servers.ElementAtOrDefault(last);
    f.LastServer=f.Servers.FindIndex(x=>x.Name==old?.Name);
    if(f.LastServer<0&&s.Switch)f.LastServer=0;
    s.Feeds[i]=f;
    if(s.F==i){
     s.S=f.LastServer;
     if(s.S<0){if(s.Switch)s.S=0;else{Disconnect();tray.ShowBalloonTip(5000,"h.ray","Выбранный сервер исчез из подписки",ToolTipIcon.Warning);}}
    }
   }
   s.Save();RefreshUI();if(i==s.F&&wanted)await Connect();else if(!silent&&s.Current()==f)_=PingSelected();
  }catch(Exception e){if(!silent)MessageBox.Show(e is JsonException?"Ожидается подписка Xray JSON":e.Message,"Подписка");}
 }
 void Feeds(){
  Sheet("Подписки",p=>{
   void Draw(){
    while(p.Controls.Count>1)p.Controls[1].Dispose();
    var url=Box("");url.PlaceholderText="https://…";p.Controls.Add(url);
    p.Controls.Add(Btn("+   Добавить подписку",async()=>{p.Enabled=false;await Import(url.Text);if(!p.IsDisposed){Draw();p.Enabled=true;}},400,true));
    foreach(var item in s.Feeds){
     int i=s.Feeds.IndexOf(item);
     var card=new FeedCard(item,s.F==i,()=>{
      if(busy)return;if(s.F!=i){s.ChooseFeed(i);s.Save();if(wanted){if(s.Selected()==null)Disconnect();else _=Connect();}}
      Home();
     },async()=>{
      p.Enabled=false;await Import(item.Url);if(!p.IsDisposed){Draw();p.Enabled=true;}
     },()=>{
      if(MessageBox.Show("Удалить подписку?","h.ray",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
      bool active=s.F==i;if(active)Disconnect();else if(s.F>i)s.F--;
      s.Feeds.Remove(item);if(active){s.F=0;s.S=s.Current()?.LastServer??0;}s.Save();Draw();
     });
     p.Controls.Add(card);
    }
    FitPage();
   }Draw();
  });
 }
 void SelectServer(Server x){
  if(busy)return;
  bool changed=s.Selected()!=x;
  s.S=s.Current().Servers.IndexOf(x);if(!preview)s.Save();
  RefreshUI();globe.Slide(false);
  if(changed&&wanted)_=Connect();else if(!preview&&string.IsNullOrEmpty(x.Ping))_=PingSelected();
 }
 bool measuring;
 async Task MeasureAfterOpen(){
  if(preview||!s.PingOnOpen)return;
  await Task.Delay(300);
  if(!IsDisposed&&globe.Expanded&&s.PingOnOpen&&s.Current()!=null)await Measure();
 }
 async Task Measure(){
  if(measuring||preview)return;
  measuring=true;globe.Measuring(true);
  var feed=s.Current();
  try{
   var queue=new Queue<Server>(feed.Servers);
   async Task Worker(){
    while(!IsDisposed&&globe.Expanded&&feed==s.Current()&&queue.TryDequeue(out var item)){
     item.Ping="…";RefreshUI();await link.Ping(s,item);
     if(!IsDisposed)RefreshUI();
    }
   }
   await Task.WhenAll(Enumerable.Range(0,s.ParallelPing?4:1).Select(_=>Worker()));
  }finally{measuring=false;if(!IsDisposed)globe.Measuring(false);}
 }
 readonly bool preview;
 bool pendingRestart;
 readonly System.Windows.Forms.Timer edits=new(){Interval=550};
 static void Choose(Control anchor,string[] options,int current,Action<int> change){
  var menu=new ContextMenuStrip{ShowImageMargin=false,BackColor=Color.FromArgb(43,43,43),ForeColor=Color.White,Font=anchor.Font};
  for(int i=0;i<options.Length;i++){
   int value=i;
   menu.Items.Add((i==current?"✓  ":"     ")+options[i],null,(_,_)=>change(value));
  }
  menu.Closed+=(_,_)=>{if(anchor.IsHandleCreated)anchor.BeginInvoke(menu.Dispose);else menu.Dispose();};
  menu.Show(anchor,0,anchor.Height);
 }
 void Apply(bool restart=false,bool typing=false){
  if(preview)return;
  try{s.Save();}
  catch(Exception e){Diagnostics.Write("Save failed"+Diagnostics.Error(e));MessageBox.Show("Не удалось записать настройки h.ray");return;}
  if(!restart||!wanted)return;
  edits.Stop();
  if(typing){edits.Start();return;}
  Restart();
 }
 void Restart(){
  edits.Stop();if(!wanted)return;
  if(busy){pendingRestart=true;revision++;return;}
  _=Connect();
 }
 Action showFilter;
 void SetMode(int value){
  if(value==s.Mode)return;
  s.Mode=value;showFilter?.Invoke();RefreshUI();Apply(true);
 }
 void Settings(){
  Sheet("Настройки",p=>{
   p.Tag=true;
   void Section(string name){
    var label=Txt(name,30);label.Font=new Font("Segoe UI Semibold",11);label.ForeColor=Color.White;
    label.Margin=new Padding(3,14,3,2);p.Controls.Add(label);
   }
   CheckBox Check(string text,bool val,Action<bool> changed){
    var x=new Switch{Width=400,Height=30,Checked=val,Text=text};
    x.CheckedChanged+=(_,_)=>changed(x.Checked);p.Controls.Add(x);return x;
   }

   Section("Приложение");
   Check("Передавать HWID",s.HW,v=>{s.HW=v;Apply();});
   void Startup(bool enabled,bool hidden){
    try{
     if(!preview){
      using var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
      if(enabled)key.SetValue("h.ray","\""+Application.ExecutablePath+"\" --login");
      else key.DeleteValue("h.ray",false);
     }
     s.Start=enabled;s.StartInTray=hidden;Apply();
    }catch(Exception e){Diagnostics.Write("Autostart"+Diagnostics.Error(e));MessageBox.Show("Windows не разрешила изменить автозапуск.");}
    Settings();
   }
   Check("Запускать при входе в Windows",s.Start,v=>Startup(v,v&&s.StartInTray));
   var hiddenStart=Check("Запускать в трее",s.StartInTray,v=>Startup(v||s.Start,v));
   tips.SetToolTip(hiddenStart,"При входе в Windows подключиться к последнему серверу без показа окна");
   Section("Обновления");
   Check("Проверять обновления при запуске",s.CheckUpdates,v=>{s.CheckUpdates=v;Apply();});
   Check("Системные уведомления об обновлениях",s.NotifyUpdates,v=>{s.NotifyUpdates=v;Apply();});
   p.Controls.Add(Btn("Проверить обновления",()=>_=CheckUpdates(true)));
   Section("Соединение");
   mode=new ModeSelector(s.Mode,SetMode);p.Controls.Add(mode);
   Check("Подключаться к последнему серверу",s.Connect,v=>{s.Connect=v;Apply();});
   Check("Переходить к следующему при сбое",s.Switch,v=>{s.Switch=v;Apply();});
   Check("Kill Switch при переподключении TUN",s.Kill,v=>{s.Kill=v;Apply(s.Mode!=1);});
   Section("Пинг");
   Check("Проверять при открытии списка",s.PingOnOpen,v=>{s.PingOnOpen=v;Apply();});
   Check("Параллельный пинг",s.ParallelPing,v=>{s.ParallelPing=v;Apply();});
   Check("Keepalive-пинг",s.KeepAlive,v=>{s.KeepAlive=v;Apply();});
   p.Controls.Add(Txt("Показывает наиболее точный результат. Пинг идет по заранее установленному соединению.",46));
   Section("Маршрутизация");
   p.Controls.Add(Txt("Приложения · имена через запятую",28));
   var heading=p.Controls[^1];
   var apps=Box(s.Apps);apps.MaxLength=2048;apps.PlaceholderText="chrome.exe, Discord.exe, Telegram.exe";
   apps.AccessibleName="Имена процессов через запятую";p.Controls.Add(apps);
   string[] choices=["Без VPN только для выбранных","VPN только для выбранных"];
   SoftButton policy=null;
   policy=Btn(choices[s.OnlyApps?1:0]+"   ▾",()=>Choose(policy,choices,s.OnlyApps?1:0,i=>{
    s.OnlyApps=i==1;policy.Text=choices[i]+"   ▾";Apply(Core.Names(s.Apps).Length>0);
   }));
   p.Controls.Add(policy);
   var error=Txt("",26);error.ForeColor=Color.Salmon;p.Controls.Add(error);
   apps.TextChanged+=(_,_)=>{
    var parts=apps.Text.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
    bool invalid=parts.Any(n=>Core.Names(n).Length==0);
    error.Text=invalid?"Укажите имена файлов без пути":"";
    error.Visible=invalid;FitPage();
    if(!invalid){s.Apps=apps.Text;Apply(true,true);}
   };
   showFilter=()=>{
    if(p.IsDisposed)return;
    heading.Visible=apps.Visible=policy.Visible=s.Mode!=1;
    error.Visible=s.Mode!=1&&error.Text.Length>0;FitPage();
   };
   p.Disposed+=(_,_)=>showFilter=null;
   showFilter();
   p.Controls.Add(Txt("Правила Xray · JSON",28));
   var rules=Box(s.Rules,175);p.Controls.Add(rules);
   var status=Txt("",38);p.Controls.Add(status);
   rules.TextChanged+=(_,_)=>{
    var raw=string.IsNullOrWhiteSpace(rules.Text)?"[]":rules.Text;
    try{
     var json=JsonNode.Parse(raw);
     if((json as A??(json as J)?["rules"] as A) is not A arr||arr.Any(x=>x is not J||x["outboundTag"]==null&&x["balancerTag"]==null))throw new JsonException();
    }catch(JsonException){status.Text="Проверьте JSON и outboundTag или balancerTag. Пока действуют предыдущие правила.";return;}
    status.Text="";
    s.Rules=raw;Apply(true,true);
   };
   Section("Диагностика");
   Check("Журнал диагностики",s.Logging,v=>{s.Logging=v;Diagnostics.Set(v);Apply();});
   p.Controls.Add(Btn("Открыть папку журнала",Diagnostics.Open));
  });
 }
}
