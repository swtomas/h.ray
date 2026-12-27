using System;
using System.IO;
using System.Drawing;
using System.Threading.Tasks;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using System.ServiceProcess;
using Microsoft.Win32;
class Setup{ [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)] static extern bool MoveFileEx(string from,string to,int flags);
 static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"h.ray");
 static string exe=Path.Combine(root,"h.ray.exe");
 static string shortcut=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),"h.ray.lnk");
 const string uninstall=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\hray";
 static void Sc(string args){
  using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"sc.exe"),args){CreateNoWindow=true,UseShellExecute=false})){
   p.WaitForExit();if(p.ExitCode!=0)throw new Exception("SC "+p.ExitCode);
  }
 }
 internal static void CloseClients(string installedExe){
  int session=Process.GetCurrentProcess().SessionId;
  foreach(var proc in Process.GetProcessesByName("h.ray")){
   using(proc){
    try{
     if(proc.HasExited||proc.SessionId==0)continue;
     // Keep a handle to this exact process while checking its executable and waiting.
     var handle=proc.Handle;
     if(!String.Equals(proc.MainModule.FileName,installedExe,StringComparison.OrdinalIgnoreCase))continue;
     if(proc.SessionId!=session)throw new Exception("h.ray открыт в другом сеансе Windows. Завершите его в этом сеансе и повторите попытку.");
     System.Threading.EventWaitHandle shutdown;
     bool graceful=System.Threading.EventWaitHandle.TryOpenExisting(@"Local\h.ray-exit-"+proc.Id,out shutdown);
     if(graceful)using(shutdown){shutdown.Set();}
     // Older clients have no shutdown event and hide in the tray on WM_CLOSE.
     if(proc.WaitForExit(graceful?10000:2000))continue;
     proc.Kill();
     if(!proc.WaitForExit(5000))throw new System.TimeoutException("Не удалось завершить h.ray.");
     Proxy.Reset();
    }catch(InvalidOperationException){if(!proc.HasExited)throw;}
    catch(System.ComponentModel.Win32Exception){if(!proc.HasExited)throw;}
   }
  }
 }
 static void Wizard(bool preview){
  Application.EnableVisualStyles();
  using(var f=new Form()){
   f.Text="Установка h.ray";f.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
   f.StartPosition=FormStartPosition.CenterScreen;f.FormBorderStyle=FormBorderStyle.FixedDialog;
   f.MaximizeBox=false;f.MinimizeBox=false;f.BackColor=Color.FromArgb(25,25,25);f.ForeColor=Color.White;
   f.Font=new Font("Segoe UI",10);f.ClientSize=new Size(490,295);
   var brand=new Label{Text="h.ray",Bounds=new Rectangle(28,20,410,44),Font=new Font("Segoe UI",20,FontStyle.Bold)};
   var heading=new Label{Text=File.Exists(exe)?"Обновление клиента":"Установка клиента",Bounds=new Rectangle(30,83,430,32),Font=new Font("Segoe UI",14,FontStyle.Bold)};
   var text=new Label{Text="Клиент и служба Xray TUN будут установлены в\r\n"+root,Bounds=new Rectangle(31,122,425,54),ForeColor=Color.Silver};
   var launch=new CheckBox{Text="Запустить h.ray после установки",Checked=true,Visible=false,Bounds=new Rectangle(33,178,415,30)};
   var progress=new ProgressBar{Visible=false,Style=ProgressBarStyle.Marquee,Bounds=new Rectangle(33,183,424,6)};
   var next=new Button{Text=File.Exists(exe)?"Обновить":"Установить",BackColor=Color.White,ForeColor=Color.Black,FlatStyle=FlatStyle.Flat,Bounds=new Rectangle(281,228,176,40)};
   var cancel=new Button{Text="Отмена",BackColor=Color.FromArgb(45,45,45),FlatStyle=FlatStyle.Flat,Bounds=new Rectangle(33,228,120,40)};
   cancel.FlatAppearance.BorderSize=0;next.FlatAppearance.BorderSize=0;
   f.Controls.AddRange(new Control[]{brand,heading,text,launch,progress,next,cancel});
   bool busy=false,done=false;
   f.FormClosing+=(sender,e)=>{if(busy)e.Cancel=true;};
   cancel.Click+=(sender,e)=>f.Close();
   Action finish=()=>{
    done=true;busy=false;progress.Visible=false;cancel.Visible=false;
    heading.Text="Установка завершена";text.Text="Клиент и служба установлены. Открыть h.ray также можно\r\nиз меню «Пуск».";
    next.Enabled=true;next.Text="Готово";launch.Visible=true;
   };
   next.Click+=async(sender,e)=>{
    if(done){
     if(launch.Checked){
      try{Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=root});}
      catch(Exception error){MessageBox.Show(error.Message,"Не удалось открыть h.ray");}
     }
     f.Close();return;
    }
    busy=true;progress.Visible=true;next.Enabled=cancel.Enabled=false;
    heading.Text="Устанавливаем h.ray…";text.Text="После подтверждения Windows установщик закроет h.ray и прервёт активное соединение.";
    try{
     using(var worker=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--install"){UseShellExecute=true,Verb="runas"})){
      await Task.Run(()=>worker.WaitForExit());
      if(worker.ExitCode==0){finish();return;}
     }
    }catch(System.ComponentModel.Win32Exception error){if(error.NativeErrorCode!=1223)MessageBox.Show(error.Message,"h.ray");}
    busy=false;progress.Visible=false;next.Enabled=cancel.Enabled=true;
    heading.Text="Установка не завершена";text.Text="Повторите попытку и подтвердите запрос Windows.";next.Text="Повторить";
   };
   if(preview){
    f.ShowInTaskbar=false;f.Opacity=0;f.Show();finish();
    using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save("app/obj/setup.png");}
    return;
   }
   Application.Run(f);
  }
 }
 [STAThread]static void Main(string[] args){
  #if REMOVE
  bool remove=true;
#else
  if(args.Length!=1||args[0]!="--install"){Wizard(args.Length==1&&args[0]=="--preview");return;}
  bool remove=false;
#endif
  if(remove&&MessageBox.Show("Удалить h.ray и службу? Подписки сохранятся.","h.ray",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  try{
   CloseClients(exe);
   bool exists=false;
   foreach(var svc in ServiceController.GetServices()){
    using(svc){
     if(!svc.ServiceName.Equals("hray",StringComparison.OrdinalIgnoreCase))continue;
     exists=true;
     if(svc.Status!=ServiceControllerStatus.Stopped){svc.Stop();svc.WaitForStatus(ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(15));}
    }
   }
   if(remove){
    if(exists)Sc("delete hray");
    File.Delete(shortcut);
    Registry.LocalMachine.DeleteSubKey(uninstall,false);
    using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true))if(key!=null)key.DeleteValue("h.ray",false);
    
    foreach(var file in File.ReadAllLines(Path.Combine(root,"installed.txt"))){
     var dest=Path.GetFullPath(Path.Combine(root,file));
     if(dest.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase)){if(dest.Equals(Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))MoveFileEx(dest,null,4);else File.Delete(dest);}
    }
    File.Delete(Path.Combine(root,"installed.txt"));
    MessageBox.Show("Служба и клиент удалены.","h.ray");return;
   }
   Directory.CreateDirectory(root);
   using(var zip=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("app.zip")))
   using(var manifest=new StreamWriter(Path.Combine(root,"installed.txt"))){
    foreach(var entry in zip.Entries){
     string dest=Path.GetFullPath(Path.Combine(root,entry.FullName));
     if(!dest.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase))throw new Exception("Archive");
     Directory.CreateDirectory(Path.GetDirectoryName(dest));
     if(entry.Name.Length==0)continue;
     entry.ExtractToFile(dest,true);manifest.WriteLine(entry.FullName);
    }
   }
   var uninstaller=Path.Combine(root,"Uninstall.exe");
   
   Sc((exists?"config":"create")+" hray binPath= \"\\\""+exe+"\\\" --service\" start= auto DisplayName= \"h.ray TUN\"");
   Sc("failure hray reset= 86400 actions= restart/3000/restart/10000/restart/30000");
   Sc("start hray");
   using(var svc=new ServiceController("hray"))svc.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(15));
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   dynamic link=shell.CreateShortcut(shortcut);link.TargetPath=exe;link.WorkingDirectory=root;link.Save();
   using(var k=Registry.LocalMachine.CreateSubKey(uninstall)){
    k.SetValue("DisplayName","h.ray");k.SetValue("DisplayVersion",Application.ProductVersion);k.SetValue("DisplayIcon",exe);
    k.SetValue("UninstallString","\""+uninstaller+"\" /remove");
   }
   Environment.ExitCode=0;
  }catch(Exception e){MessageBox.Show(e.Message,"h.ray — ошибка");Environment.ExitCode=1;}
 }
}
