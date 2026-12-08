<#
.SYNOPSIS
    Builds QuickChat for WhatsApp and installs it into PowerToys Command Palette.

.DESCRIPTION
    Run from the repository folder in PowerShell:

        powershell -ExecutionPolicy Bypass -File .\install.ps1

    What it does:
      1. Checks that Windows Developer Mode is on (needed to install a locally built app package).
      2. Checks for the .NET 10 SDK and offers to install it with winget.
      3. Builds the extension for your PC (x64 or ARM64).
      4. Registers the built package with Windows, which makes Command Palette load it.
      5. Creates Documents\QuickChat, where you put your exported contacts.

    Run it again after pulling updates. Remove with .\uninstall.ps1.
#>
[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$repo = $PSScriptRoot
$project = Join-Path $repo 'QuickChat\QuickChat.csproj'
$packageName = 'QuickChatForWhatsApp'

function Write-Step([string]$Text) { Write-Host "`n==> $Text" -ForegroundColor Cyan }

# 1. Developer Mode
Write-Step 'Checking Developer Mode'
$devMode = Get-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock' -Name AllowDevelopmentWithoutDevLicense -ErrorAction SilentlyContinue
if (-not $devMode -or $devMode.AllowDevelopmentWithoutDevLicense -ne 1) {
    Write-Host 'Developer Mode is off. Windows needs it to install an app you built yourself.' -ForegroundColor Yellow
    Write-Host 'Opening Settings: turn on "Developer Mode", then run this script again.'
    Start-Process 'ms-settings:developers'
    exit 1
}
Write-Host 'Developer Mode is on.'

# 2. .NET 10 SDK
Write-Step 'Checking the .NET 10 SDK'
$hasSdk = $false
if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    $hasSdk = [bool](& dotnet --list-sdks 2>$null | Where-Object { $_ -match '^10\.' })
}
if (-not $hasSdk) {
    Write-Host '.NET 10 SDK not found.' -ForegroundColor Yellow
    if (Get-Command winget -ErrorAction SilentlyContinue) {
        $answer = Read-Host 'Install it now with winget? (y/n)'
        if ($answer -match '^[yY]') {
            winget install --id Microsoft.DotNet.SDK.10 --exact --accept-source-agreements --accept-package-agreements
            Write-Host 'Installed. Close this window, open a new PowerShell and run install.ps1 again.' -ForegroundColor Green
            exit 0
        }
    }
    Write-Host 'Install the .NET 10 SDK from https://dotnet.microsoft.com/download and run this script again.'
    exit 1
}
Write-Host 'Found .NET 10 SDK.'

# 3. Build
$platform = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'ARM64' } else { 'x64' }
$rid = if ($platform -eq 'ARM64') { 'win-arm64' } else { 'win-x64' }
Write-Step "Building QuickChat ($Configuration, $platform)"
& dotnet build $project -c $Configuration -p:Platform=$platform -p:RuntimeIdentifier=$rid -p:SelfContained=true
if ($LASTEXITCODE -ne 0) { throw 'Build failed. See the errors above.' }

$manifest = Get-ChildItem -Path (Join-Path $repo "QuickChat\bin\$platform\$Configuration") -Recurse -Filter 'AppxManifest.xml' |
    Where-Object { $_.FullName -notmatch '\\AppX\\' } |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1
if (-not $manifest) { throw 'Build finished but AppxManifest.xml was not found in the output folder.' }

# 4. Register with Windows
Write-Step 'Installing the extension'
try {
    # Updates an existing install in place, which keeps your QuickChat settings.
    Add-AppxPackage -Register $manifest.FullName -ForceApplicationShutdown
}
catch {
    $existing = Get-AppxPackage -Name $packageName -ErrorAction SilentlyContinue
    if (-not $existing) { throw }
    Write-Host 'Updating in place failed; removing the previous version and installing again (settings are reset).' -ForegroundColor Yellow
    $existing | Remove-AppxPackage
    Add-AppxPackage -Register $manifest.FullName -ForceApplicationShutdown
}
Write-Host 'Installed.' -ForegroundColor Green

# 5. Contacts folder
$contacts = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'QuickChat'
New-Item -ItemType Directory -Force -Path $contacts | Out-Null
$hasContacts = Get-ChildItem -Path $contacts -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -in '.vcf', '.csv', '.vcard' }

# Ask Command Palette to reload extensions (works if "Enable external reload" is on in its settings).
try { Start-Process 'x-cmdpal://reload' -ErrorAction Stop } catch { }

Write-Step 'Done'
Write-Host "1. Open Command Palette (Win+Alt+Space). If QuickChat doesn't show up, type 'reload' and choose 'Reload Command Palette extensions'."
if (-not $hasContacts) {
    Write-Host "2. Export your contacts (contacts.google.com -> Export -> vCard) and save the file in:"
    Write-Host "   $contacts" -ForegroundColor Yellow
    Start-Process $contacts
}
else {
    Write-Host "2. Contacts folder: $contacts"
}
Write-Host '3. Type a name in Command Palette. Enter opens the WhatsApp chat; Ctrl+K shows voice and video call.'
