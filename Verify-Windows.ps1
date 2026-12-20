$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet run --project Checks --configuration Release
if ($LASTEXITCODE -ne 0) {throw 'Portable checks failed'}
dotnet publish App/DeskPilot.csproj -c Release -r win-x64 --self-contained true -o publish
if ($LASTEXITCODE -ne 0) {throw 'Windows build failed'}
$process = Start-Process -FilePath "$PSScriptRoot/publish/DeskPilot.exe" -ArgumentList '--smoke-test' -PassThru
if (!$process.WaitForExit(45000)) { $process.Kill(); throw 'Native smoke test timed out' }
if ($process.ExitCode -ne 0) { if(Test-Path ./smoke-failure.txt){Get-Content ./smoke-failure.txt}; throw "Native smoke test exited with $($process.ExitCode)"}
Write-Output 'WPF startup, UI Automation inspection, screenshot, native edit, click, keyboard, readback, offline form and simulated computer provider loop passed.'
