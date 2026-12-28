$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\..\.."
New-Item -ItemType Directory -Force tests\output | Out-Null
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /main:ShutdownTest /out:tests\output\ShutdownTest.exe /r:System.Drawing.dll /r:System.ServiceProcess.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll tests\setup\Shutdown.cs setup\Setup.cs app\Typography.cs
if($LASTEXITCODE){throw "Compilation failed"}
Copy-Item -LiteralPath tests\output\ShutdownTest.exe -Destination tests\output\h.ray.exe
& .\tests\output\ShutdownTest.exe
if($LASTEXITCODE){throw "Shutdown test failed"}
