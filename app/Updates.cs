using System.Reflection;

static class Updates{
 public static readonly string Current=typeof(Updates).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
 const string Repo="swtomas/h.ray",Installer="h.ray-Setup-x64.exe";
 static readonly HttpClient http=new(){MaxResponseContentBufferSize=1024*1024,Timeout=TimeSpan.FromSeconds(15)};
 static Updates(){http.DefaultRequestHeaders.UserAgent.ParseAdd("h.ray/"+Current);}
 internal static Version Number(string text){
  if(text.Length>32||!Version.TryParse(text,out var v)||v.ToString()!=text)throw new InvalidDataException();
  return new(v.Major,v.Minor,Math.Max(0,v.Build),Math.Max(0,v.Revision));
 }
 internal static bool IsNewer(string stable,string installed){
  var parts=installed.Split("-beta.",2);
  int order=Number(stable).CompareTo(Number(parts[0]));
  return order>0 || (order==0 && parts.Length==2);
 }
 public static async Task<string> Check(CancellationToken token){
  var value=(await http.GetStringAsync($"https://raw.githubusercontent.com/{Repo}/main/version.txt",token)).Trim();
  return IsNewer(value,Current)?value:null;
 }
 internal record Asset(string Url,long Size,string Digest);
 internal static Asset ReadAsset(string version,string json){
  var release=JsonNode.Parse(json);
  string tag=release["tag_name"]?.ToString();
  if((tag!=version&&tag!="v"+version)||release["assets"] is not A {Count:1} assets)throw new InvalidDataException();
  var file=assets[0];
  var url=$"https://github.com/{Repo}/releases/download/{tag}/{Installer}";
  var size=(long)file["size"];
  var digest=file["digest"]?.ToString();
  if(file["name"]?.ToString()!=Installer||file["browser_download_url"]?.ToString()!=url||
     size is <=0 or >536870912||digest?.Length!=71||!digest.StartsWith("sha256:",StringComparison.Ordinal))throw new InvalidDataException();
  return new(url,size,digest[7..]);
 }
 public static async Task<(string Path,string Digest)> Download(string version,IProgress<int> progress,CancellationToken cancel){
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
  timeout.CancelAfter(TimeSpan.FromMinutes(15));
  var token=timeout.Token;
  var asset=ReadAsset(version,await http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest",token));
  using var response=await http.GetAsync(asset.Url,HttpCompletionOption.ResponseHeadersRead,token);
  response.EnsureSuccessStatusCode();
  using var input=await response.Content.ReadAsStreamAsync(token);
  var dir=Directory.CreateTempSubdirectory("hray-");
  var path=Path.Combine(dir.FullName,Installer);
  try{
   using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true);
   await CopyVerified(input,output,asset,progress,token);
   return (path,asset.Digest);
  }catch{Cleanup(path);throw;}
 }
 internal static async Task CopyVerified(Stream input,Stream output,Asset asset,IProgress<int> progress,CancellationToken token){
  using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  var buffer=new byte[81920];
  long total=0;int last=0;
  while(true){
   int n=await input.ReadAsync(buffer,token);
   if(n==0)break;
   total+=n;if(total>asset.Size)throw new InvalidDataException();
   hash.AppendData(buffer,0,n);
   await output.WriteAsync(buffer.AsMemory(0,n),token);
   int percent=(int)(total*100/asset.Size);
   if(percent!=last)progress.Report(last=percent);
  }
  if(total!=asset.Size||!Convert.ToHexString(hash.GetHashAndReset()).Equals(asset.Digest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
 }
 public static void Cleanup(string path){
  if(path==null)return;
  try{File.Delete(path);Directory.Delete(Path.GetDirectoryName(path));}catch(IOException){}catch(UnauthorizedAccessException){}
 }
}

partial class MainWindow{
 readonly CancellationTokenSource lifetime=new();
 Task<string> checking;
 Panel updatePanel;
 async Task CheckUpdates(bool manual){
  if(updatePanel!=null){if(manual)Home();return;}
  try{
   checking??=Updates.Check(lifetime.Token);
   var version=await checking;
   if(IsDisposed)return;
   if(version==null){
    if(manual)MessageBox.Show(this,"Новых стабильных версий h.ray нет.","Обновления");
    return;
   }
   if(manual)Home();
   if(updatePanel!=null)return;
   OfferUpdate(version);
   if(s.NotifyUpdates)tray.ShowBalloonTip(5000,"h.ray","Доступна версия "+version,ToolTipIcon.Info);
  }catch(Exception e){
   Diagnostics.Write("Update check"+Diagnostics.Error(e));
   if(manual&&!IsDisposed)MessageBox.Show(this,"Не удалось проверить обновления. Повторите позже.","Обновления");
  }finally{checking=null;}
 }
 void OfferUpdate(string version){
  var panel=updatePanel=new Panel{BackColor=Color.FromArgb(33,33,33)};
  var title=Txt("Доступна версия "+version);
  title.TextAlign=ContentAlignment.MiddleCenter;title.ForeColor=Color.White;
  var bar=new ProgressBar{Visible=false,Maximum=100};
  var cancel=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
  string path=null,digest=null;
  var action=Btn("Скачать",()=>{},primary:true);
  var close=Btn("Закрыть",()=>panel.Dispose());
  panel.Controls.AddRange([title,bar,action,close]);
  void Place(object sender,EventArgs e){
   int ScalePx(int value)=>globe.LogicalToDeviceUnits(value);
   int w=Math.Min(ScalePx(340),Math.Max(100,globe.Width-12)),gap=ScalePx(10);
   panel.Bounds=new((globe.Width-w)/2,4,w,ScalePx(96));
   title.Bounds=new(4,2,w-8,ScalePx(38));
   bar.Bounds=new(gap,ScalePx(14),w-2*gap,ScalePx(12));
   action.Bounds=new(gap,ScalePx(43),(w-3*gap)/2,ScalePx(42));
   close.Bounds=new(action.Right+gap,action.Top,action.Width,action.Height);
  }
  globe.Controls.Add(panel);globe.Resize+=Place;Place(null,null);
  panel.Disposed+=(_,_)=>{
   globe.Resize-=Place;updatePanel=null;cancel.Cancel();cancel.Dispose();Updates.Cleanup(path);
  };
  action.Click+=async(_,_)=>{
   if(path!=null){
    try{
     action.Enabled=false;
     using var installer=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,81920,true);
     var actual=Convert.ToHexString(await SHA256.HashDataAsync(installer,cancel.Token));
     if(panel.IsDisposed)return;
     if(!actual.Equals(digest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
     using var process=Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
     if(process==null)throw new InvalidOperationException();
     path=null;quit=true;Close();
    }catch(Exception e){if(panel.IsDisposed)return;
     Diagnostics.Write("Installer"+Diagnostics.Error(e));Updates.Cleanup(path);path=null;
     title.Text="Не удалось запустить установщик";action.Text="Скачать";action.Enabled=true;}
    return;
   }
   action.Enabled=false;action.Text="Загрузка…";title.Visible=false;bar.Value=0;bar.Visible=true;
   var progress=new Progress<int>(v=>{if(!panel.IsDisposed)bar.Value=v;});
   try{
    var downloaded=await Updates.Download(version,progress,cancel.Token);
    if(panel.IsDisposed){Updates.Cleanup(downloaded.Path);return;}
    (path,digest)=downloaded;action.Text="Обновить";title.Text="Версия "+version+" загружена";
   }catch(Exception e){
    if(panel.IsDisposed)return;
    Diagnostics.Write("Update download"+Diagnostics.Error(e));
    title.Text="Не удалось скачать обновление";action.Text="Повторить";
   }finally{
    if(!panel.IsDisposed){bar.Visible=false;title.Visible=true;action.Enabled=true;}
   }
  };
 }
}
