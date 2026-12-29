# Fails unless a folder holds exactly the packages of one release, all at one version. release.yml runs it before publishing.
param(
    [string]$Folder,
    [switch]$NoPause
)

try {
    $ErrorActionPreference = 'Stop'
    if (-not $Folder) { throw '-Folder is required.' }
    $names = 'Abstractions', 'Approvals', 'Cli', 'Loader', 'Sdk', 'Templates', 'Testing'
    $found = @{}
    foreach ($file in Get-ChildItem $Folder -File) {
        if ($file.Name -eq 'SHA256SUMS') { continue }
        if ($file.Name -notmatch '^AiDevHelpers\.Plugins\.(?<name>[A-Za-z]+)\.(?<version>\d+(\.\d+){1,3}(-[0-9A-Za-z.-]+)?)\.nupkg$' -or $names -notcontains $Matches.name) {
            throw "Unexpected file: $($file.Name)"
        }
        $found[$Matches.name] = $Matches.version
    }
    $missing = @($names | Where-Object { -not $found.ContainsKey($_) })
    if ($missing) { throw "Missing packages: $($missing -join ', ')" }
    $versions = @($found.Values | Sort-Object -Unique)
    if ($versions.Count -ne 1) { throw "More than one version: $($versions -join ', ')" }
    Write-Output $versions[0]
}
catch {
    Write-Host "check-release-assets failed: $($_.Exception.Message)"
    if (-not $NoPause) { Read-Host 'Press Enter to close' | Out-Null }
    exit 1
}
