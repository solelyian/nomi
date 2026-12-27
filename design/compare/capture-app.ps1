param([string]$App = "artifacts/Nomi-win-x64", [string]$Out = "design/compare/app", [string[]]$Sizes = @("1600x900", "1280x800", "1128x752"), [string[]]$Views = @("today", "board", "nomi"), [switch]$Demo, [string]$Browser = "C:\devin\chrome\chrome-win64\chrome.exe")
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
    $day = [datetime]"2026-11-30"
    $env:NOMI_CLOCK = "2026-11-30T11:30:00"
    function At($hours) { return $day.AddHours($hours).ToString("yyyy-MM-ddTHH:mm:sszzz") }
    $folder = Join-Path $env:LOCALAPPDATA "Nyne\Nomi"
    $ics = Join-Path $folder "demo-agenda.ics"
    $calendar = @(
        "BEGIN:VCALENDAR", "VERSION:2.0",
        "BEGIN:VEVENT", "UID:demo-m1", "DTSTART:20261130T103000", "DTEND:20261130T110000", "SUMMARY:Point équipe", "END:VEVENT",
        "BEGIN:VEVENT", "UID:demo-m2", "DTSTART:20261130T140000", "DTEND:20261130T150000", "SUMMARY:Atelier design", "END:VEVENT",
        "END:VCALENDAR"
    ) -join "`r`n"
    [System.IO.File]::WriteAllText($ics, $calendar)
    Write-NomiFile (Join-Path $folder "agenda.ics") $calendar $app
    $profile = @{ Onboarded = $true; CheckUpdates = $false; Name = "Ian"; Numbers = "figures"; DayStart = "08:30:00"; LunchStart = "12:15:00"; LunchEnd = "13:15:00"; DayEnd = "17:30:00"; AgendaSource = $ics; Muted = @("split", "due") } | ConvertTo-Json
    [System.IO.File]::WriteAllText((Join-Path $folder "profile.json"), $profile)
    $seed = @(
        @{ Title = "Trier les courriels"; Column = "done"; Estimate = 30; SpentSeconds = 1800; Order = 7; Completed = (At 9); Created = (At 8); Space = "Boîte de réception" },
        @{ Title = "Rédiger la note de synthèse"; Column = "done"; Estimate = 90; SpentSeconds = 5400; Order = 6; Completed = (At 10.5); Created = (At 8); Space = "Client Atelier Lumen" },
        @{ Title = "Relire le dossier Red Dot"; Column = "doing"; Estimate = 75; RunningSince = (At 11); Due = (At 12.25); Order = 1; Created = (At 8); Space = "Red Dot 2027" },
        @{ Title = "Retour de Léa sur la note"; Column = "review"; Estimate = 0; Due = (At 89.5); Order = 2; Created = (At 8); Space = "Client Atelier Lumen" },
        @{ Title = "Préparer l'atelier"; Column = "todo"; Estimate = 45; Due = (At 13.25); Order = 4; Created = (At 8); Space = "Atelier design" },
        @{ Title = "Corriger les maquettes"; Column = "todo"; Estimate = 75; Due = (At 17.5); Order = 3; Created = (At 8); Space = "Nomi" },
        @{ Title = "Plan de la semaine"; Column = "todo"; Estimate = 90; Order = 5; Created = (At 8); Space = "Organisation" }
    ) | ConvertTo-Json
    Write-NomiFile (Join-Path $folder "tasks.json") $seed $app
    $routineSeed = @(
        @{ Name = "Début de journée"; Trigger = "day-start"; Days = @(1, 2, 3, 4, 5); Steps = @(@{ Title = "ouvrir l'agenda"; Minutes = 5 }, @{ Title = "trier les courriels"; Minutes = 15 }); Enabled = $true; Created = (At -72) },
        @{ Name = "Après une réunion"; Trigger = "after-meeting"; Days = @(1, 2, 3, 4, 5); Steps = @(@{ Title = "résumer la transcription"; Minutes = 10 }, @{ Title = "proposer les tâches"; Minutes = 5 }); Enabled = $true; Created = (At -48) },
        @{ Name = "Fin de semaine"; Trigger = "day-end"; Days = @(5); Steps = @(@{ Title = "bilan de la semaine"; Minutes = 20 }, @{ Title = "préparer lundi"; Minutes = 15 }); Enabled = $false; Created = (At -24) }
    ) | ConvertTo-Json -Depth 4
    Write-NomiFile (Join-Path $folder "routines.json") $routineSeed $app
    $answer = "Il vous reste 11 h 30 de travail libre cette semaine, pauses comprises. Le jeudi est le jour le plus dégagé : 4 h d'un seul tenant."
    $certificate = @{ Engine = "exact"; Steps = @(); Grounding = "agenda"; Verifier = "independent"; Status = "verified" } | ConvertTo-Json -Compress
    function Thread($id, $title, $hours, $question, $reply) {
        return @{ Id = $id; Title = $title; Created = (At $hours); Updated = (At $hours); Items = @(
            @{ Role = "user"; Text = $question; Time = (At $hours) },
            @{ Role = "nomi"; Text = $reply; Time = (At $hours); Model = "Qwen3 8B"; Level = "applied" }) }
    }
    $free = Thread "demo-free" "Heures libres cette semaine" -38 "Combien d'heures de travail libre me reste-t-il cette semaine, si je garde une heure de pause par jour ?" $answer
    $free.Items[1].Steps = @("understood", "calculate", "check")
    $free.Items[1].Calculation = @("Travail = 5 j × 8 h = 40 h 00", "Pauses = 5 j × 1 h = 5 h 00", "Réunions = 23 h 30", "Libre = 40 h 00 − 5 h 00 − 23 h 30 = 11 h 30")
    $free.Items[1].Verified = $true
    $free.Items[1].Certificate = $certificate
    $free.Items[1].Seconds = 3.2
    $chats = @(
        $free,
        (Thread "demo-lumen" "Résumé de la note Lumen" -62 "Résume la note Lumen." "La note propose trois pistes pour l'atelier."),
        (Thread "demo-workshop" "Plan pour l'atelier" -86 "Prépare un plan pour l'atelier." "Voici un plan en quatre temps."),
        (Thread "demo-impact" "Relire la section Impact" -110 "Relis la section Impact." "La section est claire ; deux phrases sont trop longues.")
    ) | ConvertTo-Json -Depth 6
    Write-NomiFile (Join-Path $folder "conversations.json") $chats $app
}
$sharedProfile = Join-Path $env:TEMP "nomi-shared-window"
if ($Demo -and ($Views -match "^focus") -and (Test-Path $Browser)) {
    $page = [Uri](Resolve-Path (Join-Path $PSScriptRoot "shared-window.html")).Path
    Start-Process $Browser -ArgumentList "--kiosk", "--test-type", "--disable-infobars", "--no-first-run", "--no-default-browser-check", "--user-data-dir=$sharedProfile", $page.AbsoluteUri | Out-Null
    Start-Sleep -Seconds 4
}
$personalize = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"
foreach ($theme in "light", "dark") {
    Set-ItemProperty -Path $personalize -Name AppsUseLightTheme -Value ([int]($theme -eq "light")) -Type DWord
    $process = Launch $app $logs
    try {
        $dismissed = $false
        $calling = $false
        foreach ($size in $Sizes) {
            $w, $h = $size -split "x" | ForEach-Object { [int]$_ }
            [void][Nomi.Size]::MoveWindow($process.MainWindowHandle, 0, 0, $w, $h, $true)
            $rect = New-Object Nomi.Native+RECT; $frame = New-Object Nomi.Native+RECT
            [void][Nomi.Native]::GetWindowRect($process.MainWindowHandle, [ref]$rect)
            if ([Nomi.Native]::DwmGetWindowAttribute($process.MainWindowHandle, 9, [ref]$frame, 16) -eq 0) {
                $extraW = ($rect.Right - $rect.Left) - ($frame.Right - $frame.Left)
                $extraH = ($rect.Bottom - $rect.Top) - ($frame.Bottom - $frame.Top)
                [void][Nomi.Size]::MoveWindow($process.MainWindowHandle, $rect.Left - $frame.Left, $rect.Top - $frame.Top, $w + 2 + $extraW, $h + 2 + $extraH, $true)
            }
            foreach ($view in $Views) {
                $base, $state = $view -split "-", 2
                if ($base -eq "welcome") { Nav $process "NavSettings"; Start-Sleep -Seconds 1; Nav $process "ReplayOnboarding" }
                else { Nav $process $(if ($base -eq "transcription") { "NavTranscript" } else { "Nav" + $base.Substring(0, 1).ToUpper() + $base.Substring(1) }) }
                Start-Sleep -Seconds 2
                if ($state -eq "call" -and -not $calling) {
                    Nav $process "FocusStart"
                    $captions = New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, "CallCaptions")
                    for ($i = 0; $i -lt 180 -and -not $A::FromHandle($process.MainWindowHandle).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $captions); $i++) { Start-Sleep -Seconds 1 }
                    $calling = $true
                    Start-Sleep -Seconds 20
                }
                if ($view -eq "nomi" -and -not $dismissed) {
                    $condition = New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, "NomiModelLater")
                    $seen = $false
                    for ($i = 0; $i -lt 16; $i++) {
                        $later = $A::FromHandle($process.MainWindowHandle).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
                        if ($later) { Write-Host "Dismissing resources at $size $theme"; $seen = $true; $dismissed = $true; $later.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Seconds 1 }
                        elseif ($seen -or $i -ge 14) { break }
                        else { Start-Sleep -Milliseconds 500 }
                    }
                }
                $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
                [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point(($screen.Width - 1), ($screen.Height - 1))
                Start-Sleep -Milliseconds 300
                Capture $process (Join-Path $Out "$size-$theme-$view.png") 1
            }
        }
    }
    finally { Stop-Process -Id $process.Id -Force }
}
Get-CimInstance Win32_Process -Filter "Name = 'chrome.exe'" | Where-Object { $_.CommandLine -like "*nomi-shared-window*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
