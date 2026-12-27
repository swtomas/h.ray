param([switch]$PackOnly)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if(!$PackOnly){
 dotnet publish app -c Release --self-contained -p:NuGetAudit=false -o payload
 if($LASTEXITCODE){throw "publish"}
}
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$options=@('/nologo','/target:winexe','/win32icon:app\shield.ico','/platform:x64','/r:System.Drawing.dll','/r:System.ServiceProcess.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:Microsoft.CSharp.dll')
& $csc @options /win32manifest:setup\admin.manifest /define:REMOVE /out:payload\Uninstall.exe setup\Setup.cs
if($LASTEXITCODE){throw "uninstaller"}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=Join-Path $PWD 'setup\app.zip'
if(Test-Path -LiteralPath $zip){[IO.File]::Delete($zip)}
[IO.Compression.ZipFile]::CreateFromDirectory((Join-Path $PWD 'payload'),$zip)
& $csc @options /win32manifest:setup\user.manifest /resource:setup\app.zip,app.zip /out:h.ray-Setup-x64.exe setup\Setup.cs
if($LASTEXITCODE){throw "installer"}
Get-FileHash h.ray-Setup-x64.exe
