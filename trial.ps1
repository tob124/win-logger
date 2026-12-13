$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -ItemType Directory -Force -Path bin\trial | Out-Null
& $csc /nologo /out:bin\icon.exe MakeIcon.cs
if($LASTEXITCODE){throw "icon build"}
& .\bin\icon.exe
if($LASTEXITCODE){throw "icon creation"}
& $csc /nologo /platform:x64 /define:TRIAL /r:System.Web.Extensions.dll /target:winexe /optimize+ /win32icon:Shiji.ico /resource:Shiji.ico /out:bin\trial\WinLogger-Hours.exe Shiji.cs Hours.cs Trial.cs HourChecks.cs Store.cs EdgeLink.cs Review.cs Readability.cs Resident.cs Desktop.cs StartupRegistration.cs
if($LASTEXITCODE){throw "trial build"}
$exe=(Resolve-Path bin\trial\WinLogger-Hours.exe).Path
$run=[guid]::NewGuid().ToString('N')
$work=New-Item -ItemType Directory -Path "bin\trial\test-$run"
foreach($mode in '--verify','--restart'){
 $p=Start-Process -FilePath $exe -ArgumentList $mode,$run -WorkingDirectory $work.FullName -WindowStyle Hidden -PassThru
 if(!$p.WaitForExit(12000)){throw "Trial verification timeout"}
 if($p.ExitCode){Get-Content (Join-Path $work.FullName 'failure.txt');throw "Trial verification failed"}
}
Get-Content (Join-Path $work.FullName 'entry.ok'),(Join-Path $work.FullName 'restart.ok')
$work.FullName
Copy-Item -LiteralPath docs\hourly-trial.txt -Destination bin\trial\使用说明.txt
Compress-Archive -LiteralPath $exe,bin\trial\使用说明.txt -DestinationPath bin\WinLogger-Hours-Trial.zip -Force
Expand-Archive -LiteralPath bin\WinLogger-Hours-Trial.zip -DestinationPath (Join-Path $work.FullName 'unpacked')
if((Get-FileHash $exe).Hash -ne (Get-FileHash (Join-Path $work.FullName 'unpacked\WinLogger-Hours.exe')).Hash){throw "Archive mismatch"}
