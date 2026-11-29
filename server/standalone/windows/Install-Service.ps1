# Installs BoardHawk Server as a Windows service that starts with Windows.
# Right-click → Run with PowerShell (it asks for administrator rights). Data: C:\ProgramData\BoardHawk Server
$ErrorActionPreference = 'Stop'
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process powershell -Verb RunAs -ArgumentList "-ExecutionPolicy Bypass -File `"$PSCommandPath`""
    exit
}
$dest = Join-Path $env:ProgramFiles 'BoardHawk Server'
$data = Join-Path $env:ProgramData 'BoardHawk Server'
New-Item -ItemType Directory -Force $dest, $data | Out-Null
if (Get-Service BoardHawkServer -ErrorAction SilentlyContinue) { Stop-Service BoardHawkServer -Force; Start-Sleep 2 }
Copy-Item (Join-Path $PSScriptRoot 'BoardHawkServer.exe') $dest -Force
Copy-Item (Join-Path $PSScriptRoot 'wwwroot') $dest -Recurse -Force
$settings = Join-Path $dest 'appsettings.json'
if (-not (Test-Path $settings)) {
    @{ BoardHawk = @{ Port = 8486; DataFolder = $data } } | ConvertTo-Json | Set-Content $settings -Encoding UTF8
}
if (-not (Get-Service BoardHawkServer -ErrorAction SilentlyContinue)) {
    sc.exe create BoardHawkServer binPath= "`"$dest\BoardHawkServer.exe`"" start= delayed-auto DisplayName= "BoardHawk Server" | Out-Null
    sc.exe description BoardHawkServer "Sync server for the BoardHawk kanban app (web panel on port 8486)." | Out-Null
}
# Restart it if it stops unexpectedly (and when restarted from the web panel)
sc.exe failure BoardHawkServer reset= 86400 actions= restart/3000/restart/3000/restart/10000 | Out-Null
sc.exe failureflag BoardHawkServer 1 | Out-Null
if (-not (Get-NetFirewallRule -DisplayName 'BoardHawk Server' -ErrorAction SilentlyContinue)) {
    New-NetFirewallRule -DisplayName 'BoardHawk Server' -Direction Inbound -Protocol TCP -LocalPort 8486 -Action Allow -Profile Private,Domain | Out-Null
}
Start-Service BoardHawkServer
Write-Host "BoardHawk Server is installed and running. Opening the web panel..."
Start-Process 'http://localhost:8486'
