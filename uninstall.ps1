<#
.SYNOPSIS
    Removes QuickChat for WhatsApp from Command Palette.
.DESCRIPTION
    Your contacts folder (Documents\QuickChat) is left in place; delete it yourself if you no longer need it.
#>
$ErrorActionPreference = 'Stop'
$package = Get-AppxPackage -Name 'QuickChatForWhatsApp' -ErrorAction SilentlyContinue
if ($package) {
    $package | Remove-AppxPackage
    Write-Host 'QuickChat removed.' -ForegroundColor Green
}
else {
    Write-Host 'QuickChat is not installed.'
}
