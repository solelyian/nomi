param([string]$App = (Join-Path $env:RUNNER_TEMP "Nomi installed"), [string]$Out = "artifacts")
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\windows-ui.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type -Namespace Nomi -Name Contrast -MemberDefinition @'
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct HIGHCONTRAST { public uint cbSize; public uint dwFlags; public System.IntPtr lpszDefaultScheme; }
[System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
public static extern bool SystemParametersInfo(uint action, uint size, ref HIGHCONTRAST value, uint flags);
'@
$A = [System.Windows.Automation.AutomationElement]
$T = [System.Windows.Automation.TreeScope]
$views = "NavToday", "NavBoard", "NavFocus", "NavNomi", "NavRoutines", "NavTranscript"
function Find($process, $id) {
    $condition = New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, $id)
    for ($i = 0; $i -lt 20; $i++) {
        $element = $A::FromHandle($process.MainWindowHandle).FindFirst($T::Descendants, $condition)
        if ($element) { return $element }
        Start-Sleep -Milliseconds 500
    }
    throw "$id not found"
}
function Unnamed($process) {
    $types = [System.Windows.Automation.ControlType]
    $interactive = @($types::Button, $types::CheckBox, $types::Edit, $types::ComboBox, $types::Hyperlink, $types::RadioButton, $types::Slider, $types::ToggleButton)
    $all = $A::FromHandle($process.MainWindowHandle).FindAll($T::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($element in $all) {
        $info = $element.Current
        if ($interactive -contains $info.ControlType -and !$info.IsOffscreen -and [string]::IsNullOrWhiteSpace($info.Name)) {
            "$($info.ControlType.ProgrammaticName) $($info.AutomationId) at $($info.BoundingRectangle)"
        }
    }
}
function Set-HighContrast([bool]$on) {
    $value = New-Object Nomi.Contrast+HIGHCONTRAST
    $value.cbSize = [System.Runtime.InteropServices.Marshal]::SizeOf($value)
    $value.dwFlags = if ($on) { 1 } else { 0 }
    $value.lpszDefaultScheme = [System.Runtime.InteropServices.Marshal]::StringToHGlobalUni("High Contrast Black")
    if (![Nomi.Contrast]::SystemParametersInfo(0x43, $value.cbSize, [ref]$value, 3)) { throw "High contrast could not be switched." }
}
$app = (Resolve-Path $App).Path
$logs = Join-Path $env:LOCALAPPDATA "Nyne\Nomi\logs"
New-Item -ItemType Directory -Force $Out | Out-Null
$profile = Join-Path $env:LOCALAPPDATA "Nyne\Nomi\profile.json"
New-Item -ItemType Directory -Force -Path (Split-Path $profile) | Out-Null
$failures = @()
foreach ($mode in "reduced", "contrast") {
    [System.IO.File]::WriteAllText($profile, '{"Onboarded":true,"CheckUpdates":false,"Motion":"reduced","TourShown":true}')
    if ($mode -eq "contrast") { Set-HighContrast $true; Start-Sleep -Seconds 3 }
    $process = $null
    try {
        $process = Launch $app $logs
        foreach ($view in $views) {
            (Find $process $view).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
            Start-Sleep -Seconds 2
            $missing = @(Unnamed $process)
            if ($missing.Count -gt 0) { $failures += $missing | ForEach-Object { "${mode}/${view}: $_" } }
            Capture $process (Join-Path $Out "a11y-$mode-$($view.Substring(3).ToLower()).png")
        }
        (Find $process "NavToday").SetFocus()
        $seen = @{}
        for ($i = 0; $i -lt 12; $i++) {
            [System.Windows.Forms.SendKeys]::SendWait("{TAB}")
            Start-Sleep -Milliseconds 300
            $focused = $A::FocusedElement.Current
            if ([string]::IsNullOrWhiteSpace($focused.Name)) { $failures += "${mode}: Tab stop $i ($($focused.ControlType.ProgrammaticName) $($focused.AutomationId)) has no name" }
            $seen[$focused.Name + $focused.AutomationId] = $true
        }
        if ($seen.Count -lt 6) { $failures += "${mode}: Tab reached only $($seen.Count) distinct elements" }
    }
    finally {
        if ($process) { Stop-Process -Id $process.Id -Force }
        if ($mode -eq "contrast") { Set-HighContrast $false }
    }
}
if ($failures.Count -gt 0) { $failures | ForEach-Object { Write-Host $_ }; throw "$($failures.Count) accessibility failures." }
Write-Host "Every interactive element on 6 views has a name for Narrator, Tab moves through named stops, with reduced motion and with high contrast."
