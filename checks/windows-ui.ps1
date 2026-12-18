Add-Type -AssemblyName System.Drawing
Add-Type -Namespace Nomi -Name Native -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool PrintWindow(System.IntPtr hwnd, System.IntPtr hdc, uint flags);
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool GetWindowRect(System.IntPtr hwnd, out RECT rect);
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool SetForegroundWindow(System.IntPtr hwnd);
[System.Runtime.InteropServices.DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(System.IntPtr hwnd, int attribute, out RECT rect, int size);
public struct RECT { public int Left, Top, Right, Bottom; }
'@
function Capture($process, $path, [int]$inset = 0) {
    try {
        $process.Refresh()
        $rect = New-Object Nomi.Native+RECT
        [void][Nomi.Native]::GetWindowRect($process.MainWindowHandle, [ref]$rect)
        $frame = $rect
        if ([Nomi.Native]::DwmGetWindowAttribute($process.MainWindowHandle, 9, [ref]$frame, 16) -ne 0) { $frame = $rect }
        $full = New-Object System.Drawing.Bitmap ([Math]::Max(1, $rect.Right - $rect.Left)), ([Math]::Max(1, $rect.Bottom - $rect.Top))
        $graphics = [System.Drawing.Graphics]::FromImage($full)
        $hdc = $graphics.GetHdc()
        [void][Nomi.Native]::PrintWindow($process.MainWindowHandle, $hdc, 2)
        $graphics.ReleaseHdc($hdc)
        $graphics.Dispose()
        $width = [Math]::Max(1, $frame.Right - $frame.Left)
        $height = [Math]::Max(1, $frame.Bottom - $frame.Top)
        $width -= 2 * $inset; $height -= 2 * $inset
        $visible = New-Object System.Drawing.Rectangle ($frame.Left - $rect.Left + $inset), ($frame.Top - $rect.Top + $inset), $width, $height
        $bitmap = $full.Clone($visible, $full.PixelFormat)
        $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
        $full.Dispose(); $bitmap.Dispose()
        Write-Host "Captured $path (${width}x${height})"
    }
    catch { Write-Host "Capture skipped for ${path}: $($_.Exception.Message)" }
}
function Launch($app, $logs) {
    if (Test-Path "$logs\startup.log") { Remove-Item "$logs\startup.log" }
    $process = Start-Process "$app\Nomi.WinUI.exe" -WorkingDirectory $env:WINDIR -PassThru
    $deadline = (Get-Date).AddSeconds(45)
    do {
        Start-Sleep -Milliseconds 500
        $process.Refresh()
        $ready = (Test-Path "$logs\startup.log") -and
            (Select-String -Path "$logs\startup.log" -Pattern "Main window activated" -Quiet)
    } while (!$ready -and !$process.HasExited -and (Get-Date) -lt $deadline)
    if ($process.HasExited -or !$ready -or $process.MainWindowHandle -eq 0) {
        throw "Application did not activate a window. Exit: $($process.ExitCode)"
    }
    Start-Sleep -Seconds 5
    $process.Refresh()
    if ($process.HasExited) { throw "Application exited after startup: $($process.ExitCode)" }
    return $process
}
function Read-NomiFile($path, $app) {
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $magic = [System.Text.Encoding]::ASCII.GetBytes("NOMI1")
    $encrypted = $bytes.Length -gt $magic.Length -and
        [System.Linq.Enumerable]::SequenceEqual([byte[]]$bytes[0..($magic.Length - 1)], [byte[]]$magic)
    if (!$encrypted) { throw "$(Split-Path $path -Leaf) is not encrypted." }
    if (-not ("System.Security.Cryptography.ProtectedData" -as [type])) {
        try { Add-Type -AssemblyName System.Security } catch { }
    }
    if (-not ("System.Security.Cryptography.ProtectedData" -as [type])) {
        Add-Type -Path (Join-Path $app "System.Security.Cryptography.ProtectedData.dll")
    }
    $entropy = [System.Text.Encoding]::UTF8.GetBytes("Nyne.Nomi.local.v1")
    $plain = [System.Security.Cryptography.ProtectedData]::Unprotect([byte[]]$bytes[$magic.Length..($bytes.Length - 1)],
        $entropy, [System.Security.Cryptography.DataProtectionScope]::CurrentUser)
    return [System.Text.Encoding]::UTF8.GetString($plain)
}
function Write-NomiFile($path, $text, $app) {
    if (-not ("System.Security.Cryptography.ProtectedData" -as [type])) {
        try { Add-Type -AssemblyName System.Security } catch { }
    }
    if (-not ("System.Security.Cryptography.ProtectedData" -as [type])) {
        Add-Type -Path (Join-Path $app "System.Security.Cryptography.ProtectedData.dll")
    }
    $entropy = [System.Text.Encoding]::UTF8.GetBytes("Nyne.Nomi.local.v1")
    $sealed = [System.Security.Cryptography.ProtectedData]::Protect([System.Text.Encoding]::UTF8.GetBytes($text),
        $entropy, [System.Security.Cryptography.DataProtectionScope]::CurrentUser)
    [System.IO.File]::WriteAllBytes($path, [byte[]]([System.Text.Encoding]::ASCII.GetBytes("NOMI1") + $sealed))
}
function Set-NomiOnboarded {
    $file = Join-Path $env:LOCALAPPDATA "Nyne\Nomi\profile.json"
    New-Item -ItemType Directory -Force -Path (Split-Path $file) | Out-Null
    [System.IO.File]::WriteAllText($file, '{"Onboarded":true,"CheckUpdates":false}')
}
