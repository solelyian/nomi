$ErrorActionPreference = "Stop"
. "$PSScriptRoot\windows-ui.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]::Descendants
function ById($root, $id) {
    $root.FindFirst($Scope, (New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, $id)))
}
function ByName($root, $name) {
    $named = New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, $name)
    $item = New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)
    $root.FindFirst($Scope, (New-Object System.Windows.Automation.AndCondition($named, $item)))
}
function Await($find, $what) {
    $deadline = (Get-Date).AddSeconds(20)
    do {
        $element = & $find
        if ($element) { return $element }
        Start-Sleep -Milliseconds 500
    } while ((Get-Date) -lt $deadline)
    throw "Timed out waiting for $what"
}
function Press($element) {
    $pattern = $null
    if ($element.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$pattern)) { $pattern.Invoke(); return }
    if ($element.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$pattern)) { $pattern.Toggle(); return }
    $patterns = ($element.GetSupportedPatterns() | ForEach-Object { $_.ProgrammaticName }) -join ", "
    throw "$($element.Current.Name) [$($element.Current.ControlType.ProgrammaticName)] supports: $patterns"
}
$app = Join-Path $env:RUNNER_TEMP "Nomi installed"
$logs = Join-Path $env:LOCALAPPDATA "Nyne\Nomi\logs"
$content = Join-Path $PSScriptRoot "..\content"
$languages = @(
    @{ Code = "es"; Name = "Español (España)" }, @{ Code = "es-419"; Name = "Español (Latinoamérica)" },
    @{ Code = "de"; Name = "Deutsch" }, @{ Code = "it"; Name = "Italiano" },
    @{ Code = "pt-PT"; Name = "Português (Portugal)" }, @{ Code = "pt-BR"; Name = "Português (Brasil)" },
    @{ Code = "zh-Hans"; Name = "中文（简体）" }, @{ Code = "zh-Hant"; Name = "中文（繁體）" },
    @{ Code = "ko"; Name = "한국어" }, @{ Code = "ja"; Name = "日本語" },
    @{ Code = "fi"; Name = "Suomi" }, @{ Code = "nb"; Name = "Norsk bokmål" },
    @{ Code = "ar"; Name = "العربية" }, @{ Code = "fr"; Name = "Français" }
)
Set-NomiOnboarded
$process = Launch $app $logs
try {
    $window = $A::FromHandle($process.MainWindowHandle)
    foreach ($language in $languages) {
        $labels = (Get-Content (Join-Path $content "$($language.Code).json") -Raw -Encoding UTF8 | ConvertFrom-Json).labels
        Press (Await { ById $window "NavSettings" } "NavSettings")
        for ($attempt = 1; ; $attempt++) {
            try {
                $select = Await { ById $window "LanguageSetting" } "LanguageSetting"
                $select.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
                $list = $select.GetCurrentPattern([System.Windows.Automation.ItemContainerPattern]::Pattern)
                $item = Await { $list.FindItemByProperty($null, $A::NameProperty, $language.Name) } $language.Name
                $virtual = $null
                if ($item.TryGetCurrentPattern([System.Windows.Automation.VirtualizedItemPattern]::Pattern, [ref]$virtual)) {
                    $virtual.Realize()
                    $item = Await { $list.FindItemByProperty($null, $A::NameProperty, $language.Name) } $language.Name
                }
                $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
                break
            }
            catch {
                if ($attempt -ge 5) { throw }
                Write-Host "Retrying $($language.Code) after: $($_.Exception.Message)"
                Start-Sleep -Milliseconds 800
            }
        }
        $today = Await { $nav = ById $window "NavToday"; if ($nav -and $nav.Current.Name -like "*$($labels.today)*") { $nav } } "NavToday in $($language.Code)"
        Start-Sleep -Milliseconds 800
        if ($language.Code -ne "fr") { Capture $process "artifacts/ui-lang-$($language.Code).png" }
        if ($process.HasExited) { throw "Application exited after switching to $($language.Code)" }
        Write-Host "$($language.Code): navigation reads '$($today.Current.Name)'"
    }
    Write-Host "All languages switch live and render the Today view."
}
finally { if (!$process.HasExited) { Stop-Process -Id $process.Id -Force } }
