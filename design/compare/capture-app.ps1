param([string]$App = "artifacts/Nomi-win-x64", [string]$Out = "design/compare/app", [string[]]$Sizes = @("1600x900", "1280x800", "1128x752"), [string[]]$Views = @("today", "board", "nomi"), [switch]$Demo)
$ErrorActionPreference = "Stop"
$Sizes = $Sizes -split ","
$Views = $Views -split ","
. "$PSScriptRoot\..\..\checks\windows-ui.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type -Namespace Nomi -Name Size -MemberDefinition '[DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int ht, bool r);'
$A = [System.Windows.Automation.AutomationElement]
function Nav($process, $id) {
    $condition = New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, $id)
    for ($i = 0; $i -lt 20; $i++) {
        if ($process.HasExited) { throw "Nomi exited: $($process.ExitCode)" }
        $element = $A::FromHandle($process.MainWindowHandle).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($element) { $element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); return }
        Start-Sleep -Milliseconds 500
    }
    throw "$id not found"
}
$app = (Resolve-Path $App).Path
$logs = Join-Path $env:LOCALAPPDATA "Nyne\Nomi\logs"
New-Item -ItemType Directory -Force $Out | Out-Null
Write-Host "Screen: $([System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Size)"
Set-NomiOnboarded
if ($Demo) {
    $day = (Get-Date).Date
    function At($hours) { return $day.AddHours($hours).ToString("yyyy-MM-ddTHH:mm:sszzz") }
    $seed = @(
        @{ Title = "Trier les courriels"; Column = "done"; Estimate = 30; SpentSeconds = 1800; Completed = (At 9); Created = (At 8) },
        @{ Title = "Rédiger la note de synthèse"; Column = "done"; Estimate = 90; SpentSeconds = 5400; Completed = (At 10.5); Created = (At 8) },
        @{ Title = "Relire le dossier Red Dot"; Column = "doing"; Estimate = 75; Due = (At 12.25); Order = 1; Created = (At 8) },
        @{ Title = "Retour de Léa sur la note"; Column = "review"; Estimate = 15; Order = 2; Created = (At 8) },
        @{ Title = "Préparer l'atelier"; Column = "todo"; Estimate = 45; Due = (At 13.25); Order = 3; Created = (At 8) },
        @{ Title = "Corriger les maquettes"; Column = "todo"; Estimate = 75; Order = 4; Created = (At 8) },
        @{ Title = "Plan de la semaine"; Column = "todo"; Estimate = 90; Due = (At 41.5); Order = 5; Created = (At 8) }
    ) | ConvertTo-Json
    Write-NomiFile (Join-Path $env:LOCALAPPDATA "Nyne\Nomi\tasks.json") $seed (Resolve-Path $App).Path
}
$personalize = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"
foreach ($theme in "light", "dark") {
    Set-ItemProperty -Path $personalize -Name AppsUseLightTheme -Value ([int]($theme -eq "light")) -Type DWord
    $process = Launch $app $logs
    try {
        foreach ($size in $Sizes) {
            $w, $h = $size -split "x" | ForEach-Object { [int]$_ }
            [void][Nomi.Size]::MoveWindow($process.MainWindowHandle, 0, 0, $w, $h, $true)
            foreach ($view in $Views) {
                Nav $process ("Nav" + $view.Substring(0, 1).ToUpper() + $view.Substring(1))
                Start-Sleep -Seconds 2
                Capture $process (Join-Path $Out "$size-$theme-$view.png")
            }
        }
    }
    finally { Stop-Process -Id $process.Id -Force }
}
