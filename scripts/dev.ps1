param(
    [ValidateSet("start", "restart", "stop", "status")]
    [string]$Action = "start"
)

$ErrorActionPreference = "Stop"

$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path.TrimEnd('\')
$StateFile = Join-Path $ProjectRoot "App_Data\dev-server.json"
$Port = 5080
$HomeUrl = "http://localhost:$Port"
$Concurrently = Join-Path $ProjectRoot "node_modules\concurrently\dist\bin\index.js"

function Get-ListeningPids {
    $found = @()
    try {
        $found += @(Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction Stop |
            Select-Object -ExpandProperty OwningProcess -Unique)
    } catch { }
    if ($found.Count -eq 0) {
        foreach ($line in @(netstat -ano 2>$null | Select-String ":$Port\s+.*LISTENING\s+(\d+)\s*$")) {
            $text = $line.ToString()
            if ($text -match "LISTENING\s+(\d+)\s*$") { $found += [int]$Matches[1] }
        }
    }
    return @($found | Sort-Object -Unique)
}

function Test-AppReady {
    try {
        $response = Invoke-WebRequest -Uri "$HomeUrl/Login" -UseBasicParsing -TimeoutSec 3 -ErrorAction Stop
        return ($response.StatusCode -eq 200)
    } catch {
        return $false
    }
}

function Get-ProjectProcessIds {
    try { $all = @(Get-CimInstance Win32_Process) } catch { return @() }
    if (-not $all) { return @() }

    $byId = @{}
    foreach ($p in $all) { $byId[[int]$p.ProcessId] = $p }
    $keep = New-Object 'System.Collections.Generic.HashSet[int]'
    $rootLower = $ProjectRoot.ToLowerInvariant()

    # Processes that live in this project (paths include the project folder).
    foreach ($p in $all) {
        if ($p.Name -notmatch '^(dotnet|node|cmd|SariSariStore)\.exe$') { continue }
        $cmd = [string]$p.CommandLine
        $exe = [string]$p.ExecutablePath
        $cmdHit = $cmd.Length -gt 0 -and $cmd.ToLowerInvariant().Contains($rootLower)
        $exeHit = $exe.Length -gt 0 -and $exe.ToLowerInvariant().StartsWith($rootLower)
        if ($cmdHit -or $exeHit) { [void]$keep.Add([int]$p.ProcessId) }
    }

    # Whatever holds the app port is part of this stack too.
    foreach ($id in @(Get-ListeningPids)) { [void]$keep.Add([int]$id) }

    # Saved child process from the state file, if it is still ours.
    if (Test-Path $StateFile) {
        try {
            $state = Get-Content -Raw -Path $StateFile | ConvertFrom-Json
            if ($state.childPid -and $byId.ContainsKey([int]$state.childPid)) {
                $saved = $byId[[int]$state.childPid]
                if ($saved.Name -eq 'node.exe' -and ([string]$saved.CommandLine).ToLowerInvariant().Contains($rootLower)) {
                    [void]$keep.Add([int]$state.childPid)
                }
            }
        } catch { }
    }

    # Walk up through npm/cmd/dotnet wrappers, but never past a shell or the desktop app.
    $queue = New-Object 'System.Collections.Generic.Queue[int]'
    foreach ($id in @($keep)) { $queue.Enqueue($id) }
    while ($queue.Count -gt 0) {
        $id = $queue.Dequeue()
        if (-not $byId.ContainsKey($id)) { continue }
        $parentId = [int]$byId[$id].ParentProcessId
        if (-not $byId.ContainsKey($parentId)) { continue }
        $parent = $byId[$parentId]
        if ($parent.Name -match '^(dotnet|node|cmd|SariSariStore)\.exe$') {
            if ($keep.Add($parentId)) { $queue.Enqueue($parentId) }
        }
    }

    return @($keep | Where-Object { $_ -ne $PID })
}

function Stop-ProjectDev {
    $ids = @(Get-ProjectProcessIds)
    if ($ids.Count -eq 0) {
        if (Test-Path $StateFile) { Remove-Item -Force -Path $StateFile -ErrorAction SilentlyContinue }
        return $false
    }

    $parents = @{}
    foreach ($id in $ids) {
        $proc = Get-CimInstance Win32_Process -Filter "ProcessId = $id" -ErrorAction SilentlyContinue
        if ($proc) { $parents[[int]$id] = [int]$proc.ParentProcessId }
    }

    # Kill the top process of each tree. taskkill /T also stops child watchers.
    $idset = @{}
    foreach ($id in $ids) { $idset[[int]$id] = $true }
    foreach ($id in $ids) {
        if (-not $parents.ContainsKey([int]$id)) { continue }
        if (-not $idset.ContainsKey($parents[[int]$id])) {
            & taskkill.exe /PID $id /T /F 2>$null | Out-Null
        }
    }

    foreach ($id in $ids) {
        if (Get-Process -Id $id -ErrorAction SilentlyContinue) {
            Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
        }
    }

    if (Test-Path $StateFile) { Remove-Item -Force -Path $StateFile -ErrorAction SilentlyContinue }

    for ($i = 0; $i -lt 40; $i++) {
        if ((Get-ListeningPids).Count -eq 0) { break }
        Start-Sleep -Milliseconds 250
    }
    return $true
}

function Start-App {
    if (-not (Test-Path $Concurrently)) {
        Write-Host "Missing node_modules. Run 'npm install' first."
        exit 1
    }

    $portPids = @(Get-ListeningPids)
    if (Test-AppReady) {
        Write-Host "Sari-Sari Store is already running at $HomeUrl (PID $($portPids -join ', '))."
        Write-Host "Nothing new was started. Use 'npm run dev:restart' to replace it or 'npm run dev:stop' to stop it."
        exit 0
    }

    if ($portPids.Count -gt 0) {
        $listener = Get-CimInstance Win32_Process -Filter "ProcessId = $($portPids[0])" -ErrorAction SilentlyContinue
        $exe = if ($listener) { [string]$listener.ExecutablePath } else { "" }
        if ($listener -and $listener.Name -eq 'SariSariStore.exe' -and $exe.ToLowerInvariant().StartsWith($ProjectRoot.ToLowerInvariant())) {
            Write-Host "Sari-Sari Store is already starting at $HomeUrl. Wait a moment and open it in the browser."
            exit 0
        }
        Write-Host "Port $Port is already used by another program (PID $($portPids -join ', ')). Close it first."
        exit 1
    }

    # Clean up old watchers left behind by a crashed or force-closed run.
    if (@(Get-ProjectProcessIds).Count -gt 0) {
        Write-Host "Cleaning up old dev processes..."
        Stop-ProjectDev | Out-Null
    }
    if ((Get-ListeningPids).Count -gt 0) {
        Write-Host "Port $Port is still in use. Stop that program first."
        exit 1
    }

    $node = (Get-Command node -ErrorAction SilentlyContinue).Source
    if (-not $node) { $node = "node" }

    $concurrentlyQuoted = '"' + $Concurrently + '"'
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $node
    $psi.Arguments = "$concurrentlyQuoted -k -n css,web -c yellow,cyan `"npm:css:watch`" `"npm:dotnet:watch`""
    $psi.WorkingDirectory = $ProjectRoot
    $psi.UseShellExecute = $false

    Write-Host "Starting Sari-Sari Store at $HomeUrl ..."
    Write-Host "Keep this window open. Press Ctrl+C to stop. Running this command again will not start a second copy."
    $child = [System.Diagnostics.Process]::Start($psi)
    if (-not $child) {
        Write-Host "Could not start the dev server."
        exit 1
    }

    $stateDir = Split-Path -Parent $StateFile
    if (-not (Test-Path $stateDir)) { New-Item -ItemType Directory -Path $stateDir -Force | Out-Null }
    $state = @{
        childPid  = $child.Id
        startedAt = (Get-Date).ToString("o")
    } | ConvertTo-Json
    Set-Content -Path $StateFile -Value $state -Encoding ASCII

    try {
        $child.WaitForExit()
    } finally {
        if (-not $child.HasExited) {
            & taskkill.exe /PID $child.Id /T /F 2>$null | Out-Null
        }
        try {
            if (Test-Path $StateFile) {
                $current = Get-Content -Raw -Path $StateFile | ConvertFrom-Json
                if ([int]$current.childPid -eq $child.Id) {
                    Remove-Item -Force -Path $StateFile -ErrorAction SilentlyContinue
                }
            }
        } catch { }
    }
}

switch ($Action) {
    "start" {
        Start-App
    }
    "restart" {
        $stopped = Stop-ProjectDev
        if ($stopped) { Write-Host "Stopped the old copy." } else { Write-Host "No running copy to stop." }
        if ((Get-ListeningPids).Count -gt 0) {
            Write-Host "Could not free port $Port. Stop the program using it and try again."
            exit 1
        }
        Start-App
    }
    "stop" {
        $stopped = Stop-ProjectDev
        if ($stopped) { Write-Host "Sari-Sari Store stopped." } else { Write-Host "Sari-Sari Store is not running." }
    }
    "status" {
        $ready = Test-AppReady
        $portPids = @(Get-ListeningPids)
        if ($ready) {
            Write-Host "Running at $HomeUrl (PID $($portPids -join ', '))."
            exit 0
        }
        if ($portPids.Count -gt 0) {
            Write-Host "Port $Port is in use (PID $($portPids -join ', ')), but the app did not answer."
            exit 1
        }
        Write-Host "Not running."
        exit 1
    }
}
