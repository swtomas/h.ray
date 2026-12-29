param([switch]$PackOnly)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$version=(Get-Content version.txt -Raw).Trim()
if($version -notmatch '^\d+\.\d+(\.\d+){0,2}(-beta\.[1-9]\d*)?$'){throw "Invalid version.txt"}
$assemblyVersion=$version.Split('-')[0]
foreach($file in 'core\xray.exe','core\wintun.dll','setup\licenses\LICENSE','setup\licenses\LICENSE-Wintun'){
 if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing $file"}
}
# dotnet publish keeps files removed from the project in an existing output folder.
foreach($old in 'geoip.dat','geosite.dat','emoji\fluent.dat','emoji\LICENSE','README.md','h.ray.pdb','world.json','fonts\OFL.txt'){
 $path=Join-Path 'payload' $old
 if(Test-Path -LiteralPath $path -PathType Leaf){Remove-Item -LiteralPath $path}
}
if(!$PackOnly){
 dotnet publish app -c Release --self-contained -p:NuGetAudit=false -o payload
 if($LASTEXITCODE){throw "publish"}
}
if((Get-Item payload\h.ray.dll).VersionInfo.ProductVersion -ne $version){throw "Rebuild payload for $version"}
Set-Content setup\Version.g.cs "[assembly:System.Reflection.AssemblyVersion(`"$assemblyVersion`")][assembly:System.Reflection.AssemblyInformationalVersion(`"$version`")]" -Encoding ascii
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$options=@('/nologo','/codepage:65001','/target:winexe','/platform:x64','/r:System.Drawing.dll','/r:System.ServiceProcess.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:Microsoft.CSharp.dll')
& $csc @options /win32icon:app\shield.ico /win32manifest:setup\admin.manifest /define:REMOVE /out:payload\Uninstall.exe setup\Setup.cs setup\Version.g.cs app\Proxy.cs app\Typography.cs
if($LASTEXITCODE){throw "uninstaller"}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=Join-Path $PWD 'setup\app.zip'
if(Test-Path -LiteralPath $zip){[IO.File]::Delete($zip)}
[IO.Compression.ZipFile]::CreateFromDirectory((Join-Path $PWD 'payload'),$zip)
& "$PSScriptRoot\setup\icon.ps1" -Installer
& $csc @options /win32icon:setup\installer.ico /win32manifest:setup\user.manifest /resource:setup\app.zip,app.zip /out:h.ray-Setup-x64.exe setup\Setup.cs setup\Version.g.cs app\Proxy.cs app\Typography.cs
if($LASTEXITCODE){throw "installer"}
Get-FileHash h.ray-Setup-x64.exe
