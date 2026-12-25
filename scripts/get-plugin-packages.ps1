# Downloads the plugin packages of one release into a local folder feed and checks them against the release's SHA256SUMS.
# -SourceFolder reads a folder that holds the same files instead of downloading (used by the tests).
param(
    [string]$Version,
    [string]$Destination,
    [string]$SourceFolder,
    [string]$Repo = 'AiDevHelpers/AiDevHelpers.Plugins',
    [switch]$NoPause
)

try {
    $ErrorActionPreference = 'Stop'
    if (-not $Version) { throw '-Version is required; there is no "latest".' }
    if (-not $Destination) { throw '-Destination is required.' }
    if ($Version -notmatch '^\d+(\.\d+){1,3}(-[0-9A-Za-z.-]+)?$') { throw "Version '$Version' is not a version." }
    $base = "https://github.com/$Repo/releases/download/v$Version"

    function Save-ReleaseFile([string]$Name, [string]$Target) {
        if ($SourceFolder) { Copy-Item (Join-Path $SourceFolder $Name) $Target }
        else { Invoke-WebRequest "$base/$Name" -OutFile $Target }
    }

    New-Item -ItemType Directory -Force $Destination | Out-Null
    $folder = (Resolve-Path $Destination).Path
    $stage = Join-Path $folder ".download-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory $stage | Out-Null
    try {
        Save-ReleaseFile 'SHA256SUMS' (Join-Path $stage 'SHA256SUMS')
        $lines = @(Get-Content (Join-Path $stage 'SHA256SUMS') | Where-Object { $_.Trim() })
        if (-not $lines) { throw 'SHA256SUMS is empty.' }
        $files = foreach ($line in $lines) {
            # The names come from a download: accept plain nupkg file names only.
            if ($line -notmatch '^(?<hash>[0-9A-Fa-f]{64}) [ *](?<name>[A-Za-z0-9][A-Za-z0-9._-]*\.nupkg)$') { throw "Bad SHA256SUMS line: $line" }
            $name = $Matches.name
            $hash = $Matches.hash
            Save-ReleaseFile $name (Join-Path $stage $name)
            if ((Get-FileHash (Join-Path $stage $name) -Algorithm SHA256).Hash -ne $hash) { throw "$name does not match its checksum." }
            $name
        }
        # Nothing reaches the feed until every file has passed.
        foreach ($name in $files) { Move-Item (Join-Path $stage $name) (Join-Path $folder $name) -Force }
        Write-Host "Saved $(@($files).Count) packages to $folder"
    }
    finally {
        Remove-Item -Recurse -Force $stage
    }
}
catch {
    Write-Host "get-plugin-packages failed: $($_.Exception.Message)"
    if (-not $NoPause) { Read-Host 'Press Enter to close' | Out-Null }
    exit 1
}
