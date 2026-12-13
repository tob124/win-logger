$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$work=Join-Path $root 'bin\checks'
New-Item -ItemType Directory -Force -Path $work | Out-Null
Copy-Item -Path "$root\*.cs","$root\build.ps1" -Destination $work
Push-Location $work
try {
    .\build.ps1
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /r:System.Web.Extensions.dll /resource:Shiji.ico /out:check.exe Shiji.cs Hours.cs Trial.cs HourChecks.cs Store.cs EdgeLink.cs Review.cs Readability.cs Resident.cs Desktop.cs StartupRegistration.cs
    if ($LASTEXITCODE) {throw 'Test compilation failed'}
    .\check.exe test
    if ($LASTEXITCODE) {throw 'Regression tests failed'}
    node "$root\tests\edge.test.cjs" ".\时迹.exe"
    if ($LASTEXITCODE) {throw 'Extension tests failed'}
} finally {Pop-Location}
