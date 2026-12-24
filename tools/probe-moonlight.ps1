<#
.SYNOPSIS
    Ticket 1.2 (E01-REQ-16, AD-29): the read-only probe of the real Moonlight client that the user runs on the TV PC.

.DESCRIPTION
    AD-29 and AD-30 depend on facts about the real client that no agent session can measure: the store in the registry, the output of `list --csv`,
    a uuid as the host argument, the exit codes of `stream` and issue #2039. The probe measures them and writes one JSON report with no personal data:
    names, addresses, uuids, MACs and certificates become markers (<host-1>, <address-1>, <uuid-1>, <mac-1>, <cert-1>, <game-1>, <user>), and a
    final scan looks for personal values before the report is written. It does not write into the Moonlight data, does not pair, and starts the client
    only with `list` and `stream`. It reads no data of the root store values `key`, `certificate` and `uniqueid` (only their name and type).
    It stops only the processes that it started. The console shows names of computers and games; the report does not.

    Steps (one STEP line each): version, store, serverinfo, list-name, list-uuid, starts. PASS means that the fact was measured, not that it agrees
    with the assumption. Exit code 0: all PASS. 1: a FAIL or a leak (no report). 2: the probe could not run (no report).

    The instruction for the user is sonda-moonlight-um760.md in the folder of epic-ustawienia-w-aplikacji.

.PARAMETER Manual
    A person runs the probe by hand. Without it (and outside tools/live-run.ps1) the probe stops as could-not-run not-under-runner (AD-21).

.PARAMETER SelfTest
    Runs the whole probe on the data of tools/fixtures/probe-moonlight.fixture.json. No Moonlight, no network, no user data.

.PARAMETER MoonlightExe
    The client (default: as MediaStation finds it: `moonlightExe` of settings.json, else the default installation).

.PARAMETER MoonlightHost
    The stream host (default: the only host of the store, else a numbered list).

.PARAMETER Game
    The game (default: the only game of the list, else a numbered list).

.PARAMETER OutDir
    The folder of the report (default: a new folder moonlight-probe-<date> under %LOCALAPPDATA%\MediaStation\logs).

.PARAMETER LockWaitMinutes
    How long to wait for foreground.lock of the live run (default 240).

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-moonlight.ps1 -Manual
#>
param(
    [switch]$Manual,
    [switch]$SelfTest,
    [string]$MoonlightExe = '',
    [string]$MoonlightHost = '',
    [string]$Game = '',
    [string]$OutDir = '',
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240
)

$ErrorActionPreference = 'Stop'
$Steps = @('version', 'store', 'serverinfo', 'list-name', 'list-uuid', 'starts')
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
Set-ChecksPSModulePath

$script:StoreHive = [Microsoft.Win32.Registry]::CurrentUser
$script:StoreRoot = 'Software\Moonlight Game Streaming Project\Moonlight'
# The only values whose data the probe reads, and only in the keys hosts\<n>.
$script:HostDataNames = @('hostname', 'customname', 'uuid', 'mac', 'localaddress', 'localport', 'manualaddress', 'manualport', 'remoteaddress', 'remoteport', 'ipv6address', 'ipv6port', 'srvcert')
$script:CsvHeader = 'Name, ID, HDR Support, App Collection Game, Hidden, Direct Launch, Boxart URL'
$script:NoArtUrl = 'qrc:/res/no_app_image.png'
$script:BoxartFolder = 'AppData/Local/Moonlight Game Streaming Project/Moonlight/cache/boxart'
# Fixed text of the client that a report may hold: the leak scan does not read a personal value in it.
$script:FixedPhrases = @($script:BoxartFolder, 'Moonlight Game Streaming Project')
$script:FixedWords = @('true', 'false', 'none', 'default', 'parameter', 'settings', 'name', 'uuid', 'hidden', 'moonlight', 'sunshine')
$script:VersionFields = @('FileVersion', 'ProductVersion', 'appversion', 'GfeVersion')
$script:VersionShape = '^\d+(\.-?\d+){1,3}$'
$script:StartPlan = @('disconnect', 'disconnect', 'quitInGame', 'disconnect', 'quitInGame')
$script:NoWindowMs = 45000
$script:StartLimitMs = 600000
$script:ListLimitMs = 45000

# --- Processes of the probe. ---

function Get-ClientArguments {
    # The one place that makes the arguments of the client. `stream` has the arguments of the product (MoonlightCli.BuildArguments).
    param([Parameter(Mandatory)][ValidateSet('list', 'stream')][string]$Verb, [Parameter(Mandatory)][string]$HostArgument, [string]$GameName = '')
    if ($Verb -eq 'list') { return , @('list', $HostArgument, '--csv') }
    return , @('stream', $HostArgument, $GameName, '--display-mode', 'borderless', '--mute-on-focus-loss')
}

function ConvertTo-ProbeArgument {
    # One argument quoted by the rules of CommandLineToArgvW: Start-Process joins the arguments with a space and adds no quotes.
    param([AllowEmptyString()][string]$Value)
    if ($Value.Length -gt 0 -and $Value -notmatch '[\s"]') { return $Value }
    $escaped = [regex]::Replace($Value, '(\\*)"', '$1$1\"')
    $escaped = [regex]::Replace($escaped, '(\\+)$', '$1$1')
    return '"' + $escaped + '"'
}

function Start-ProbeProcess {
    # A process without __COMPAT_LAYER (DW-476). With -OutPath and -ErrPath its output goes to these files.
    param([string]$FilePath, [string[]]$Arguments, [string]$WorkingDirectory = '', [string]$OutPath = '', [string]$ErrPath = '')
    $quoted = @($Arguments | ForEach-Object { ConvertTo-ProbeArgument $_ })
    $process = Start-CheckChildProcess -FilePath $FilePath -ArgumentList $quoted -WorkingDirectory $WorkingDirectory -RedirectStandardOutput $OutPath -RedirectStandardError $ErrPath -NoNewWindow:($OutPath -ne '')
    # Windows PowerShell 5.1 keeps no exit code of a process whose handle was not read while it ran.
    $null = $process.Handle
    return $process
}

function Get-ProbeTreeIds {
    # The pid of a process that the probe started and of its descendants. A child that started before its parent only reuses the pid.
    param([System.Diagnostics.Process]$Process)
    $ids = New-Object System.Collections.Generic.List[int]
    $ids.Add($Process.Id)
    $all = @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue)
    $created = @{ $Process.Id = $Process.StartTime.AddSeconds(-1) }
    for ($i = 0; $i -lt $ids.Count; $i++) {
        foreach ($child in @($all | Where-Object { [int]$_.ParentProcessId -eq $ids[$i] -and $_.CreationDate -ge $created[$ids[$i]] })) {
            if (-not $ids.Contains([int]$child.ProcessId)) { $ids.Add([int]$child.ProcessId); $created[[int]$child.ProcessId] = $child.CreationDate }
        }
    }
    return $ids.ToArray()
}

function Stop-ProbeTree {
    # Stops a process that the probe started, and its descendants (children first). A process that ended is left alone.
    param([System.Diagnostics.Process]$Process)
    if ($null -eq $Process -or $Process.HasExited) { return }
    $ids = @(Get-ProbeTreeIds -Process $Process)
    for ($i = $ids.Count - 1; $i -ge 0; $i--) { Stop-Process -Id $ids[$i] -Force -ErrorAction SilentlyContinue }
    [void]$Process.WaitForExit(5000)
}

function Initialize-ProbeWindowType {
    if ('MoonlightProbe.Native' -as [type]) { return }
    Add-Type -Namespace MoonlightProbe -Name Native -MemberDefinition @'
[DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);
public delegate bool EnumProc(IntPtr hWnd, IntPtr param);
[DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr param);
// The classes of the visible top-level windows of the given processes (no titles).
public static string[] VisibleClassesOfPids(int[] pids) {
    var found = new System.Collections.Generic.List<string>();
    EnumWindows(delegate (IntPtr hWnd, IntPtr param) {
        uint owner;
        GetWindowThreadProcessId(hWnd, out owner);
        if (Array.IndexOf(pids, (int)owner) >= 0 && IsWindowVisible(hWnd)) {
            var text = new System.Text.StringBuilder(256);
            GetClassNameW(hWnd, text, 256);
            found.Add(text.ToString());
        }
        return true;
    }, IntPtr.Zero);
    return found.ToArray();
}
'@
}

function Invoke-ProbeClientList {
    # One `list` of the client with a time limit. Its output goes to files in the temporary folder of the run.
    param([string]$Exe, [string[]]$Arguments)
    [void](New-Item -ItemType Directory -Path $script:TempDir -Force)
    $name = [Guid]::NewGuid().ToString('N')
    $outPath = Join-Path $script:TempDir "$name.out"
    $errPath = Join-Path $script:TempDir "$name.err"
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    $process = Start-ProbeProcess -FilePath $Exe -Arguments $Arguments -WorkingDirectory (Split-Path -Parent $Exe) -OutPath $outPath -ErrPath $errPath
    $script:OwnProcesses.Add($process)
    $timedOut = -not $process.WaitForExit($script:ListLimitMs)
    if ($timedOut) { Stop-ProbeTree -Process $process }
    $seconds = [math]::Round($watch.Elapsed.TotalSeconds, 1)
    $code = $null
    if (-not $timedOut) { $code = $process.ExitCode }
    return @{ exitCode = $code; timedOut = $timedOut; seconds = $seconds; stdout = [System.IO.File]::ReadAllBytes($outPath); stderr = [System.IO.File]::ReadAllText($errPath) }
}

function Get-ProbeServerInfoUri {
    param([string]$Address, [int]$Port)
    $authority = $Address
    if ($Address.Contains(':')) { $authority = '[' + ($Address -replace '%', '%25') + ']' }
    return "http://${authority}:$Port/serverinfo"
}

function Get-ProbeServerInfoText {
    # GET /serverinfo over HTTP with no proxy and 2 s. $null when the host does not answer.
    param([string]$Address, [int]$Port)
    try {
        $request = [System.Net.HttpWebRequest]::Create((Get-ProbeServerInfoUri -Address $Address -Port $Port))
        $request.Proxy = $null
        $request.Timeout = 2000
        $request.ReadWriteTimeout = 2000
        $response = $request.GetResponse()
        try { return (New-Object System.IO.StreamReader($response.GetResponseStream(), [System.Text.Encoding]::UTF8)).ReadToEnd() }
        finally { $response.Close() }
    }
    catch { return $null }
}

function Open-ProbeKey {
    # Read-only: the second argument of OpenSubKey is the right to write.
    param([string]$Path)
    $full = $script:StoreRoot
    if ($Path.Length -gt 0) { $full = "$full\$Path" }
    return $script:StoreHive.OpenSubKey($full, $false)
}

# --- The machine as the probe reads it. The self-test replaces every entry. ---

function New-ProbeLiveIo {
    $script:OwnProcesses = New-Object System.Collections.Generic.List[object]
    $script:TempDir = Join-Path ([System.IO.Path]::GetTempPath()) ('probe-moonlight-' + [Guid]::NewGuid().ToString('N'))
    $script:Clock = [System.Diagnostics.Stopwatch]::StartNew()
    return @{
        Identity   = { @{ computer = $env:COMPUTERNAME; user = $env:USERNAME } }
        Machine    = {
            $version = [Environment]::OSVersion.Version
            @{ board = [string](Get-CimInstance Win32_BaseBoard).Product; model = [string](Get-CimInstance Win32_ComputerSystem).Model; windows = ('{0}.{1}.{2}' -f $version.Major, $version.Minor, $version.Build) }
        }
        LockWait   = {
            $reason = Wait-ForegroundLock -LockWaitMinutes $script:LockWaitMinutes
            if ($reason) { return $reason }
            return ''
        }
        Running    = { @(Get-Process -Name 'MediaStation', 'Moonlight' -ErrorAction SilentlyContinue | ForEach-Object { $_.ProcessName }) }
        Client     = {
            if ($script:MoonlightExe) { return @{ path = [System.IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($script:MoonlightExe)); kind = 'parameter' } }
            $path = Get-MoonlightClientPath -ConfigDir (Join-Path $env:LOCALAPPDATA 'MediaStation\config')
            $kind = 'settings'
            if ($path -ieq (Join-Path $env:ProgramFiles 'Moonlight Game Streaming\Moonlight.exe')) { $kind = 'default' }
            return @{ path = $path; kind = $kind }
        }
        FileExists = { param($Path) Test-Path -LiteralPath $Path -PathType Leaf }
        Version    = {
            param($Path)
            $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($Path)
            @{ ProductName = [string]$info.ProductName; FileDescription = [string]$info.FileDescription; FileVersion = [string]$info.FileVersion; ProductVersion = [string]$info.ProductVersion
                CompanyName = [string]$info.CompanyName; OriginalFilename = [string]$info.OriginalFilename; InternalName = [string]$info.InternalName }
        }
        KeyExists  = { param($Path) $key = Open-ProbeKey $Path; if ($null -eq $key) { return $false }; $key.Dispose(); return $true }
        SubKeys    = { param($Path) $key = Open-ProbeKey $Path; try { return $key.GetSubKeyNames() } finally { $key.Dispose() } }
        ValueNames = { param($Path) $key = Open-ProbeKey $Path; try { return $key.GetValueNames() } finally { $key.Dispose() } }
        Kind       = { param($Path, $Name) $key = Open-ProbeKey $Path; try { return [string]$key.GetValueKind($Name) } finally { $key.Dispose() } }
        Data       = {
            param($Path, $Name)
            $key = Open-ProbeKey $Path
            try { return , $key.GetValue($Name, $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames) }
            finally { $key.Dispose() }
        }
        ServerInfo = { param($Address, $Port) Get-ProbeServerInfoText -Address $Address -Port $Port }
        List       = { param($Exe, $Arguments) Invoke-ProbeClientList -Exe $Exe -Arguments $Arguments }
        Start      = {
            param($Exe, $Arguments)
            $process = Start-ProbeProcess -FilePath $Exe -Arguments $Arguments -WorkingDirectory (Split-Path -Parent $Exe)
            $script:OwnProcesses.Add($process)
            return @{ Process = $process; Tree = @($process.Id); TreeAt = -1000 }
        }
        Exited     = { param($Handle) $Handle.Process.HasExited }
        ExitCode   = { param($Handle) $Handle.Process.ExitCode }
        Window     = {
            param($Handle)
            if ($script:Clock.ElapsedMilliseconds - $Handle.TreeAt -ge 2000) {
                if (-not $Handle.Process.HasExited) { $Handle.Tree = @(Get-ProbeTreeIds -Process $Handle.Process) }
                $Handle.TreeAt = $script:Clock.ElapsedMilliseconds
            }
            return ([MoonlightProbe.Native]::VisibleClassesOfPids([int[]]$Handle.Tree) -ccontains 'SDL_app')
        }
        Stop       = { param($Handle) Stop-ProbeTree -Process $Handle.Process }
        Now        = { $script:Clock.ElapsedMilliseconds }
        Sleep      = { param($Milliseconds) Start-Sleep -Milliseconds $Milliseconds }
        Ask        = { param($Prompt) Read-Host $Prompt }
        BeforeSave = $null
    }
}

# --- Markers and known personal values. ---

function New-ProbeContext {
    return @{
        Tokens   = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        Counters = @{}
        Ids      = New-Object 'System.Collections.Generic.Dictionary[string,long]' ([System.StringComparer]::Ordinal)
        Known    = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
    }
}

function Add-ProbeKnown {
    param([hashtable]$Context, [AllowNull()][AllowEmptyString()][string]$Value)
    if ($null -eq $Value) { return }
    $trimmed = $Value.Trim()
    if ($trimmed.Length -lt 2 -or $script:FixedWords -contains $trimmed) { return }
    [void]$Context.Known.Add($trimmed)
}

function Get-ProbeToken {
    # The marker of a personal value: the same value (case ignored) has the same marker in the whole report.
    param([hashtable]$Context, [string]$Kind, [AllowNull()][AllowEmptyString()][string]$Value)
    if ([string]::IsNullOrEmpty($Value)) { return '' }
    Add-ProbeKnown -Context $Context -Value $Value
    $key = $Kind + '|' + $Value.ToLowerInvariant()
    if (-not $Context.Tokens.ContainsKey($key)) {
        $Context.Counters[$Kind] = 1 + [int]$Context.Counters[$Kind]
        $Context.Tokens[$key] = '<{0}-{1}>' -f $Kind, $Context.Counters[$Kind]
    }
    return $Context.Tokens[$key]
}

function Get-ProbeGameId {
    # Game ids become numbers from 1001 on, so the CSV still reads. 0 (no game) and 114514 (no right to list) stay.
    param([hashtable]$Context, [string]$Id)
    if ($Id -eq '0' -or $Id -eq '114514') { return [long]$Id }
    if (-not $Context.Ids.ContainsKey($Id)) { $Context.Ids[$Id] = 1001 + $Context.Ids.Count }
    return $Context.Ids[$Id]
}

function Get-ProbeShapedText {
    # A text of the client or the host that the probe does not know reaches the report only as its shape.
    param([AllowNull()][AllowEmptyString()][string]$Value, [string]$Pattern)
    if ([string]::IsNullOrEmpty($Value)) { return '' }
    if ($Value -cmatch $Pattern) { return $Value }
    return '<other:len={0}>' -f $Value.Length
}

# --- The store. ---

function ConvertFrom-ProbeStoreData {
    # The encoding of a registry value of QSettings and its text and bytes.
    param($Data)
    if ($Data -is [byte[]]) {
        if ($Data.Length -eq 0) { return @{ encoding = 'empty'; text = ''; bytes = $Data } }
        return @{ encoding = 'binary'; text = [System.Text.Encoding]::GetEncoding(28591).GetString($Data); bytes = $Data }
    }
    $text = [string]$Data
    if ($text.Length -eq 0) { return @{ encoding = 'empty'; text = ''; bytes = [byte[]]@() } }
    if ($text.StartsWith('@ByteArray(') -and $text.EndsWith(')')) {
        $inner = $text.Substring(11, $text.Length - 12)
        return @{ encoding = 'byteArrayText'; text = $inner; bytes = [byte[]]@($inner.ToCharArray() | ForEach-Object { [byte]([int]$_ -band 0xFF) }) }
    }
    return @{ encoding = 'plain'; text = $text; bytes = [byte[]]@() }
}

function Read-ProbeStore {
    # Names, types and counts of all values; data only of the values of $script:HostDataNames in the keys hosts\<n>.
    param([hashtable]$Io, [hashtable]$Context)
    $hosts = New-Object System.Collections.Generic.List[object]
    $entries = New-Object 'System.Collections.Specialized.OrderedDictionary' ([System.StringComparer]::Ordinal)
    if (-not (& $Io.KeyExists '')) { return @{ present = $false; hosts = @(); entries = @() } }
    $pending = New-Object System.Collections.Generic.Queue[string]
    $pending.Enqueue('')
    while ($pending.Count -gt 0) {
        $path = $pending.Dequeue()
        foreach ($sub in @(& $Io.SubKeys $path | Sort-Object)) {
            if ($path.Length -eq 0) { $pending.Enqueue($sub) } else { $pending.Enqueue("$path\$sub") }
        }
        $isHost = $path -match '^hosts\\\d+$'
        $record = @{}
        $shownPath = (@($path -split '\\') | ForEach-Object { if ($_ -match '^\d+$') { '#' } else { Get-ProbeShapedText $_ '^[A-Za-z0-9_.\- ()]{1,80}$' } }) -join '\'
        foreach ($name in @(& $Io.ValueNames $path | Sort-Object)) {
            $kind = & $Io.Kind $path $name
            $encoding = ''
            if ($isHost -and $script:HostDataNames -ccontains $name) {
                $value = ConvertFrom-ProbeStoreData (& $Io.Data $path $name)
                $encoding = $value.encoding
                $record[$name] = $value
            }
            $shownName = Get-ProbeShapedText $name '^[A-Za-z0-9_.\- ()]{1,80}$'
            $key = $shownPath + '|' + $shownName
            if (-not $entries.Contains($key)) {
                $entries[$key] = @{ path = $shownPath; name = $shownName; kinds = New-Object System.Collections.Generic.List[string]; encodings = New-Object System.Collections.Generic.List[string]; count = 0 }
            }
            $entry = $entries[$key]
            if (-not $entry.kinds.Contains($kind)) { $entry.kinds.Add($kind) }
            if ($encoding.Length -gt 0 -and -not $entry.encodings.Contains($encoding)) { $entry.encodings.Add($encoding) }
            $entry.count++
        }
        if ($isHost) { $hosts.Add($record) }
    }
    $rows = @(foreach ($entry in $entries.Values) {
            $row = [ordered]@{ path = $entry.path; name = $entry.name; kinds = $entry.kinds.ToArray() }
            if ($entry.encodings.Count -gt 0) { $row.encoding = $entry.encodings.ToArray() }
            $row.count = $entry.count
            $row
        })
    return @{ present = $true; hosts = $hosts.ToArray(); entries = $rows }
}

function ConvertTo-ProbeHost {
    # One stored host: its values for the console and the client, and its markers for the report. All its values become known.
    param([hashtable]$Context, [hashtable]$Record)
    $text = { param($Name) if ($Record.ContainsKey($Name)) { return $Record[$Name].text }; return '' }
    $shown = [ordered]@{}
    $name = & $text 'hostname'
    $custom = & $text 'customname'
    if ($name.Length -gt 0) { $shown.name = Get-ProbeToken $Context 'host' $name }
    if ($custom.Length -gt 0) {
        if ($custom -match '^(true|false)$') { $shown.customname = $custom } else { $shown.customname = Get-ProbeToken $Context 'host' $custom }
        if ($name.Length -eq 0 -and $custom -notmatch '^(true|false)$') { $name = $custom }
    }
    $uuid = & $text 'uuid'
    if ($uuid.Length -gt 0) { $shown.uuid = Get-ProbeToken $Context 'uuid' $uuid }
    if ($Record.ContainsKey('mac') -and $Record['mac'].bytes.Length -eq 6) {
        $hex = @($Record['mac'].bytes | ForEach-Object { $_.ToString('X2') })
        $mac = $hex -join ':'
        $shown.mac = Get-ProbeToken $Context 'mac' $mac
        Add-ProbeKnown $Context ($hex -join '-')
        Add-ProbeKnown $Context ($hex -join '')
    }
    elseif ((& $text 'mac').Length -gt 0) { $shown.mac = Get-ProbeToken $Context 'mac' (& $text 'mac') }
    $certificate = & $text 'srvcert'
    if ($certificate.Length -gt 0) { $shown.srvcert = Get-ProbeToken $Context 'cert' $certificate }
    foreach ($field in @('local', 'manual', 'remote', 'ipv6')) {
        $address = & $text "${field}address"
        if ($address.Length -gt 0) { $shown["${field}address"] = Get-ProbeToken $Context 'address' $address }
        $port = & $text "${field}port"
        if ($port -match '^\d{1,5}$') { $shown["${field}port"] = [int]$port }
    }
    $address = & $text 'localaddress'
    $portText = & $text 'localport'
    if ($address.Length -eq 0) { $address = & $text 'manualaddress'; $portText = & $text 'manualport' }
    $port = 47989
    if ($portText -match '^[1-9]\d{0,4}$' -and [int]$portText -le 65535) { $port = [int]$portText }
    $keys = @(@($name, $custom, $uuid) + @('local', 'manual', 'remote', 'ipv6' | ForEach-Object { & $text "${_}address" }) | Where-Object { $_.Length -gt 0 -and $_ -notmatch '^(true|false)$' })
    return @{ name = $name; uuid = $uuid; address = $address; port = $port; keys = $keys; shown = $shown }
}

# --- The answers of the user. ---

function Read-ProbeChoice {
    param([hashtable]$Io, [string]$Prompt, [int]$Max)
    for ($i = 0; $i -lt 20; $i++) {
        $answer = ([string](& $Io.Ask $Prompt)).Trim()
        $number = 0
        if ([int]::TryParse($answer, [ref]$number) -and $number -ge 1 -and $number -le $Max) { return $number }
        Write-Host "Type a number from 1 to $Max."
    }
    throw "no valid answer to '$Prompt'"
}

function Select-ProbeHost {
    # The host of -MoonlightHost, else the only stored host, else the user's choice. $null when there is none.
    param([hashtable]$Io, [hashtable]$Context, [object[]]$Hosts, [string]$HostName)
    if ($HostName.Length -eq 0) {
        if ($Hosts.Count -eq 1) { return $Hosts[0] }
        if ($Hosts.Count -gt 1) {
            for ($i = 0; $i -lt $Hosts.Count; $i++) { Write-Host ('  {0}) {1} ({2})' -f ($i + 1), $Hosts[$i].name, $Hosts[$i].address) }
            return $Hosts[(Read-ProbeChoice -Io $Io -Prompt 'Host number' -Max $Hosts.Count) - 1]
        }
        $HostName = ([string](& $Io.Ask 'Host name or IP address (empty to stop)')).Trim()
        if ($HostName.Length -eq 0) { return $null }
    }
    foreach ($candidate in $Hosts) { if ($candidate.keys -contains $HostName) { return $candidate } }
    Add-ProbeKnown $Context $HostName
    return @{ name = $HostName; uuid = ''; address = $HostName; port = 47989; keys = @($HostName); shown = [ordered]@{ name = (Get-ProbeToken $Context 'host' $HostName) } }
}

# --- serverinfo. ---

function ConvertFrom-ProbeServerInfo {
    # The names of all fields and the values of the technical fields only. $null when the text is not a serverinfo answer.
    param([hashtable]$Context, [string]$Text)
    try {
        $settings = New-Object System.Xml.XmlReaderSettings
        $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
        $settings.XmlResolver = $null
        $document = New-Object System.Xml.XmlDocument
        $document.XmlResolver = $null
        $document.Load([System.Xml.XmlReader]::Create((New-Object System.IO.StringReader $Text), $settings))
    }
    catch { return $null }
    if ($document.DocumentElement.Name -cne 'root') { return $null }
    $fields = New-Object System.Collections.Generic.List[string]
    $values = [ordered]@{}
    foreach ($element in @($document.DocumentElement.ChildNodes | Where-Object { $_.NodeType -eq 'Element' })) {
        $name = $element.Name
        $value = $element.InnerText
        $fields.Add((Get-ProbeShapedText $name '^[A-Za-z0-9_.\-]{1,64}$'))
        if (@('hostname', 'uniqueid', 'mac', 'LocalIP', 'ExternalIP') -ccontains $name) { Add-ProbeKnown $Context $value }
        elseif (@('appversion', 'GfeVersion') -ccontains $name) { $values[$name] = Get-ProbeShapedText $value $script:VersionShape }
        elseif (@('HttpsPort', 'ExternalPort', 'MaxLumaPixelsHEVC', 'ServerCodecModeSupport', 'PairStatus') -ccontains $name) {
            if ($value -match '^\d{1,12}$') { $values[$name] = [long]$value } else { $values[$name] = Get-ProbeShapedText $value '^\z' }
        }
        elseif ($name -ceq 'currentgame') {
            if ($value -match '^\d{1,12}$') { $values[$name] = Get-ProbeGameId $Context $value } else { $values[$name] = Get-ProbeShapedText $value '^\z' }
        }
        elseif ($name -ceq 'state') { $values[$name] = Get-ProbeShapedText $value '^[A-Z0-9_]{1,64}$' }
    }
    return [ordered]@{ statusCode = (Get-ProbeShapedText $document.DocumentElement.GetAttribute('status_code') '^\d{1,4}$'); fields = $fields.ToArray(); values = $values }
}

function Get-ProbeServerInfo {
    # $null when the host does not answer, else [ordered]@{ answered; parsed; fields; values }.
    param([hashtable]$Io, [hashtable]$Context, [hashtable]$Target)
    $text = & $Io.ServerInfo $Target.address $Target.port
    if ($null -eq $text) { return $null }
    $parsed = ConvertFrom-ProbeServerInfo -Context $Context -Text $text
    $result = [ordered]@{ answered = $true; parsed = ($null -ne $parsed) }
    if ($null -ne $parsed) { $result.statusCode = $parsed.statusCode; $result.fields = $parsed.fields; $result.values = $parsed.values }
    return $result
}

function Get-ProbeGameSample {
    # What the host says about the running game, or $null when it does not answer.
    param([hashtable]$Io, [hashtable]$Context, [hashtable]$Target)
    $info = Get-ProbeServerInfo -Io $Io -Context $Context -Target $Target
    if ($null -eq $info -or -not $info.parsed) { return $null }
    return [ordered]@{ currentgame = $info.values['currentgame']; state = $info.values['state'] }
}

# --- The output of `list --csv`. ---

function Get-ProbeSystemEncoding {
    # The ANSI code page of the system. .NET gives it as code page 0 of its code page provider; Windows PowerShell as Encoding.Default.
    $encoding = $null
    try { $encoding = [System.Text.CodePagesEncodingProvider]::Instance.GetEncoding(0) } catch { Write-Verbose 'no code page provider' }
    if ($null -eq $encoding) { $encoding = [System.Text.Encoding]::Default }
    return $encoding
}

function Get-ProbeTextEncoding {
    # The client can write in the ANSI code page of the system (qPrintable), so the probe reads the bytes.
    param([byte[]]$Bytes)
    if ($Bytes.Length -ge 3 -and $Bytes[0] -eq 0xEF -and $Bytes[1] -eq 0xBB -and $Bytes[2] -eq 0xBF) { $Bytes = [byte[]]@($Bytes | Select-Object -Skip 3) }
    if (@($Bytes | Where-Object { $_ -gt 127 }).Count -eq 0) { return @{ name = 'ascii'; text = [System.Text.Encoding]::ASCII.GetString($Bytes) } }
    try { return @{ name = 'utf-8'; text = (New-Object System.Text.UTF8Encoding($false, $true)).GetString($Bytes) } }
    catch {
        return @{ name = 'ansi'; text = (Get-ProbeSystemEncoding).GetString($Bytes) }
    }
}

function Split-ProbeCsvRow {
    # The fields of a row, read from the right: client 6.2.0 does not escape a quote in the name. $null for a line that is not a row.
    param([string]$Line, [int]$Count)
    $fields = New-Object System.Collections.Generic.List[string]
    $rest = $Line
    for ($i = $Count - 1; $i -ge 1; $i--) {
        if ($rest -notmatch '^(.*),("[^"]*"|[^,"]*)$') { return $null }
        $fields.Insert(0, $Matches[2])
        $rest = $Matches[1]
    }
    if ($rest -notmatch '^"(.*)"$') { return $null }
    $fields.Insert(0, $Matches[1])
    return , $fields.ToArray()
}

function Get-ProbeNameShape {
    # A game name is home data: the report has only its shape.
    param([string]$Name)
    $invisible = New-Object System.Collections.Generic.List[string]
    foreach ($char in $Name.ToCharArray()) {
        $category = [string][System.Globalization.CharUnicodeInfo]::GetUnicodeCategory($char)
        $code = [int]$char
        if (@('Format', 'Control', 'PrivateUse') -contains $category -or ($category -eq 'SpaceSeparator' -and $code -ne 32) -or ($code -ge 0xFE00 -and $code -le 0xFE0F)) { $invisible.Add(('U+{0:X4}' -f $code)) }
    }
    return [ordered]@{
        length    = $Name.Length
        quotes    = @($Name.ToCharArray() | Where-Object { $_ -eq '"' }).Count
        commas    = @($Name.ToCharArray() | Where-Object { $_ -eq ',' }).Count
        nonAscii  = @($Name.ToCharArray() | Where-Object { [int]$_ -gt 127 }).Count
        invisible = $invisible.ToArray()
    }
}

function Get-ProbeBoxartShape {
    param([hashtable]$Context, [string]$Url)
    if ($Url.Length -eq 0 -or $Url -ceq $script:NoArtUrl) { return $Url }
    $pattern = '^file:/{2,3}[A-Za-z]:/Users/([^/]+)/' + [regex]::Escape($script:BoxartFolder) + '/([0-9A-Fa-f-]{36})/(\d{1,12})\.png$'
    $match = [regex]::Match(($Url -replace '%20', ' '), $pattern)
    if ($match.Success) {
        Add-ProbeKnown $Context $match.Groups[1].Value
        return 'file:///<user>/{0}/{1}/{2}.png' -f $script:BoxartFolder, (Get-ProbeToken $Context 'uuid' $match.Groups[2].Value), (Get-ProbeGameId $Context $match.Groups[3].Value)
    }
    if ($Url.StartsWith('file:')) { return '<boxart:file>' }
    if ($Url.StartsWith('qrc:')) { return '<boxart:qrc>' }
    return '<boxart:other>'
}

function ConvertFrom-ProbeCsv {
    # The output with markers, line by line, and the games with their raw names (for the client and the console only).
    param([hashtable]$Context, [string]$Text)
    $lines = New-Object System.Collections.Generic.List[string]
    $games = New-Object System.Collections.Generic.List[object]
    $columns = $null
    foreach ($line in @($Text -split "`r?`n" | Where-Object { $_.Length -gt 0 })) {
        if ($null -eq $columns) {
            if ($line -match '^Name\s*,') {
                $columns = @($line -split ',' | ForEach-Object { $_.Trim() })
                if ($line -ceq $script:CsvHeader) { $lines.Add($line) }
                else { $lines.Add((@($columns | ForEach-Object { Get-ProbeShapedText $_ '^[A-Za-z0-9 ]{1,40}$' }) -join ', ')) }
            }
            else { $lines.Add('<other-line:len={0}>' -f $line.Length) }
            continue
        }
        $fields = Split-ProbeCsvRow -Line $line -Count $columns.Count
        $idAt = [array]::IndexOf([string[]]$columns, 'ID')
        if ($null -eq $fields -or $idAt -lt 1 -or $fields[$idAt] -notmatch '^-?\d{1,12}$') { $lines.Add('<unparsed-row>'); continue }
        $name = $fields[0]
        $token = Get-ProbeToken $Context 'game' $name
        $id = Get-ProbeGameId $Context $fields[$idAt]
        $shown = New-Object System.Collections.Generic.List[string]
        $shown.Add('"' + $token + '"')
        for ($i = 1; $i -lt $columns.Count; $i++) {
            $field = $fields[$i]
            if ($i -eq $idAt) { $shown.Add([string]$id) }
            elseif ($field -cmatch '^(true|false)$') { $shown.Add($field) }
            elseif ($columns[$i] -ceq 'Boxart URL') { $shown.Add('"' + (Get-ProbeBoxartShape $Context ($field.Trim('"'))) + '"') }
            else { $shown.Add('<other>') }
        }
        $lines.Add(($shown -join ','))
        $games.Add(@{ name = $name; token = $token; id = $id })
    }
    return @{ lines = $lines.ToArray(); games = $games.ToArray(); hasHeader = ($null -ne $columns) }
}

function Invoke-ProbeList {
    # One `list` call: the record of the report and the games.
    param([hashtable]$Io, [hashtable]$Context, [string]$Exe, [string]$HostArgument)
    $run = & $Io.List $Exe (Get-ClientArguments -Verb list -HostArgument $HostArgument)
    $decoded = Get-ProbeTextEncoding -Bytes ([byte[]]$run.stdout)
    $csv = ConvertFrom-ProbeCsv -Context $Context -Text $decoded.text
    $errorText = ([string]$run.stderr).Trim()
    $class = 'other'
    if ($errorText.Length -eq 0) { $class = 'none' }
    elseif ($errorText -match 'Failed to connect') { $class = 'connectFailed' }
    elseif ($errorText -match 'not been paired|not paired') { $class = 'notPaired' }
    $record = [ordered]@{ exitCode = $run.exitCode; timedOut = $run.timedOut; seconds = $run.seconds; encoding = $decoded.name; stderr = $class; csv = $csv.lines }
    Write-Host ('  list: exit code {0}, {1} games, {2} s' -f $(if ($run.timedOut) { 'none (time limit)' } else { $run.exitCode }), $csv.games.Count, $run.seconds)
    return @{ record = $record; games = $csv.games; hasHeader = $csv.hasHeader }
}

# --- One start of a game. ---

function Invoke-ProbeStart {
    # Starts `stream`, watches the SDL_app window and the process, and asks the host once while the window is there. Times are from the start, in ms.
    param([hashtable]$Io, [string]$Exe, [string[]]$Arguments, [scriptblock]$Sample)
    $start = & $Io.Now
    $handle = & $Io.Start $Exe $Arguments
    $result = [ordered]@{ windowSeen = $false; windowSeenMs = $null; windowGoneMs = $null; exitedMs = $null; exitCode = $null; stoppedByProbe = $false; currentGameDuring = $null }
    $told = $false
    $sampled = $false
    try {
        while ($true) {
            $ms = (& $Io.Now) - $start
            if (& $Io.Exited $handle) {
                $result.exitedMs = $ms
                $result.exitCode = & $Io.ExitCode $handle
                if ($result.windowSeen -and $null -eq $result.windowGoneMs) { $result.windowGoneMs = $ms }
                break
            }
            $visible = & $Io.Window $handle
            if ($visible -and -not $result.windowSeen) { $result.windowSeen = $true; $result.windowSeenMs = $ms; Write-Host "  the stream window appeared after $ms ms" }
            if ($result.windowSeen -and $null -eq $result.windowGoneMs -and -not $visible) {
                # Two reads in a row, as the product judges it.
                & $Io.Sleep 100
                if (-not (& $Io.Window $handle)) { $result.windowGoneMs = $ms }
            }
            if (-not $result.windowSeen -and -not $told -and $ms -ge $script:NoWindowMs) {
                Write-Host 'No stream window after 45 s. If Moonlight shows a message, close it. Waiting for the client to end.'
                $told = $true
            }
            if ($result.windowSeen -and $null -eq $result.windowGoneMs -and -not $sampled -and $ms - $result.windowSeenMs -ge 3000) { $result.currentGameDuring = & $Sample; $sampled = $true }
            if ($ms -ge $script:StartLimitMs) {
                Write-Host 'The client did not end after 10 minutes. The probe stops it.'
                & $Io.Stop $handle
                $result.stoppedByProbe = $true
                break
            }
            & $Io.Sleep 100
        }
    }
    finally { if (-not (& $Io.Exited $handle)) { & $Io.Stop $handle } }
    return $result
}

# --- The leak scan and the report. ---

function Get-ProbeLeakKind {
    # '' for a text with no personal value, else the kind of the first one found.
    param([string]$Value, [string]$Leaf, [string[]]$Known)
    if ($Value -ceq $script:CsvHeader) { return '' }
    if ($Value -match '-----BEGIN') { return 'pem' }
    if ($Value -match '[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}') { return 'uuid' }
    if ($Value -match '(?<![0-9A-Fa-f])(?:[0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}(?![0-9A-Fa-f])') { return 'mac' }
    if ($Value -match '[0-9A-Fa-f]{32,}') { return 'hex' }
    if ($Value -match '[\\/]Users[\\/]') { return 'userPath' }
    if ($Value -match '(?<![0-9A-Za-z:])(?:[0-9A-Fa-f]{0,4}:){2,7}[0-9A-Fa-f]{0,4}(?![0-9A-Za-z:])') { return 'ipv6' }
    if (-not ($script:VersionFields -ccontains $Leaf -and $Value -match $script:VersionShape) -and $Value -match '(?<!\d)(?<!\d\.)(?:\d{1,3}\.){3}\d{1,3}(?!\.?\d)') { return 'ipv4' }
    $rest = [regex]::Replace($Value, '<(?:host|address|uuid|mac|cert|game)-\d+>|<user>', ' ')
    foreach ($phrase in $script:FixedPhrases) { $rest = $rest.Replace($phrase, ' ') }
    foreach ($item in $Known) {
        if ($rest -match ('(?<![\p{L}\p{N}_])' + [regex]::Escape($item) + '(?![\p{L}\p{N}_])')) { return 'known' }
    }
    return ''
}

function Find-ProbeLeaks {
    # The JSON paths of the report whose text holds a personal value.
    param($Node, [string]$Path = '$', [string]$Leaf = '', [string[]]$Known = @())
    if ($null -eq $Node) { return }
    if ($Node -is [string]) {
        if ((Get-ProbeLeakKind -Value $Node -Leaf $Leaf -Known $Known) -ne '') { $Path }
    }
    elseif ($Node -is [System.Collections.IDictionary]) {
        foreach ($key in @($Node.Keys)) { Find-ProbeLeaks -Node $Node[$key] -Path "$Path.$key" -Leaf $key -Known $Known }
    }
    elseif ($Node -is [System.Collections.IEnumerable]) {
        $i = 0
        foreach ($item in $Node) { Find-ProbeLeaks -Node $item -Path "$Path[$i]" -Leaf $Leaf -Known $Known; $i++ }
    }
}

function ConvertTo-ProbeJson {
    # Windows PowerShell 5.1 writes < > & ' as \u escapes; the markers stay readable.
    param($Report)
    $json = $Report | ConvertTo-Json -Depth 12
    return [regex]::Replace($json, '(?<!\\)((?:\\\\)*)\\u00(3c|3e|26|27)', { param($m) $m.Groups[1].Value + [char][Convert]::ToInt32($m.Groups[2].Value, 16) })
}

# --- The probe. ---

function Stop-ProbeRun {
    # A condition that is not met: a STEP line for every step, no report, exit code 2.
    param([System.Collections.Generic.HashSet[string]]$Ledger, [string]$Reason, [string]$Text)
    Write-Host $Text
    Write-UnfinishedSteps -Steps $Steps -Ledger $Ledger -Reason $Reason
    Write-Host "VERDICT could not run: ${Reason}: $Text"
}

function Invoke-ProbeMeasure {
    # The measurements after the conditions are met. It fills $Report and $Results as it goes, so a failure keeps the facts read before it.
    param([hashtable]$Io, [hashtable]$Context, [hashtable]$Client, [hashtable]$Store, [hashtable]$Target, $Info, [string]$GameName,
        [System.Collections.Specialized.OrderedDictionary]$Report, [hashtable]$Results)
    $machine = & $Io.Machine
    $Report.machine = [ordered]@{
        board   = Get-ProbeShapedText $machine.board '^[\w /\-().+]{1,64}$'
        model   = Get-ProbeShapedText $machine.model '^[\w /\-().+]{1,64}$'
        windows = Get-ProbeShapedText $machine.windows '^\d+\.\d+\.\d+$'
    }

    $version = & $Io.Version $Client.path
    $shownVersion = [ordered]@{}
    foreach ($field in @('ProductName', 'FileDescription', 'CompanyName', 'OriginalFilename', 'InternalName')) { $shownVersion[$field] = Get-ProbeShapedText $version[$field] '^[\w .\-()]{1,80}$' }
    foreach ($field in @('FileVersion', 'ProductVersion')) { $shownVersion[$field] = Get-ProbeShapedText $version[$field] $script:VersionShape }
    # Not Join-Path: it asks for the drive, and the self-test has a client on a drive that does not exist.
    $portable = [bool](& $Io.FileExists ([System.IO.Path]::Combine([System.IO.Path]::GetDirectoryName($Client.path), 'portable.dat')))
    $Report.client = [ordered]@{ pathKind = $Client.kind; portable = $portable; version = $shownVersion }
    if ($version.ProductName -or $version.FileVersion) { $Results['version'] = 'PASS' }

    $Report.store = [ordered]@{ present = $Store.present; hostCount = $Store.hosts.Count; entries = @($Store.entries) }
    if ($Store.present) { $Results['store'] = 'PASS' }
    $Report.hosts = @($Store.records | ForEach-Object { $_.shown })
    $Report.host = [ordered]@{ name = Get-ProbeToken $Context 'host' $Target.name; uuid = Get-ProbeToken $Context 'uuid' $Target.uuid; address = Get-ProbeToken $Context 'address' $Target.address; port = $Target.port }

    $Report.serverinfo = $Info
    if ($Info.parsed -and $Info.statusCode -ceq '200') { $Results['serverinfo'] = 'PASS' }

    $list = [ordered]@{ byName = @(); byUuid = $null; uuidAccepted = $null }
    $Report.list = $list
    $byName = $null
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        Write-Host "list by name, attempt $attempt"
        $run = Invoke-ProbeList -Io $Io -Context $Context -Exe $Client.path -HostArgument $Target.name
        $list.byName = @($list.byName) + @($run.record)
        if ($run.record.exitCode -eq 0 -and -not $run.record.timedOut) {
            $byName = $run
            if ($run.hasHeader) { $Results['list-name'] = 'PASS' }
            break
        }
    }

    if ($Target.uuid.Length -gt 0) {
        Write-Host 'list by uuid'
        $run = Invoke-ProbeList -Io $Io -Context $Context -Exe $Client.path -HostArgument $Target.uuid
        $list.byUuid = $run.record
        $list.uuidAccepted = ($run.record.exitCode -eq 0 -and -not $run.record.timedOut)
        if (-not $list.uuidAccepted -and $null -eq $byName) { $list.uuidAccepted = $null }
        if (-not $run.record.timedOut) { $Results['list-uuid'] = 'PASS' }
    }
    else { Write-Host 'The host has no uuid in the store, so list by uuid is skipped.' }

    $choices = @()
    if ($null -ne $byName) { $choices = @($byName.games | Where-Object { $_.id -ne 114514 }) }
    $Report.games = @()
    if ($null -ne $byName) { $Report.games = @($byName.games | ForEach-Object { [ordered]@{ game = $_.token; id = $_.id; name = Get-ProbeNameShape $_.name } }) }

    $chosen = $GameName
    if ($chosen.Length -gt 0 -and $choices.Count -gt 0) {
        $match = @($choices | Where-Object { $_.name -ieq $chosen })
        if ($match.Count -gt 0) { $chosen = $match[0].name }
        else { Write-Host "The game '$chosen' is not in the list. Choose one of the list."; $chosen = '' }
    }
    if ($chosen.Length -gt 0) { Add-ProbeKnown $Context $chosen }
    elseif ($choices.Count -eq 1) { $chosen = $choices[0].name }
    elseif ($choices.Count -gt 1) {
        for ($i = 0; $i -lt $choices.Count; $i++) { Write-Host ('  {0}) {1}' -f ($i + 1), $choices[$i].name) }
        $chosen = $choices[(Read-ProbeChoice -Io $Io -Prompt 'Game number' -Max $choices.Count) - 1].name
    }
    else { $chosen = ([string](& $Io.Ask 'Game name exactly as in Moonlight (empty to stop)')).Trim() }
    if ($chosen.Length -eq 0) { Write-Host 'No game was chosen, so the starts are skipped.'; return }
    $Report.selectedGame = Get-ProbeToken $Context 'game' $chosen
    Write-Host "game: $chosen"

    $hostKind = 'name'
    $hostArgument = $Target.name
    if ($list.uuidAccepted) { $hostKind = 'uuid'; $hostArgument = $Target.uuid }
    $Report.starts = @()
    for ($n = 1; $n -le $script:StartPlan.Count; $n++) {
        $ending = $script:StartPlan[$n - 1]
        $how = 'then disconnect with Ctrl+Alt+Shift+Q'
        if ($ending -eq 'quitInGame') { $how = 'then quit the game from its own menu' }
        Write-Host "Start $n of $($script:StartPlan.Count): play for about 30 s, $how."
        if (([string](& $Io.Ask 'Press Enter to start, or type q to stop')).Trim() -ieq 'q') { break }
        $sample = { Get-ProbeGameSample -Io $Io -Context $Context -Target $Target }
        $observed = Invoke-ProbeStart -Io $Io -Exe $Client.path -Arguments (Get-ClientArguments -Verb stream -HostArgument $hostArgument -GameName $chosen) -Sample $sample
        $after = Get-ProbeGameSample -Io $Io -Context $Context -Target $Target
        Write-Host ('  client exit code: {0}' -f $(if ($observed.stoppedByProbe) { 'none (stopped by the probe)' } else { $observed.exitCode }))
        $answer = Read-ProbeChoice -Io $Io -Prompt 'What happened? 1 = I disconnected, 2 = I quit the game, 3 = the game never appeared, 4 = something else' -Max 4
        $record = [ordered]@{ n = $n; hostArgument = $hostKind; ending = $ending; userSaid = @('disconnected', 'quitInGame', 'neverAppeared', 'other')[$answer - 1] }
        foreach ($key in $observed.Keys) { $record[$key] = $observed[$key] }
        $record.currentGameAfter = $after
        $Report.starts = @($Report.starts) + @($record)
    }
    if (@($Report.starts).Count -eq $script:StartPlan.Count) { $Results['starts'] = 'PASS' }
}

function Invoke-MoonlightProbe {
    # The whole run. Returns the exit code.
    param([Parameter(Mandatory)][hashtable]$Io, [Parameter(Mandatory)][string]$ReportDir, [string]$HostName = '', [string]$GameName = '')
    $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $context = New-ProbeContext
    $results = @{}
    foreach ($step in $Steps) { $results[$step] = 'FAIL' }
    $report = $null
    try {
        $identity = & $Io.Identity
        Add-ProbeKnown $context $identity.computer
        Add-ProbeKnown $context $identity.user
        $lock = & $Io.LockWait
        if ($lock) { Stop-ProbeRun $ledger 'lock' $lock; return 2 }
        $running = @(& $Io.Running)
        if ($running.Count -gt 0) { Stop-ProbeRun $ledger 'busy' "$($running -join ', ') is running. Close it and try again."; return 2 }
        $client = & $Io.Client
        if (-not (& $Io.FileExists $client.path)) { Stop-ProbeRun $ledger 'no-hardware:moonlight-client' "Moonlight.exe not found: $($client.path)"; return 2 }
        $store = Read-ProbeStore -Io $Io -Context $context
        $store.records = @($store.hosts | ForEach-Object { ConvertTo-ProbeHost -Context $context -Record $_ })
        $target = Select-ProbeHost -Io $Io -Context $context -Hosts $store.records -HostName $HostName
        if ($null -eq $target) { Stop-ProbeRun $ledger 'no-hardware:moonlight-host' 'No host: the store has none and no name was given.'; return 2 }
        Write-Host "host: $($target.name) ($($target.address):$($target.port))"
        $info = Get-ProbeServerInfo -Io $Io -Context $context -Target $target
        if ($null -eq $info) { Stop-ProbeRun $ledger 'no-hardware:moonlight-host' "The host $($target.address):$($target.port) does not answer. Turn it on and try again."; return 2 }
        $report = [ordered]@{ schemaVersion = 1 }
        Invoke-ProbeMeasure -Io $Io -Context $context -Client $client -Store $store -Target $target -Info $info -GameName $GameName -Report $report -Results $results
    }
    catch {
        Write-Host "PROBLEM $($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber))"
        # Only the type and the line: a message can hold a name.
        if ($null -ne $report) { $report.error = [ordered]@{ type = $_.Exception.GetType().Name; line = $_.InvocationInfo.ScriptLineNumber } }
    }

    $leaks = @()
    if ($null -ne $report) {
        $report.steps = [ordered]@{}
        foreach ($step in $Steps) { $report.steps[$step] = $results[$step] }
        if ($null -ne $Io.BeforeSave) { & $Io.BeforeSave $report }
        $leaks = @(Find-ProbeLeaks -Node $report -Known @($context.Known))
        foreach ($leak in $leaks) { Write-Host "PROBLEM leak at $leak" }
    }
    $path = ''
    if ($null -ne $report -and $leaks.Count -eq 0) {
        try {
            [void](New-Item -ItemType Directory -Path $ReportDir -Force -ErrorAction Stop)
            $file = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath((Join-Path $ReportDir 'moonlight-probe-report.json'))
            [System.IO.File]::WriteAllText($file, (ConvertTo-ProbeJson $report), (New-Object System.Text.UTF8Encoding($false)))
            $path = $file
        }
        catch { Write-Host "PROBLEM the report cannot be written ($($_.Exception.GetType().Name)). Pass -OutDir with a folder that you can write to." }
    }
    foreach ($step in $Steps) { Write-StepResult -Id $step -Result $results[$step] -Ledger $ledger }
    if ($leaks.Count -gt 0) { Write-Host 'VERDICT the report is not written: it would hold personal data. Report this to the team.'; return 1 }
    if ($path.Length -eq 0) { Write-Host 'VERDICT no report.'; return 1 }
    $failed = @($Steps | Where-Object { $results[$_] -ne 'PASS' })
    if ($failed.Count -gt 0) { Write-Host "VERDICT steps not measured: $($failed -join ', '). Report: $path"; return 1 }
    Write-Host "VERDICT all facts measured. Report: $path"
    return 0
}

# --- Self-test. ---

function Add-ProbeCase {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    $script:caseCount++
    if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $script:caseLedger }
    else { $script:caseFailed++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $script:caseLedger }
}

function Get-ProbeForbiddenUses {
    # A write into the registry, or a client verb other than `list` and `stream`, in the syntax tree of a script.
    param([System.Management.Automation.Language.Ast]$Ast)
    $writers = @('Set-ItemProperty', 'New-ItemProperty', 'Remove-ItemProperty', 'Rename-ItemProperty', 'Clear-ItemProperty', 'Clear-Item', 'reg', 'reg.exe', 'regedit', 'regedit.exe')
    $methods = @('SetValue', 'CreateSubKey', 'DeleteSubKey', 'DeleteSubKeyTree', 'DeleteValue')
    # Written in two parts, so this list is not a use of the verbs.
    $verbs = @(('qu' + 'it'), ('pa' + 'ir'))
    foreach ($node in $Ast.FindAll({ $true }, $true)) {
        $found = $false
        if ($node -is [System.Management.Automation.Language.CommandAst]) {
            $name = $node.GetCommandName()
            $found = $writers -contains $name -or (@('New-Item', 'Set-Item', 'Remove-Item') -contains $name -and $node.Extent.Text -match 'HKCU|HKLM|Registry')
        }
        elseif ($node -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $node.Member -is [System.Management.Automation.Language.StringConstantExpressionAst]) {
            $member = $node.Member.Value
            $found = $methods -contains $member -or ($member -eq 'OpenSubKey' -and @($node.Arguments).Count -ge 2 -and $node.Arguments[1].Extent.Text -ne '$false')
        }
        elseif ($node -is [System.Management.Automation.Language.StringConstantExpressionAst]) { $found = $verbs -contains $node.Value }
        if ($found) { '{0}: {1}' -f $node.Extent.StartLineNumber, $node.Extent.Text }
    }
}

function New-ProbeFake {
    # The state of one fake run, from the fixture. -Change replaces parts of it.
    param([hashtable]$Change = @{})
    $data = $script:Fixture
    $list = @{ exitCode = 0; lines = @($data.list.header) + @($data.list.rows); stderr = '' }
    $script:Fake = @{
        Now = 0; Exe = 'X:\fake\Moonlight.exe'; ExeExists = $true; Store = $data.store; Lock = ''; Running = @(); StorePresent = $true; ServerInfo = [string]$data.serverinfo.vibepollo
        ByName = @($list); ByUuid = @($list); Plans = @($data.starts); StartCount = 0; Stops = 0; BeforeSave = $null
        Answers = @('2') + @($data.starts | ForEach-Object { ''; [string]$_.answer })
        Asked = New-Object System.Collections.Generic.List[string]
        DataRequests = New-Object System.Collections.Generic.List[string]
        ListCalls = New-Object System.Collections.Generic.List[string]
        ServerInfoCalls = New-Object System.Collections.Generic.List[string]
        StartArguments = New-Object System.Collections.Generic.List[object]
    }
    foreach ($key in $Change.Keys) { $script:Fake[$key] = $Change[$key] }
}

function Get-ProbeFakeKey {
    # The key of the fixture store, or $null. The root key is "(root)": JSON objects take no empty property name here.
    param([string]$Path)
    if ($Path.Length -eq 0) { $Path = '(root)' }
    $property = $script:Fake.Store.PSObject.Properties[$Path]
    if ($null -eq $property) { return $null }
    return $property.Value
}

function Get-ProbeFakeValue {
    param([string]$Path, [string]$Name)
    return (Get-ProbeFakeKey $Path).PSObject.Properties[$Name].Value
}

function New-ProbeFakeIo {
    return @{
        Identity   = { @{ computer = [string]$script:Fixture.identity.computer; user = [string]$script:Fixture.identity.user } }
        Machine    = { @{ board = [string]$script:Fixture.machine.board; model = [string]$script:Fixture.machine.model; windows = [string]$script:Fixture.machine.windows } }
        LockWait   = { return $script:Fake.Lock }
        Running    = { return $script:Fake.Running }
        Client     = { @{ path = $script:Fake.Exe; kind = 'default' } }
        FileExists = { param($Path) $script:Fake.ExeExists -and $Path -eq $script:Fake.Exe }
        Version    = {
            $version = @{}
            foreach ($property in $script:Fixture.version.PSObject.Properties) { $version[$property.Name] = [string]$property.Value }
            return $version
        }
        KeyExists  = { param($Path) $script:Fake.StorePresent }
        SubKeys    = {
            param($Path)
            $prefix = ''
            if ($Path.Length -gt 0) { $prefix = "$Path\" }
            @($script:Fake.Store.PSObject.Properties.Name | Where-Object { $_ -ne '(root)' -and $_.Length -gt $prefix.Length -and $_.StartsWith($prefix) } | ForEach-Object { ($_.Substring($prefix.Length) -split '\\')[0] } | Sort-Object -Unique)
        }
        ValueNames = { param($Path) $key = Get-ProbeFakeKey $Path; if ($null -ne $key) { @($key.PSObject.Properties.Name) } }
        Kind       = { param($Path, $Name) [string](Get-ProbeFakeValue $Path $Name).kind }
        Data       = {
            param($Path, $Name)
            $script:Fake.DataRequests.Add("$Path|$Name")
            if ($Path -eq '') { throw "the data of the root value '$Name' was asked for" }
            $value = Get-ProbeFakeValue $Path $Name
            if ($value.kind -eq 'Binary') { return , ([byte[]]@([regex]::Matches([string]$value.hex, '..') | ForEach-Object { [Convert]::ToByte($_.Value, 16) })) }
            return $value.data
        }
        ServerInfo = { param($Address, $Port) $script:Fake.ServerInfoCalls.Add("$Address $Port"); return $script:Fake.ServerInfo }
        List       = {
            param($Exe, $Arguments)
            $script:Fake.ListCalls.Add($Arguments -join ' ')
            $queue = 'ByName'
            if ($Arguments[1] -match '^[0-9A-Fa-f]{8}-') { $queue = 'ByUuid' }
            $next = @($script:Fake[$queue])[0]
            if (@($script:Fake[$queue]).Count -gt 1) { $script:Fake[$queue] = @($script:Fake[$queue] | Select-Object -Skip 1) }
            $text = (@($next.lines) | ForEach-Object { "$_`r`n" }) -join ''
            return @{ exitCode = $next.exitCode; timedOut = [bool]$next.timedOut; seconds = 1.4; stdout = [System.Text.Encoding]::UTF8.GetBytes($text); stderr = $next.stderr }
        }
        Start      = {
            param($Exe, $Arguments)
            $script:Fake.StartArguments.Add($Arguments)
            $plan = @($script:Fake.Plans)[$script:Fake.StartCount]
            $script:Fake.StartCount++
            return @{ Plan = $plan; At = $script:Fake.Now; Stopped = $false }
        }
        Exited     = { param($Handle) $Handle.Stopped -or ($null -ne $Handle.Plan.exitAtMs -and ($script:Fake.Now - $Handle.At) -ge $Handle.Plan.exitAtMs) }
        ExitCode   = { param($Handle) $Handle.Plan.exitCode }
        Window     = {
            param($Handle)
            $ms = $script:Fake.Now - $Handle.At
            return ($ms -ne $Handle.Plan.hiddenAtMs -and $null -ne $Handle.Plan.windowAtMs -and $ms -ge $Handle.Plan.windowAtMs -and ($null -eq $Handle.Plan.windowGoneAtMs -or $ms -lt $Handle.Plan.windowGoneAtMs))
        }
        Stop       = { param($Handle) $Handle.Stopped = $true; $script:Fake.Stops++ }
        Now        = { $script:Fake.Now }
        Sleep      = { param($Milliseconds) $script:Fake.Now += $Milliseconds }
        Ask        = {
            param($Prompt)
            $script:Fake.Asked.Add($Prompt)
            if (@($script:Fake.Answers).Count -eq 0) { throw "no answer in the fixture for '$Prompt'" }
            $answer = @($script:Fake.Answers)[0]
            $script:Fake.Answers = @($script:Fake.Answers | Select-Object -Skip 1)
            return $answer
        }
        BeforeSave = $script:Fake.BeforeSave
    }
}

function Invoke-ProbeFakeRun {
    # One whole run on the fixture: exit code, console lines and the report file.
    param([hashtable]$Change = @{}, [string]$HostName = '', [string]$GameName = '')
    New-ProbeFake -Change $Change
    $folder = Join-Path $script:TestTemp ([Guid]::NewGuid().ToString('N'))
    $io = New-ProbeFakeIo
    $captured = @(& { Invoke-MoonlightProbe -Io $io -ReportDir $folder -HostName $HostName -GameName $GameName } 6>&1)
    $path = Join-Path $folder 'moonlight-probe-report.json'
    $text = $null
    $report = $null
    if (Test-Path -LiteralPath $path) { $text = [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8); $report = $text | ConvertFrom-Json }
    $lines = @($captured | Where-Object { $_ -is [System.Management.Automation.InformationRecord] } | ForEach-Object { [string]$_.MessageData })
    return @{ code = @($captured | Where-Object { $_ -is [int] })[-1]; lines = $lines; text = $text; report = $report; stepLines = (@($lines | Where-Object { $_ -like 'STEP *' }) -join '; ') }
}

function Get-ProbeStepLines {
    # The six STEP lines with one result; -Fail names the steps that have FAIL.
    param([string]$Result = 'PASS', [string[]]$Fail = @())
    return (@($Steps | ForEach-Object { if ($Fail -contains $_) { "STEP $_ FAIL" } else { "STEP $_ $Result" } }) -join '; ')
}

function Invoke-ProbeSelfTestRuns {
    $data = $script:Fixture
    $product = @('--display-mode', 'borderless', '--mute-on-focus-loss') -join ' '
    $uuid = [string]$data.store.'hosts\1'.uuid.data

    $run = Invoke-ProbeFakeRun
    Add-ProbeCase 'full-run-six-pass-exit-0' ($run.code -eq 0 -and $run.stepLines -ceq (Get-ProbeStepLines)) "code $($run.code), $($run.stepLines); $($run.lines -join ' / ')"
    $parts = @('schemaVersion', 'machine', 'client', 'store', 'hosts', 'host', 'serverinfo', 'list', 'games', 'selectedGame', 'starts')
    $report = $run.report
    $missing = @($parts | Where-Object { $null -eq $report -or $null -eq $report.PSObject.Properties[$_] })
    Add-ProbeCase 'full-run-report-has-all-parts' ($missing.Count -eq 0 -and @($report.starts).Count -eq 5 -and @($report.games).Count -eq 4 -and $report.list.uuidAccepted -eq $true) "missing [$($missing -join ', ')], starts $(@($report.starts).Count)"
    $second = @($report.starts)[1]
    Add-ProbeCase 'full-run-start-facts' ($second.windowSeen -and $second.windowSeenMs -eq 1800 -and $second.windowGoneMs -eq 30000 -and $second.exitedMs -eq 30400 -and $second.exitCode -eq 0 -and $second.userSaid -ceq 'disconnected' -and @($report.starts)[4].exitCode -eq 1 -and @($report.starts)[2].ending -ceq 'quitInGame' -and $second.currentGameDuring.state -ceq 'SUNSHINE_SERVER_FREE') ($second | ConvertTo-Json -Compress -Depth 4)
    $streams = @($script:Fake.StartArguments | ForEach-Object { $_ -join ' ' } | Sort-Object -Unique)
    Add-ProbeCase 'full-run-stream-has-the-product-arguments' ($streams.Count -eq 1 -and $streams[0] -ceq "stream $uuid Wyscig Atrap $product") ($streams -join ' | ')

    $personal = @([string]$data.identity.computer, [string]$data.identity.user, 'zenon', 'STRIMOWY', '192.168.77.41', '203.0.113.9', '2001:db8', 'DE:AD:BE:EF', 'DEADBEEF', $uuid, 'ABCDEF01-2345', '0123456789ABCDEF', '-----BEGIN', 'ATRAPA', '/Users', '\Users', 'Zmyslona', 'Wyscig', 'Robot', 'Puzzle', '1111111', '2222222')
    $found = @($personal | Where-Object { $null -eq $run.text -or $run.text.IndexOf($_, [System.StringComparison]::OrdinalIgnoreCase) -ge 0 })
    Add-ProbeCase 'personal-data-is-not-in-the-report' ($found.Count -eq 0) ("found: " + ($found -join ', '))
    $markers = @('<host-1>', '<uuid-1>', '<mac-1>', '<cert-1>', '<address-1>', '<game-1>', '<user>')
    $absent = @($markers | Where-Object { $null -eq $run.text -or -not $run.text.Contains($_) })
    Add-ProbeCase 'personal-data-has-markers' ($absent.Count -eq 0) ("absent: " + ($absent -join ', '))
    $stored = @($report.hosts)[0]
    Add-ProbeCase 'personal-data-same-value-same-marker' ($stored.localaddress -ceq $stored.manualaddress -and $report.host.address -ceq $stored.localaddress -and $stored.remoteaddress -cne $stored.localaddress -and $report.host.uuid -ceq $stored.uuid) ($stored | ConvertTo-Json -Compress)

    $asked = @($script:Fake.DataRequests)
    $rootAsked = @($asked | Where-Object { $_ -notmatch '^hosts\\\d+\|' })
    $rootRows = @($report.store.entries | Where-Object { $_.path -eq '' -and @('key', 'certificate', 'uniqueid') -contains $_.name -and @($_.kinds) -contains 'String' -and $null -eq $_.PSObject.Properties['encoding'] })
    Add-ProbeCase 'client-key-only-name-and-type' ($rootAsked.Count -eq 0 -and $asked.Count -gt 0 -and $rootRows.Count -eq 3) "asked [$($rootAsked -join ', ')], rows $($rootRows.Count)"
    $mac = @($report.store.entries | Where-Object { $_.path -ceq 'hosts\#' -and $_.name -ceq 'mac' })
    $certificate = @($report.store.entries | Where-Object { $_.path -ceq 'hosts\#' -and $_.name -ceq 'srvcert' })
    $apps = @($report.store.entries | Where-Object { $_.path -ceq 'hosts\#\apps\#' -and $_.name -ceq 'name' })
    Add-ProbeCase 'store-entries-with-kinds-and-encodings' (@($mac[0].encoding) -contains 'binary' -and @($certificate[0].encoding) -contains 'byteArrayText' -and $apps[0].count -eq 2 -and $null -eq $apps[0].PSObject.Properties['encoding']) ($report.store.entries | ConvertTo-Json -Compress)

    $run = Invoke-ProbeFakeRun -Change @{ ServerInfo = [string]$data.serverinfo.sunshine }
    $report = $run.report
    Add-ProbeCase 'sunshine-running-game-has-the-id-of-the-list' ($run.code -eq 0 -and $report.serverinfo.values.currentgame -eq @($report.games)[1].id -and @($report.starts)[0].currentGameAfter.currentgame -eq @($report.games)[1].id -and $report.serverinfo.values.state -ceq 'SUNSHINE_SERVER_BUSY') "code $($run.code), $($run.text)"
    Add-ProbeCase 'version-like-ipv4-stays' ($run.text.Contains('7.1.431.-1') -and $run.text.Contains('6.2.0.0') -and $run.text.Contains('3.23.0.74')) $run.text

    $computer = [string]$data.identity.computer
    $run = Invoke-ProbeFakeRun -Change @{ BeforeSave = { param($Report) $Report.client.version.ProductName = 'Moonlight on ' + $script:Fixture.identity.computer } }
    $problems = @($run.lines | Where-Object { $_ -like 'PROBLEM*' })
    Add-ProbeCase 'leak-writes-no-report' ($run.code -eq 1 -and $null -eq $run.text -and $problems.Count -eq 1 -and $problems[0] -ceq 'PROBLEM leak at $.client.version.ProductName' -and -not $problems[0].Contains($computer)) "code $($run.code), problems [$($problems -join ' | ')]"
    $planted = [ordered]@{ a = $uuid; b = 'x 192.168.0.10 y'; c = 'fe80::1'; d = '00-1A-2B-3C-4D-5E'; e = '-----BEGIN PUBLIC KEY-----'; f = ('a1' * 16); g = 'D:\Users\someone'; h = 'a STRIMOWY-TEST b'; FileVersion = '6.2.0.0'; i = '6.2.0.0'; j = @('clean', '<host-1>') }
    $leaks = @(Find-ProbeLeaks -Node $planted -Known @('STRIMOWY-TEST', 'host'))
    Add-ProbeCase 'leak-scan-finds-every-kind' (($leaks -join ' ') -ceq '$.a $.b $.c $.d $.e $.f $.g $.h $.i') ($leaks -join ' ')

    $failed = @{ exitCode = -1; lines = @(); stderr = "Failed to connect to STRIMOWY-TEST`r`n" }
    $run = Invoke-ProbeFakeRun -Change @{ ByUuid = @($failed) }
    $streams = @($script:Fake.StartArguments | ForEach-Object { $_[1] } | Sort-Object -Unique)
    Add-ProbeCase 'uuid-not-accepted-stream-gets-the-name' ($run.code -eq 0 -and $run.stepLines -ceq (Get-ProbeStepLines) -and $run.report.list.uuidAccepted -eq $false -and $run.report.list.byUuid.stderr -ceq 'connectFailed' -and ($streams -join ',') -ceq 'STRIMOWY-TEST' -and @($run.report.starts)[0].hostArgument -ceq 'name') "code $($run.code), $($run.stepLines), hosts [$($streams -join ',')]"

    $plain = @($data.starts | ForEach-Object { ''; [string]$_.answer })
    $run = Invoke-ProbeFakeRun -Change @{ ByName = @($failed, @{ exitCode = 1; lines = @(); stderr = 'boom' }, $failed); Answers = @('Wyscig Atrap') + $plain }
    $classes = @($run.report.list.byName | ForEach-Object { $_.stderr }) -join ','
    Add-ProbeCase 'list-by-name-three-failed-attempts' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'list-name') -and $classes -ceq 'connectFailed,other,connectFailed' -and $script:Fake.Asked[0] -ceq 'Game name exactly as in Moonlight (empty to stop)' -and -not $run.text.Contains('boom') -and @($run.report.starts).Count -eq 5) "code $($run.code), $($run.stepLines), [$classes]"
    $listed = @{ exitCode = 0; lines = @($data.list.header) + @($data.list.rows); stderr = '' }
    $run = Invoke-ProbeFakeRun -Change @{ ByName = @($failed, $listed) }
    Add-ProbeCase 'list-by-name-second-attempt-passes' ($run.code -eq 0 -and @($run.report.list.byName).Count -eq 2) "code $($run.code), $($run.stepLines)"

    $run = Invoke-ProbeFakeRun -Change @{ ByName = @(@{ exitCode = 0; lines = @($data.list.header) + @($data.list.hardRows); stderr = '' }); Answers = $plain }
    $report = $run.report
    $shape = @($report.games)[0].name
    $rows = @($report.list.byName[0].csv)
    Add-ProbeCase 'hard-csv-name-shape' ($run.code -eq 0 -and $shape.quotes -eq 2 -and $shape.commas -eq 1 -and $shape.nonAscii -eq 2 -and @($shape.invisible) -contains 'U+200B' -and -not $run.text.Contains('cudz')) ($shape | ConvertTo-Json -Compress)
    Add-ProbeCase 'hard-csv-bad-row-and-list-denied-id' ($rows[2] -ceq '<unparsed-row>' -and $rows[3].Contains('",114514,false,') -and $script:Fake.Asked.Count -eq 10) ($rows -join ' | ')
    $ansi = [byte[]]@(0x22, 0xB9, 0x22)
    Add-ProbeCase 'list-bytes-encoding' ((Get-ProbeTextEncoding ([byte[]]@(0x41))).name -ceq 'ascii' -and (Get-ProbeTextEncoding ([System.Text.Encoding]::UTF8.GetBytes([string][char]0x0105))).name -ceq 'utf-8' -and (Get-ProbeTextEncoding $ansi).name -ceq 'ansi') 'wrong encoding'

    $run = Invoke-ProbeFakeRun -Change @{ Plans = @([pscustomobject]@{ windowAtMs = $null; windowGoneAtMs = $null; exitAtMs = 50000; exitCode = 1 }); Answers = @('2', '', '3', 'q') }
    $first = @($run.report.starts)[0]
    $messages = @($run.lines | Where-Object { $_ -like 'No stream window after 45 s*' })
    Add-ProbeCase 'start-without-stream-window' ($first.windowSeen -eq $false -and $null -eq $first.windowSeenMs -and $first.exitCode -eq 1 -and $first.userSaid -ceq 'neverAppeared' -and $first.exitedMs -eq 50000 -and $messages.Count -eq 1) "$($first | ConvertTo-Json -Compress -Depth 4), messages $($messages.Count)"

    $run = Invoke-ProbeFakeRun -Change @{ Plans = @([pscustomobject]@{ windowAtMs = 2000; windowGoneAtMs = $null; exitAtMs = $null; exitCode = $null }); Answers = @('2', '', '4', 'q') }
    $first = @($run.report.starts)[0]
    Add-ProbeCase 'client-that-does-not-end-is-stopped' ($first.stoppedByProbe -eq $true -and $null -eq $first.exitCode -and $script:Fake.Stops -eq 1 -and $script:Fake.Now -ge 600000) "$($first | ConvertTo-Json -Compress -Depth 4), stops $($script:Fake.Stops)"

    $run = Invoke-ProbeFakeRun -Change @{ Answers = @('2', '', '1', '', '1', 'q') }
    Add-ProbeCase 'series-stopped-after-two-starts' ($run.code -eq 1 -and @($run.report.starts).Count -eq 2 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'starts')) "code $($run.code), $($run.stepLines)"

    $run = Invoke-ProbeFakeRun -Change @{ StorePresent = $false; Answers = @('') }
    Add-ProbeCase 'no-store-and-no-host-name' ($run.code -eq 2 -and $null -eq $run.text -and $run.stepLines -ceq (Get-ProbeStepLines 'NOT-APPLICABLE no-hardware:moonlight-host') -and $script:Fake.Asked[0] -ceq 'Host name or IP address (empty to stop)') "code $($run.code), $($run.stepLines)"

    $conditions = @(
        @{ name = 'no-client'; change = @{ ExeExists = $false }; step = 'NOT-APPLICABLE no-hardware:moonlight-client'; console = 'Moonlight.exe not found' },
        @{ name = 'host-silent'; change = @{ ServerInfo = $null }; step = 'NOT-APPLICABLE no-hardware:moonlight-host'; console = 'does not answer' },
        @{ name = 'busy'; change = @{ Running = @('MediaStation') }; step = 'COULD-NOT-RUN busy'; console = 'MediaStation is running' },
        @{ name = 'lock'; change = @{ Lock = 'foreground.lock still held after 240 minutes' }; step = 'COULD-NOT-RUN lock'; console = 'foreground.lock still held' }
    )
    foreach ($condition in $conditions) {
        $run = Invoke-ProbeFakeRun -Change $condition.change
        $said = @($run.lines | Where-Object { $_.Contains($condition.console) })
        Add-ProbeCase "condition-$($condition.name)-could-not-run" ($run.code -eq 2 -and $null -eq $run.text -and $run.stepLines -ceq (Get-ProbeStepLines $condition.step) -and $said.Count -ge 1 -and $script:Fake.StartCount -eq 0 -and $script:Fake.ListCalls.Count -eq 0) "code $($run.code), $($run.lines -join ' / ')"
    }
}

function Get-ProbeFixtureStore {
    # A copy of the fixture store, for a run that changes it.
    return $script:Fixture.store | ConvertTo-Json -Depth 8 | ConvertFrom-Json
}

function Invoke-ProbeSelfTestChoices {
    $data = $script:Fixture
    $plain = @($data.starts | ForEach-Object { ''; [string]$_.answer })
    $listed = @{ exitCode = 0; lines = @($data.list.header) + @($data.list.rows); stderr = '' }

    $store = Get-ProbeFixtureStore
    $second = [pscustomobject]@{
        hostname     = [pscustomobject]@{ kind = 'String'; data = 'DRUGI-TEST' }
        uuid         = [pscustomobject]@{ kind = 'String'; data = 'AAAAAAAA-1111-2222-3333-444444444444' }
        localaddress = [pscustomobject]@{ kind = 'String'; data = '192.168.77.42' }
    }
    $store | Add-Member -NotePropertyName 'hosts\2' -NotePropertyValue $second
    $run = Invoke-ProbeFakeRun -Change @{ Store = $store; Answers = @('2', '2') + $plain }
    $calls = $script:Fake.ListCalls -join '; '
    Add-ProbeCase 'two-hosts-the-user-chooses' ($run.code -eq 0 -and $calls -ceq 'list DRUGI-TEST --csv; list AAAAAAAA-1111-2222-3333-444444444444 --csv' -and $script:Fake.Asked[0] -ceq 'Host number' -and -not $run.text.Contains('DRUGI')) "code $($run.code), calls [$calls]"
    $run = Invoke-ProbeFakeRun -Change @{ Store = $store; Answers = $plain } -HostName '192.168.77.42' -GameName 'robot z fixture'
    $streams = @($script:Fake.StartArguments | ForEach-Object { '{0} {1}' -f $_[1], $_[2] } | Sort-Object -Unique) -join '; '
    Add-ProbeCase 'host-by-address-and-game-by-name' ($run.code -eq 0 -and $streams -ceq 'AAAAAAAA-1111-2222-3333-444444444444 Robot z Fixture') "code $($run.code), streams [$streams]"
    $run = Invoke-ProbeFakeRun -Change @{ Answers = @('3') + $plain } -GameName 'No Such Game'
    $streams = @($script:Fake.StartArguments | ForEach-Object { $_[2] } | Sort-Object -Unique) -join '; '
    Add-ProbeCase 'game-that-is-not-in-the-list-is-asked-again' ($run.code -eq 0 -and $streams -ceq 'Robot z Fixture' -and $script:Fake.Asked[0] -ceq 'Game number') "code $($run.code), streams [$streams]"

    $store = Get-ProbeFixtureStore
    $store.'hosts\1'.PSObject.Properties.Remove('uuid')
    $run = Invoke-ProbeFakeRun -Change @{ Store = $store }
    Add-ProbeCase 'host-without-uuid-fails-list-uuid' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'list-uuid') -and $null -eq $run.report.list.uuidAccepted -and @($run.report.starts)[0].hostArgument -ceq 'name') "code $($run.code), $($run.stepLines)"
    $hung = @{ exitCode = $null; timedOut = $true; lines = @(); stderr = '' }
    $run = Invoke-ProbeFakeRun -Change @{ ByUuid = @($hung) }
    Add-ProbeCase 'list-by-uuid-time-limit-fails-the-step' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'list-uuid') -and $run.report.list.byUuid.timedOut -eq $true -and $run.report.list.uuidAccepted -eq $false) "code $($run.code), $($run.stepLines)"
    $failed = @{ exitCode = -1; lines = @(); stderr = '' }
    $run = Invoke-ProbeFakeRun -Change @{ ByName = @($failed); ByUuid = @($failed); Answers = @('Wyscig Atrap') + $plain }
    Add-ProbeCase 'uuid-unknown-when-the-name-fails-too' ($run.code -eq 1 -and $null -eq $run.report.list.uuidAccepted) "code $($run.code), $($run.report.list.uuidAccepted)"
    $noHeader = @{ exitCode = 0; lines = @('something else'); stderr = '' }
    $run = Invoke-ProbeFakeRun -Change @{ ByName = @($noHeader); Answers = @('Wyscig Atrap') + $plain }
    Add-ProbeCase 'list-without-header-fails-list-name' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'list-name') -and @($run.report.list.byName).Count -eq 1) "code $($run.code), $($run.stepLines)"

    $run = Invoke-ProbeFakeRun -Change @{ ServerInfo = ([string]$data.serverinfo.vibepollo).Replace('status_code="200"', 'status_code="401"'); ByName = @($listed) }
    Add-ProbeCase 'serverinfo-with-an-error-status-fails' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'serverinfo') -and $run.report.serverinfo.statusCode -ceq '401') "code $($run.code), $($run.stepLines)"

    # The fake has no answer after Enter, so the first question after the first start throws.
    $run = Invoke-ProbeFakeRun -Change @{ Answers = @('2', '') }
    $problems = @($run.lines | Where-Object { $_ -like 'PROBLEM no answer*' })
    Add-ProbeCase 'failure-in-the-middle-keeps-the-facts' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'starts') -and @($run.report.list.byName).Count -eq 1 -and $run.report.error.line -gt 0 -and $problems.Count -eq 1) "code $($run.code), $($run.stepLines), $($run.lines -join ' / ')"

    $uris = @((Get-ProbeServerInfoUri -Address '192.168.1.5' -Port 48000), (Get-ProbeServerInfoUri -Address 'fe80::1%12' -Port 47989))
    Add-ProbeCase 'serverinfo-address-in-the-url' ($uris[0] -ceq 'http://192.168.1.5:48000/serverinfo' -and $uris[1] -ceq 'http://[fe80::1%2512]:47989/serverinfo' -and ([uri]$uris[1]).Port -eq 47989) ($uris -join ' | ')
}

function Invoke-ProbeSelfTestReads {
    # What the run asks the host, how it judges the window, and where it writes.
    $data = $script:Fixture
    $store = Get-ProbeFixtureStore
    $store.'hosts\1'.PSObject.Properties.Remove('localaddress')
    $store.'hosts\1' | Add-Member -NotePropertyName 'manualport' -NotePropertyValue ([pscustomobject]@{ kind = 'DWord'; data = 48010 }) -Force
    $run = Invoke-ProbeFakeRun -Change @{ Store = $store }
    $asked = @($script:Fake.ServerInfoCalls | Sort-Object -Unique) -join '; '
    Add-ProbeCase 'serverinfo-asks-the-manual-address-and-port' ($run.code -eq 0 -and $asked -ceq '192.168.77.41 48010') "code $($run.code), asked [$asked]"

    $plans = @($data.starts | ConvertTo-Json -Depth 8 | ConvertFrom-Json | ForEach-Object { $_ })
    $plans[1] | Add-Member -NotePropertyName 'hiddenAtMs' -NotePropertyValue 5000
    $run = Invoke-ProbeFakeRun -Change @{ Plans = $plans }
    $second = @($run.report.starts)[1]
    Add-ProbeCase 'one-hidden-read-does-not-end-the-window' ($second.windowGoneMs -eq 30000) "windowGoneMs $($second.windowGoneMs)"
    Add-ProbeCase 'report-has-the-step-results' ($run.report.steps.'list-uuid' -ceq 'PASS' -and @($run.report.steps.PSObject.Properties).Count -eq 6) ($run.report.steps | ConvertTo-Json -Compress)

    $blocker = Join-Path $script:TestTemp 'not-a-folder'
    [System.IO.File]::WriteAllText($blocker, 'x')
    New-ProbeFake
    $io = New-ProbeFakeIo
    $captured = @(& { Invoke-MoonlightProbe -Io $io -ReportDir (Join-Path $blocker 'out') } 6>&1)
    $lines = @($captured | ForEach-Object { [string]$_ })
    $code = @($captured | Where-Object { $_ -is [int] })[-1]
    Add-ProbeCase 'report-that-cannot-be-written' ($code -eq 1 -and @($lines -like 'PROBLEM the report cannot be written*').Count -eq 1 -and @($lines -like 'STEP *').Count -eq 6 -and $lines -ccontains 'VERDICT no report.') "code $code, $($lines -join ' / ')"
}

function Invoke-ProbeSelfTestLive {
    # The live entries that read only this process, a temporary folder and programs of Windows with no window.
    $io = New-ProbeLiveIo
    $identity = & $io.Identity
    $machine = & $io.Machine
    Add-ProbeCase 'live-identity-and-machine' ($identity.computer -ceq $env:COMPUTERNAME -and $identity.user -ceq $env:USERNAME -and $machine.windows -match '^\d+\.\d+\.\d+$' -and @(& $io.Running | Where-Object { @('MediaStation', 'Moonlight') -notcontains $_ }).Count -eq 0) "computer $($identity.computer), windows $($machine.windows)"

    $savedExe = $script:MoonlightExe
    $savedData = $env:LOCALAPPDATA
    $fake = Join-Path $script:TestTemp 'local'
    try {
        $env:LOCALAPPDATA = $fake
        $script:MoonlightExe = Join-Path $fake 'Moonlight.exe'
        $given = & $io.Client
        $script:MoonlightExe = ''
        $default = & $io.Client
        [void](New-Item -ItemType Directory -Path (Join-Path $fake 'MediaStation\config') -Force)
        [System.IO.File]::WriteAllText((Join-Path $fake 'MediaStation\config\settings.json'), '{ "moonlightExe": "D:\\apps\\Moonlight.exe" }')
        $configured = & $io.Client
        Set-CheckContext -LockPath (Join-Path $fake 'foreground.lock')
        $lock = & $io.LockWait
        Add-ProbeCase 'live-client-and-lock' ($given.kind -ceq 'parameter' -and $given.path -ceq (Join-Path $fake 'Moonlight.exe') -and $default.kind -ceq 'default' -and $configured.kind -ceq 'settings' -and $configured.path -ceq 'D:\apps\Moonlight.exe' -and $lock -ceq '') "given $($given.kind), default $($default.kind), configured $($configured.path), lock '$lock'"
    }
    finally {
        $script:MoonlightExe = $savedExe
        $env:LOCALAPPDATA = $savedData
        Set-CheckContext -LockPath (Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock')
    }

    # wscript.exe has no console: the live start opens no window.
    Initialize-ProbeWindowType
    $wscript = Join-Path $env:SystemRoot 'System32\wscript.exe'
    $quick = Join-Path $script:TestTemp 'quit3.js'
    $slow = Join-Path $script:TestTemp 'sleep.js'
    [System.IO.File]::WriteAllText($quick, 'WScript.Quit(3);')
    [System.IO.File]::WriteAllText($slow, 'WScript.Sleep(60000);')
    $observed = Invoke-ProbeStart -Io $io -Exe $wscript -Arguments @('//B', '//Nologo', $quick) -Sample { $null }
    Add-ProbeCase 'live-start-reads-the-exit-code' ($observed.exitCode -eq 3 -and -not $observed.windowSeen -and -not $observed.stoppedByProbe -and $observed.exitedMs -ge 0) ($observed | ConvertTo-Json -Compress)
    $handle = & $io.Start $wscript @('//B', '//Nologo', $slow)
    $visible = & $io.Window $handle
    $ran = -not (& $io.Exited $handle)
    & $io.Stop $handle
    Add-ProbeCase 'live-start-stops-its-process' ($ran -and -not $visible -and (& $io.Exited $handle)) "ran $ran, window $visible"

    $parent = Join-Path $script:TestTemp 'parent.js'
    $child = Join-Path $script:TestTemp 'child.js'
    [System.IO.File]::WriteAllText($child, 'WScript.Sleep(60000);')
    [System.IO.File]::WriteAllText($parent, "new ActiveXObject('WScript.Shell').Run('wscript.exe //B //Nologo `"$($child.Replace('\', '\\'))`"', 0, false); WScript.Sleep(60000);")
    $handle = & $io.Start $wscript @('//B', '//Nologo', $parent)
    $childIds = @()
    for ($i = 0; $i -lt 50 -and $childIds.Count -eq 0; $i++) {
        Start-Sleep -Milliseconds 100
        $childIds = @(Get-CimInstance Win32_Process -Filter "ParentProcessId = $($handle.Process.Id)" | ForEach-Object { [int]$_.ProcessId })
    }
    & $io.Stop $handle
    $left = $childIds
    for ($i = 0; $i -lt 50 -and $left.Count -gt 0; $i++) { Start-Sleep -Milliseconds 100; $left = @($left | Where-Object { $null -ne (Get-Process -Id $_ -ErrorAction SilentlyContinue) }) }
    Add-ProbeCase 'live-stop-ends-the-child-too' ($childIds.Count -gt 0 -and $left.Count -eq 0) "children $($childIds.Count), left $($left.Count)"
}

function Invoke-ProbeSelfTestProcesses {
    # The real functions on harmless programs of Windows. No Moonlight, no network, no key of the current user.
    $cmd = Join-Path $env:SystemRoot 'System32\cmd.exe'
    foreach ($code in @(3, -1)) {
        $process = Start-ProbeProcess -FilePath $cmd -Arguments @('/c', 'exit', [string]$code)
        $ended = $process.WaitForExit(30000)
        $name = 'process-exit-code-3'
        if ($code -lt 0) { $name = 'process-exit-code-minus-1' }
        Add-ProbeCase $name ($ended -and $process.ExitCode -eq $code) "exit code $($process.ExitCode)"
    }
    $saved = $env:__COMPAT_LAYER
    try {
        $env:__COMPAT_LAYER = 'RunAsInvoker'
        $process = Start-ProbeProcess -FilePath $cmd -Arguments @('/c', 'if', 'defined', '__COMPAT_LAYER', '(exit', '9)', 'else', '(exit', '3)')
        $ended = $process.WaitForExit(30000)
        Add-ProbeCase 'process-child-has-no-compat-layer' ($ended -and $process.ExitCode -eq 3 -and $env:__COMPAT_LAYER -ceq 'RunAsInvoker') "exit code $($process.ExitCode), this process '$($env:__COMPAT_LAYER)'"
    }
    finally { $env:__COMPAT_LAYER = $saved }

    $io = New-ProbeLiveIo
    $script:TempDir = Join-Path $script:TestTemp 'list'
    $run = & $io.List $cmd @('/c', 'echo', 'Name')
    Add-ProbeCase 'process-list-reads-the-output-bytes' ($run.exitCode -eq 0 -and -not $run.timedOut -and [System.Text.Encoding]::ASCII.GetString($run.stdout).TrimEnd() -ceq 'Name' -and $run.stderr -eq '') "exit $($run.exitCode), out [$([System.Text.Encoding]::ASCII.GetString($run.stdout))]"
    $powershell = (Get-Process -Id $PID).Path
    $process = Start-ProbeProcess -FilePath $powershell -Arguments @('-NoProfile', '-NonInteractive', '-Command', 'Start-Sleep -Seconds 60') -OutPath (Join-Path $script:TestTemp 'sleep.out') -ErrPath (Join-Path $script:TestTemp 'sleep.err')
    Stop-ProbeTree -Process $process
    Add-ProbeCase 'process-probe-stops-its-own-process' ($process.HasExited) "pid $($process.Id) still runs"
    $version = & $io.Version $cmd
    Add-ProbeCase 'version-resource-of-a-file' ($version.ProductName.Length -gt 0 -and $version.FileVersion.Length -gt 0) ($version | ConvertTo-Json -Compress)

    $hive = $script:StoreHive
    $root = $script:StoreRoot
    try {
        $script:StoreHive = [Microsoft.Win32.Registry]::LocalMachine
        $script:StoreRoot = 'SOFTWARE\Microsoft\Windows NT'
        $names = @(& $io.ValueNames 'CurrentVersion')
        $kind = & $io.Kind 'CurrentVersion' 'ProductName'
        $value = & $io.Data 'CurrentVersion' 'ProductName'
        Add-ProbeCase 'registry-reader-on-a-machine-key' ((& $io.KeyExists '') -and -not (& $io.KeyExists 'NoSuchKey') -and @(& $io.SubKeys '') -contains 'CurrentVersion' -and $names -contains 'ProductName' -and $kind -ceq 'String' -and ([string]$value).Length -gt 0) "kind $kind, value $value"
    }
    finally { $script:StoreHive = $hive; $script:StoreRoot = $root }

    Initialize-ProbeWindowType
    Add-ProbeCase 'window-type-compiles' (@([MoonlightProbe.Native]::VisibleClassesOfPids([int[]]@())).Count -eq 0) 'windows for no pid'

    # AD-21: the probe as a child with no variable of the live run and no -Manual. The client path does not exist, so a broken gate starts nothing.
    $owner = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
    $folder = Join-Path $script:TestTemp 'gate'
    $outPath = Join-Path $script:TestTemp 'gate.out'
    try {
        Set-ForegroundLockEnvOwner $null
        $arguments = @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', $PSCommandPath, '-MoonlightExe', (Join-Path $script:TestTemp 'no-client.exe'), '-OutDir', $folder, '-LockWaitMinutes', '1')
        $process = Start-ProbeProcess -FilePath $powershell -Arguments $arguments -OutPath $outPath -ErrPath (Join-Path $script:TestTemp 'gate.err')
        if (-not $process.WaitForExit(90000)) { Stop-ProbeTree -Process $process }
    }
    finally { if ($null -ne $owner) { Set-ForegroundLockEnvOwner $owner } }
    $lines = @(Get-Content -LiteralPath $outPath)
    $stepLines = @($lines | Where-Object { $_ -like 'STEP *' }) -join '; '
    Add-ProbeCase 'not-under-runner-without-manual' ($process.ExitCode -eq 2 -and $stepLines -ceq (Get-ProbeStepLines 'COULD-NOT-RUN not-under-runner') -and @($lines | Where-Object { $_ -like 'VERDICT could not run: not-under-runner*' }).Count -eq 1 -and -not (Test-Path -LiteralPath $folder)) "code $($process.ExitCode), $($lines -join ' / ')"
}

function Invoke-ProbeSelfTestRules {
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$null, [ref]$null)
    $uses = @(Get-ProbeForbiddenUses -Ast $ast)
    Add-ProbeCase 'ast-no-registry-write-and-no-other-client-verb' ($uses.Count -eq 0) ($uses -join ' | ')
    $samples = @(
        'Set-ItemProperty -Path $p -Name hosts -Value 1',
        '$key.SetValue(''a'', 1)',
        '$hive.OpenSubKey($path, $true)',
        'New-Item -Path HKCU:\Software\probe',
        '& $exe @(''quit'', $name)',
        'Start-Process $exe -ArgumentList "pair", $name'
    )
    $unseen = @($samples | Where-Object { @(Get-ProbeForbiddenUses -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_, [ref]$null, [ref]$null))).Count -eq 0 })
    $clean = @(Get-ProbeForbiddenUses -Ast ([System.Management.Automation.Language.Parser]::ParseInput('$hive.OpenSubKey($path, $false); & $exe @(''list'', $name)', [ref]$null, [ref]$null)))
    Add-ProbeCase 'ast-rule-finds-the-forbidden-samples' ($unseen.Count -eq 0 -and $clean.Count -eq 0) "not found: $($unseen -join ' | '); wrongly found: $($clean -join ' | ')"
    $verbs = @((Get-Command Get-ClientArguments).Parameters['Verb'].Attributes | Where-Object { $_ -is [System.Management.Automation.ValidateSetAttribute] } | ForEach-Object { $_.ValidValues })
    $listArguments = (Get-ClientArguments -Verb list -HostArgument 'h') -join ' '
    Add-ProbeCase 'client-verbs-are-list-and-stream' (($verbs -join ',') -ceq 'list,stream' -and $listArguments -ceq 'list h --csv') "verbs $($verbs -join ','), list [$listArguments]"
    $cases = @(@('Half-Life', 'Half-Life'), @('Game "X", Y', '"Game \"X\", Y"'), @('a b\', '"a b\\"'), @('', '""'))
    $wrong = @($cases | Where-Object { (ConvertTo-ProbeArgument $_[0]) -cne $_[1] } | ForEach-Object { ConvertTo-ProbeArgument $_[0] })
    Add-ProbeCase 'arguments-are-quoted' ($wrong.Count -eq 0) ($wrong -join ' | ')
}

function Invoke-ProbeSelfTest {
    $script:caseLedger = New-Object 'System.Collections.Generic.HashSet[string]'
    $script:caseCount = 0
    $script:caseFailed = 0
    $script:TestTemp = Join-Path ([System.IO.Path]::GetTempPath()) ('probe-moonlight-selftest-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $script:TestTemp -Force)
    try {
        $script:Fixture = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'fixtures\probe-moonlight.fixture.json'), [System.Text.Encoding]::UTF8) | ConvertFrom-Json
        Invoke-ProbeSelfTestRuns
        Invoke-ProbeSelfTestChoices
        Invoke-ProbeSelfTestReads
        Invoke-ProbeSelfTestLive
        Invoke-ProbeSelfTestProcesses
        Invoke-ProbeSelfTestRules
    }
    catch {
        $crash = $_.Exception.Message + ' (line ' + $_.InvocationInfo.ScriptLineNumber + ')'
        # The crash can come from Write-CaseResult itself (a case name used twice): then the FAIL is printed here, not through it.
        try { Add-ProbeCase -Name 'selftest-did-not-crash' -Ok $false -Detail $crash }
        catch { $script:caseFailed++; Write-Host ('CASE FAIL selftest-did-not-crash: ' + $crash) }
    }
    finally { Remove-Item -LiteralPath $script:TestTemp -Recurse -Force -ErrorAction SilentlyContinue }
    if ($script:caseFailed -gt 0) { Write-Host ('SELFTEST FAIL ({0} of {1} cases)' -f $script:caseFailed, $script:caseCount); return 1 }
    Write-Host ('SELFTEST PASS ({0} cases)' -f $script:caseCount)
    return 0
}

# --- Main. ---

if ($SelfTest) { exit (Invoke-ProbeSelfTest) }
# The client gets no MEDIASTATION_* variable, as from the product.
foreach ($name in @([Environment]::GetEnvironmentVariables().Keys | Where-Object { $_ -like 'MEDIASTATION_*' })) { Remove-Item -LiteralPath "Env:\$name" -ErrorAction SilentlyContinue }
$io = New-ProbeLiveIo
Initialize-ProbeWindowType
if (-not $OutDir) { $OutDir = Join-Path $env:LOCALAPPDATA ('MediaStation\logs\moonlight-probe-' + (Get-Date).ToString('yyyyMMdd-HHmmss')) }
$OutDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
$code = 1
try { $code = @(Invoke-MoonlightProbe -Io $io -ReportDir $OutDir -HostName $MoonlightHost -GameName $Game)[-1] }
finally {
    Invoke-RunCleanup -OnProblem { param($Message) Write-Host "PROBLEM $Message" } -Actions @(
        { foreach ($process in $script:OwnProcesses) { Stop-ProbeTree -Process $process } },
        { if (Test-Path -LiteralPath $script:TempDir) { Remove-Item -LiteralPath $script:TempDir -Recurse -Force } }
    )
}
exit $code
