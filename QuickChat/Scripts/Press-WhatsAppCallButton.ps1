<#
.SYNOPSIS
    Presses WhatsApp Desktop's voice or video call button, but only in the expected chat.

.DESCRIPTION
    QuickChat starts this script right after it opens a chat with a whatsapp://send link.
    WhatsApp has no link that starts a call, so the script uses Windows UI Automation
    (the same interface screen readers use) to:

      1. find the WhatsApp Desktop window,
      2. wait until the chat header shows the expected contact name or phone number,
      3. find the call button on that same header row, to the right of the name,
      4. press it.

    If any check fails it presses nothing, so it cannot call the wrong person.
    It never types, clicks with the mouse or reads messages.

    Exit codes: 0 pressed, 1 error, 2 WhatsApp window not found,
                3 the contact's chat did not appear, 4 call button not found.

.NOTES
    Part of QuickChat for WhatsApp (MIT license). Runs in Windows PowerShell 5.1.
#>
param(
    [Parameter(Mandatory = $true)][string]$ContactNameB64,
    [Parameter(Mandatory = $true)][string]$PhoneDigits,
    [Parameter(Mandatory = $true)][string]$ButtonLabelsB64,
    [string]$MenuLabels = 'Call',
    [int]$TimeoutSeconds = 12
)

$ErrorActionPreference = 'Stop'

try {
    Add-Type -AssemblyName UIAutomationClient
    Add-Type -AssemblyName UIAutomationTypes
    Add-Type -AssemblyName WindowsBase
}
catch {
    exit 1
}

function Normalize-Text([string]$Text) {
    if ($null -eq $Text) { return '' }
    # WhatsApp wraps names and numbers in invisible direction marks; remove them.
    $Text = [regex]::Replace($Text, '[​-‏‪-‮⁠-⁩﻿]', '')
    $Text = [regex]::Replace($Text, '\s+', ' ')
    return $Text.Trim().ToLowerInvariant()
}

function Get-Digits([string]$Text) {
    if ($null -eq $Text) { return '' }
    return ($Text -replace '[^0-9]', '')
}

$utf8 = [System.Text.Encoding]::UTF8
$contactName = Normalize-Text ($utf8.GetString([Convert]::FromBase64String($ContactNameB64)))
$buttonLabels = @($utf8.GetString([Convert]::FromBase64String($ButtonLabelsB64)).Split('|') | ForEach-Object { Normalize-Text $_ } | Where-Object { $_ })
$menuLabels = @($MenuLabels.Split('|') | ForEach-Object { Normalize-Text $_ } | Where-Object { $_ })
$PhoneDigits = Get-Digits $PhoneDigits
$last10 = if ($PhoneDigits.Length -gt 10) { $PhoneDigits.Substring($PhoneDigits.Length - 10) } else { $PhoneDigits }

if ($buttonLabels.Count -eq 0 -or $PhoneDigits.Length -lt 8) { exit 1 }

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$AnyCondition = [System.Windows.Automation.Condition]::TrueCondition
$InvokePatternId = [System.Windows.Automation.InvokePattern]::Pattern

function Test-IsContact([string]$Name) {
    $n = Normalize-Text $Name
    if (-not $n) { return $false }
    if ($contactName -and $n -eq $contactName) { return $true }
    $d = Get-Digits $Name
    # Unsaved contacts show as a phone number, formatted in many ways.
    return ($d.Length -ge 10 -and $d.Length -le 15 -and $d.EndsWith($last10))
}

function Test-Label([string]$Name, [string[]]$Labels, [bool]$AllowContains) {
    $n = Normalize-Text $Name
    if (-not $n) { return $false }
    foreach ($label in $Labels) {
        if ($n -eq $label -or $n.StartsWith("$label ") -or $n.StartsWith("$label(") -or $n.StartsWith("$label,")) { return $true }
        if ($AllowContains -and $n.Contains($label)) { return $true }
    }
    return $false
}

function Get-WhatsAppWindow {
    foreach ($w in $AE::RootElement.FindAll($Scope::Children, $AnyCondition)) {
        try {
            if ($w.Current.Name -notmatch 'WhatsApp') { continue }
            $proc = Get-Process -Id $w.Current.ProcessId -ErrorAction SilentlyContinue
            # Excludes browser tabs titled "WhatsApp"; ApplicationFrameHost hosts the older Store app.
            if ($proc -and $proc.ProcessName -match 'WhatsApp|ApplicationFrameHost') { return $w }
        }
        catch { }
    }
    return $null
}

# Reads name, position and visibility of every element in one cross-process call.
function Get-Elements($Root) {
    $cache = New-Object System.Windows.Automation.CacheRequest
    $cache.Add($AE::NameProperty)
    $cache.Add($AE::BoundingRectangleProperty)
    $cache.Add($AE::IsOffscreenProperty)
    $cache.Add($AE::IsInvokePatternAvailableProperty)
    $activation = $cache.Activate()
    try {
        $found = $Root.FindAll($Scope::Descendants, $AnyCondition)
    }
    finally {
        $activation.Dispose()
    }

    $items = New-Object System.Collections.Generic.List[object]
    foreach ($el in $found) {
        try {
            $name = $el.Cached.Name
            if ([string]::IsNullOrWhiteSpace($name) -or $el.Cached.IsOffscreen) { continue }
            $rect = $el.Cached.BoundingRectangle
            if ($rect.IsEmpty -or $rect.Width -le 0) { continue }
            $items.Add([pscustomobject]@{
                    Element   = $el
                    Name      = $name
                    X         = $rect.X
                    Y         = $rect.Y
                    Height    = $rect.Height
                    CenterY   = $rect.Y + $rect.Height / 2
                    Invokable = [bool]$el.GetCachedPropertyValue($AE::IsInvokePatternAvailableProperty)
                })
        }
        catch { }
    }
    return $items
}

function Invoke-Element($Item) {
    try {
        $pattern = $Item.Element.GetCurrentPattern($InvokePatternId)
        $pattern.Invoke()
        return $true
    }
    catch {
        return $false
    }
}

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$sawWindow = $false
$sawChat = $false
$menuOpened = $false

while ((Get-Date) -lt $deadline) {
    $window = Get-WhatsAppWindow
    if ($null -eq $window) {
        Start-Sleep -Milliseconds 500
        continue
    }
    $sawWindow = $true

    $winRect = $window.Current.BoundingRectangle
    $headerLimit = $winRect.Y + [Math]::Max(200, $winRect.Height * 0.4)
    $items = Get-Elements $window

    # The chat header is near the top of the window; message text further down is ignored.
    $names = @($items | Where-Object { $_.Y -le $headerLimit -and (Test-IsContact $_.Name) } | Sort-Object Y)

    foreach ($nameItem in $names) {
        $tolerance = [Math]::Max(30, $nameItem.Height * 1.5)
        $sameRow = @($items | Where-Object { $_.Invokable -and $_.X -gt $nameItem.X -and [Math]::Abs($_.CenterY - $nameItem.CenterY) -le $tolerance })
        if ($sameRow.Count -eq 0) { continue }
        $sawChat = $true

        $button = $sameRow | Where-Object { Test-Label $_.Name $buttonLabels $true } | Select-Object -First 1
        if ($button) {
            if (Invoke-Element $button) { exit 0 }
            continue
        }

        # Some WhatsApp versions show one "Call" button that opens a voice/video menu.
        if (-not $menuOpened) {
            $menu = $sameRow | Where-Object { Test-Label $_.Name $menuLabels $false } | Select-Object -First 1
            if ($menu -and (Invoke-Element $menu)) {
                $menuOpened = $true
                Start-Sleep -Milliseconds 700
                $choice = Get-Elements $window | Where-Object { $_.Invokable -and (Test-Label $_.Name $buttonLabels $false) } | Select-Object -First 1
                if ($choice -and (Invoke-Element $choice)) { exit 0 }
            }
        }
    }

    Start-Sleep -Milliseconds 600
}

if (-not $sawWindow) { exit 2 }
if (-not $sawChat) { exit 3 }
exit 4
