$ErrorActionPreference = 'Stop'
$root = [Environment]::GetEnvironmentVariable('OBS_REPLAY_ROOT')
$createSubdirectories = [Environment]::GetEnvironmentVariable('OBS_CREATE_SUBDIRECTORIES') -eq 'true'
$nvidiaStyleNames = [Environment]::GetEnvironmentVariable('OBS_NVIDIA_STYLE_NAMES') -eq 'true'
$replayTimestamp = [Environment]::GetEnvironmentVariable('OBS_REPLAY_TIMESTAMP')
$replayPath = [Environment]::GetEnvironmentVariable('OBS_REPLAY_PATH')
$logDirectory = Join-Path $env:LOCALAPPDATA 'OBS Replay Helper'
[IO.Directory]::CreateDirectory($logDirectory) | Out-Null
$logPath = Join-Path $logDirectory 'replay-notify.log'
$processName = ''
$windowTitle = ''
$gameFolder = $null
$savedPath = $replayPath
$hwnd = [IntPtr]::Zero
$routed = $false

function Write-HelperLog([string]$message) {
    try { Add-Content -LiteralPath $logPath -Value "$(Get-Date -Format s) $message" } catch { }
}

function ConvertTo-FolderName([string]$value) {
    $name = [regex]::Replace($value, '[<>:"/\\|?*\x00-\x1F]', '_').Trim().TrimEnd('.')
    if (-not $name) { return 'Desktop' }
    if ($name.Length -gt 80) { $name = $name.Substring(0, 80).Trim().TrimEnd('.') }
    return $name
}

try {
    for ($attempt = 0; $replayPath -and $attempt -lt 12; $attempt++) {
        if (Test-Path -LiteralPath $replayPath -PathType Leaf) { break }
        Start-Sleep -Milliseconds 100
    }
    if (-not $replayPath -or -not (Test-Path -LiteralPath $replayPath -PathType Leaf)) {
        throw "OBS replay file was not found: $replayPath"
    }
    if ($root -eq 'OBS') { $root = [IO.Path]::GetDirectoryName($replayPath) }
    if ([string]::IsNullOrWhiteSpace($root)) { throw 'Replay root path is not configured.' }

if ($createSubdirectories -or $nvidiaStyleNames) {
    Add-Type -Namespace ReplayWin32 -Name Foreground -MemberDefinition @'
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern System.IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(System.IntPtr hWnd, out uint processId);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        public static extern int GetWindowText(System.IntPtr hWnd, System.Text.StringBuilder text, int count);
'@
    $hwnd = [ReplayWin32.Foreground]::GetForegroundWindow()
    $titleBuffer = New-Object System.Text.StringBuilder 512
    [void][ReplayWin32.Foreground]::GetWindowText($hwnd, $titleBuffer, $titleBuffer.Capacity)
    $windowTitle = $titleBuffer.ToString()
    [uint32]$foregroundProcessId = 0
    [void][ReplayWin32.Foreground]::GetWindowThreadProcessId($hwnd, [ref]$foregroundProcessId)
    if ($foregroundProcessId -gt 0) {
        $processName = (Get-Process -Id $foregroundProcessId -ErrorAction Stop).ProcessName.ToLowerInvariant()
    }

    # Known titles get tidy names; unknown game titles become folder names as-is.
    $titleRoutes = @(
        @{ Pattern = 'Teamfight Tactics|\bTFT\b'; Folder = 'TFT' },
        @{ Pattern = 'PUBG|BATTLEGROUNDS'; Folder = 'PUBG' },
        @{ Pattern = 'Arena Breakout'; Folder = 'Arena Breakout  Infinite' },
        @{ Pattern = 'Battlefield 6'; Folder = 'Battlefield 6' },
        @{ Pattern = 'Call of Duty'; Folder = 'Call of Duty  Modern Warfare 4' },
        @{ Pattern = 'Counter-Strike 2'; Folder = 'Counter-strike 2' },
        @{ Pattern = 'Fortnite'; Folder = 'Fortnite' },
        @{ Pattern = 'League of Legends'; Folder = 'League of Legends' },
        @{ Pattern = 'Squad'; Folder = 'Squad' },
        @{ Pattern = 'War Thunder'; Folder = 'War Thunder' }
    )
    $processRoutes = @(
        @{ Pattern = '^arenabreakoutinfinite|^abi-win64-shipping'; Folder = 'Arena Breakout  Infinite' },
        @{ Pattern = '^bf6'; Folder = 'Battlefield 6' },
        @{ Pattern = '^cod$|^modernwarfare'; Folder = 'Call of Duty  Modern Warfare 4' },
        @{ Pattern = '^cs2$'; Folder = 'Counter-strike 2' },
        @{ Pattern = '^fortniteclient-win64-shipping'; Folder = 'Fortnite' },
        @{ Pattern = '^tft'; Folder = 'TFT' },
        @{ Pattern = '^tslgame$|^pubg'; Folder = 'PUBG' },
        @{ Pattern = '^league of legends'; Folder = 'League of Legends' },
        @{ Pattern = '^squadgame'; Folder = 'Squad' },
        @{ Pattern = '^aces$'; Folder = 'War Thunder' }
    )

    $nonGameProcesses = @(
        'obs64','obs32','explorer','applicationframehost','searchhost','startmenuexperiencehost',
        'shellexperiencehost','dwm','discord','chrome','msedge','firefox','brave','opera','vivaldi',
        'steam','steamwebhelper','epicgameslauncher','riotclientservices','battle.net','upc',
        'ubisoftconnect','eadesktop','ealauncher','notepad','notepad++','code','devenv','powershell',
        'pwsh','windowsterminal','wt','outlook','teams','slack','taskmgr','systemsettings',
        'snippingtool','sharex','photos','calculator'
    )

    # Use the foreground game window when available. Skip OBS and common desktop apps.
    $foregroundIsDesktop = $nonGameProcesses -contains $processName -or
        [string]::IsNullOrWhiteSpace($windowTitle) -or
        $windowTitle -match '^(Program Manager|Windows Input Experience|Start)$'
    if (-not $foregroundIsDesktop) {
        foreach ($route in $titleRoutes) {
            if ($windowTitle -match $route.Pattern) { $gameFolder = $route.Folder; break }
        }
        foreach ($route in $processRoutes) {
            if (-not $gameFolder -and $processName -match $route.Pattern) { $gameFolder = $route.Folder; break }
        }
        if (-not $gameFolder) { $gameFolder = ConvertTo-FolderName $windowTitle }
    }

    # OBS can be foreground when its hotkey fires. In that case, look for a unique
    # visible game/app window; never guess between multiple candidates.
    if (-not $gameFolder) {
        $runningMatches = @(
            foreach ($process in (Get-Process -ErrorAction SilentlyContinue)) {
                $name = $process.ProcessName.ToLowerInvariant()
                if ($nonGameProcesses -contains $name) { continue }
                $title = $process.MainWindowTitle
                $candidateFolder = $null
                foreach ($route in $processRoutes) {
                    if ($name -match $route.Pattern) { $candidateFolder = $route.Folder; break }
                }
                if (-not $candidateFolder -and -not [string]::IsNullOrWhiteSpace($title)) {
                    foreach ($route in $titleRoutes) {
                        if ($title -match $route.Pattern) { $candidateFolder = $route.Folder; break }
                    }
                    if (-not $candidateFolder) { $candidateFolder = ConvertTo-FolderName $title }
                }
                if ($candidateFolder) {
                    [pscustomobject]@{ Folder = $candidateFolder; Process = $name; Title = $title }
                }
            }
        )
        $runningFolders = @($runningMatches | Select-Object -ExpandProperty Folder -Unique)
        if ($runningFolders.Count -eq 1) {
            $gameFolder = $runningFolders[0]
            $processName = 'running:' + (($runningMatches | Select-Object -ExpandProperty Process -Unique) -join ',')
        } elseif ($runningFolders.Count -gt 1) {
            Write-HelperLog "ambiguous-windows='$($runningFolders -join ',')'; using Desktop"
        }
    }

    if (-not $gameFolder) { $gameFolder = 'Desktop' }
}

    [IO.Directory]::CreateDirectory($root) | Out-Null
    if ($createSubdirectories) {
        $gameFolder = ConvertTo-FolderName $gameFolder
        $targetPath = Join-Path $root $gameFolder
    } else {
        $targetPath = $root
    }
    [IO.Directory]::CreateDirectory($targetPath) | Out-Null
    $extension = [IO.Path]::GetExtension($replayPath)
    if ($nvidiaStyleNames) {
        $namePrefix = if ($gameFolder) { ConvertTo-FolderName $gameFolder } else { 'Desktop' }
        if ([string]::IsNullOrWhiteSpace($replayTimestamp)) {
            $replayTimestamp = [DateTime]::Now.ToString('yyyy.MM.dd - HH.mm.ss.ff', [Globalization.CultureInfo]::InvariantCulture)
        }
        $fileName = "$namePrefix $replayTimestamp.DVR$extension"
    } else {
        $fileName = [IO.Path]::GetFileName($replayPath)
    }
    $baseName = [IO.Path]::GetFileNameWithoutExtension($fileName)
    $destination = Join-Path $targetPath $fileName
    $sourceFullPath = [IO.Path]::GetFullPath($replayPath)
    $destinationFullPath = [IO.Path]::GetFullPath($destination)

    if ($sourceFullPath -ieq $destinationFullPath) {
        $savedPath = $sourceFullPath
    } else {
        $counter = 2
        while (Test-Path -LiteralPath $destination) {
            $destination = Join-Path $targetPath ("{0} ({1}){2}" -f $baseName, $counter, $extension)
            $counter++
        }
        # OBS may still have the file open briefly after reporting a save.
        for ($attempt = 0; ; $attempt++) {
            try {
                Move-Item -LiteralPath $replayPath -Destination $destination -ErrorAction Stop
                break
            } catch [System.IO.IOException] {
                if ($attempt -ge 12 -or (Test-Path -LiteralPath $destination)) { throw }
                Start-Sleep -Milliseconds 100
            }
        }
        $savedPath = $destination
    }

    $routed = $true
    Write-HelperLog "saved='$savedPath' root='$root' process='$processName' title='$windowTitle' folder='$gameFolder' subfolders='$createSubdirectories' nvidiaNames='$nvidiaStyleNames'"
} catch {
    Write-HelperLog "error='$($_.Exception.Message)' original='$replayPath' process='$processName' title='$windowTitle'"
    $gameFolder = $null
}

# The VBS launcher supplies the worker path when running the script in memory.
if ([Environment]::GetEnvironmentVariable('OBS_TRIGGER_NOTIFICATION') -eq 'true') {
    try {
        $directory = if ($env:OBS_REPLAY_HELPER) { Split-Path -Parent $env:OBS_REPLAY_HELPER } else { $PSScriptRoot }
        $overlay = Join-Path $directory 'ReplayOverlay.cs'
        Add-Type -Path $overlay -ReferencedAssemblies System.Windows.Forms,System.Drawing
        $detail = if (-not $routed) { 'Could not organize the clip' }
                  elseif ($gameFolder) { $gameFolder }
                  else { [IO.Path]::GetFileName($savedPath) }
        [ReplayOverlay]::Display($detail, $routed, $hwnd)
        Write-HelperLog "overlay-complete routed='$routed'"
    } catch {
        Write-HelperLog "notification-error='$($_.Exception.Message)'"
    }
}
