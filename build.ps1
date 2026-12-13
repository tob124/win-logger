$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /out:$env:TEMP\ShijiIconGen.exe MakeIcon.cs
if ($LASTEXITCODE) {throw 'Icon build failed'}
& "$env:TEMP\ShijiIconGen.exe"
if ($LASTEXITCODE) {throw 'Icon creation failed'}
& $csc /nologo /platform:x64 /r:System.Web.Extensions.dll /target:winexe /optimize+ /win32icon:Shiji.ico /resource:Shiji.ico /out:时迹.exe Shiji.cs Hours.cs Trial.cs HourChecks.cs Store.cs EdgeLink.cs Review.cs Readability.cs Resident.cs Desktop.cs StartupRegistration.cs
if ($LASTEXITCODE) {throw 'Build failed'}
