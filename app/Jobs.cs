static class Jobs{
 [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr CreateJobObject(IntPtr attr,string name);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetInformationJobObject(IntPtr h,int cls,byte[] buffer,int length);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool AssignProcessToJobObject(IntPtr h,IntPtr process);
 static readonly IntPtr job=Create();
 static IntPtr Create(){
  var h=CreateJobObject(0,null);
  // JOBOBJECT_EXTENDED_LIMIT_INFORMATION, Windows x64. Close with the parent.
  byte[] limits=new byte[144];BitConverter.GetBytes(0x2000).CopyTo(limits,16);
  if(!SetInformationJobObject(h,9,limits,limits.Length))throw new System.ComponentModel.Win32Exception();
  return h;
 }
 public static void Track(Process p){
  if(!AssignProcessToJobObject(job,p.Handle))throw new System.ComponentModel.Win32Exception();
 }
}
