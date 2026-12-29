# Packs the kit into a local feed, lets a headless agent with no user or project instructions write each plugin, and checks the
# results with acceptance smoke tests it never sees.
param(
    [string]$Sample,
    [string]$Work,
    [string[]]$Task = @('Dice', 'Journal', 'Digest'),
    [string]$Model = 'sonnet',
    [switch]$CheckOnly,
    [switch]$NoPause
)

try {
    $ErrorActionPreference = 'Stop'
    $repo = Split-Path -Parent $PSScriptRoot
    if (-not $Work) { throw '-Work is required.' }
    $Work = [IO.Path]::GetFullPath($Work)
    $feed = Join-Path $Work 'kit'
    $results = Join-Path $Work 'results.md'

    if (-not $CheckOnly) {
        if (-not $Sample) { throw '-Sample is required.' }
        if ((Test-Path $Work) -and (Get-ChildItem $Work -Force)) { throw "$Work is not empty." }
        New-Item -ItemType Directory -Force $feed | Out-Null
        foreach ($name in 'src\AiDevHelpers.Plugins.Abstractions', 'src\AiDevHelpers.Plugins.Approvals', 'src\AiDevHelpers.Plugins.Loader', 'src\AiDevHelpers.Plugins.Sdk', 'src\AiDevHelpers.Plugins.Testing', 'src\AiDevHelpers.Plugins.Cli', 'templates') {
            dotnet pack (Join-Path $repo $name) -c Release -o $feed --nologo -v:q | Out-Host
            if ($LASTEXITCODE -ne 0) { throw "pack failed: $name" }
        }
        $version = (Get-ChildItem $feed -Filter 'AiDevHelpers.Plugins.Abstractions.*.nupkg')[0].Name -replace '^AiDevHelpers\.Plugins\.Abstractions\.|\.nupkg$', ''
        Copy-Item (Join-Path $feed '*.nupkg') (Join-Path $Sample 'feed') -Force
        $props = "-p:AiDevHelpersPluginsVersion=$version"
        dotnet build (Join-Path $Sample 'src\Notes.Core') -c Release --nologo -v:q $props "-p:PluginPackageDir=$feed" | Out-Host
        if ($LASTEXITCODE -ne 0) { throw 'the Notes plugin did not build' }
        dotnet pack (Join-Path $Sample 'src\Notes.Contracts') -c Release -o $feed --nologo -v:q $props -p:IsPackable=true -p:PackageId=AiDevHelpers.Plugins.Sample.Notes.Contracts | Out-Host
        if ($LASTEXITCODE -ne 0) { throw 'the contract package did not pack' }
    }

    $version = (Get-ChildItem $feed -Filter 'AiDevHelpers.Plugins.Abstractions.*.nupkg')[0].Name -replace '^AiDevHelpers\.Plugins\.Abstractions\.|\.nupkg$', ''
    $contract = (Get-ChildItem $feed -Filter 'AiDevHelpers.Plugins.Sample.Notes.Contracts.*.nupkg')[0].Name -replace '^AiDevHelpers\.Plugins\.Sample\.Notes\.Contracts\.|\.nupkg$', ''
    $provider = (Get-ChildItem $feed -Filter 'Notes-*.zip')[0].FullName
    $cli = Join-Path $repo 'src\AiDevHelpers.Plugins.Cli\bin\Release\net10.0\AiDevHelpers.Plugins.Cli.dll'
    $summary = @("# Trial results", '', "Kit $version, model $Model.", '', '| Task | Result | Files read | Outside the folder | PLG codes seen |', '|---|---|---|---|---|')
    $failed = 0

    foreach ($name in $Task) {
        $folder = Join-Path $Work $name
        $transcript = Join-Path $Work "$name.jsonl"
        if (-not $CheckOnly) {
            New-Item -ItemType Directory -Force $folder | Out-Null
            Copy-Item (Join-Path $repo 'README.md') $folder
            Copy-Item $feed (Join-Path $folder 'packages') -Recurse
            $prompt = (Get-Content (Join-Path $PSScriptRoot "tasks\$name.md") -Raw).Replace('{CONTRACT}', $contract).Replace('{PROVIDER}', (Join-Path $folder "packages\$(Split-Path $provider -Leaf)"))
            $prompt += "`nThe packages of version $version are in the folder ``packages`` here; there is no release to download. Read README.md first. Work only inside this folder. Put the plugin in a folder named ``$name``. You are done when its tests pass and ``plugins dev`` reports OK."
            $env:NUGET_PACKAGES = Join-Path $Work "cache-$name"
            Push-Location $folder
            try {
                $allowed = 'Read', 'Write', 'Edit', 'Glob', 'Grep', 'Bash(dotnet:*)', 'Bash(.plugins/plugins:*)', 'Bash(ls:*)', 'Bash(mkdir:*)', 'Bash(cp:*)', 'PowerShell(dotnet:*)', 'PowerShell(.plugins\plugins:*)', 'PowerShell(Copy-Item:*)'
                $prompt | claude -p --model $Model --setting-sources project --strict-mcp-config --permission-mode acceptEdits --output-format stream-json --verbose --allowedTools @allowed | Set-Content $transcript
            }
            finally { Pop-Location }
        }

        $events = @(Get-Content $transcript | ForEach-Object { try { $_ | ConvertFrom-Json } catch { } })
        $uses = @($events | Where-Object type -eq 'assistant' | ForEach-Object { $_.message.content } | Where-Object type -eq 'tool_use')
        $reads = @($uses | Where-Object name -eq 'Read' | ForEach-Object { $_.input.file_path } | Sort-Object -Unique)
        $outside = @($reads | Where-Object { -not ([IO.Path]::GetFullPath($_, $folder)).StartsWith($folder, [StringComparison]::OrdinalIgnoreCase) })
        $codes = @([regex]::Matches((Get-Content $transcript -Raw), '(?:error|warning) (PLG\d{3})') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)

        $core = @(Get-ChildItem $folder -Recurse -Filter "$name.Core.csproj" | Where-Object FullName -notmatch '\\(obj|bin)\\')
        $verdict = 'no Core project'
        if ($core.Count -eq 1) {
            $more = if ($name -eq 'Digest') { @('--provider', $provider) } else { @() }
            $env:NUGET_PACKAGES = Join-Path $Work "cache-$name"
            $check = & dotnet $cli dev $core[0].FullName --smoke (Join-Path $PSScriptRoot "acceptance\$name.Smoke\$name.Smoke.csproj") @more 2>&1 | Out-String
            $check | Set-Content (Join-Path $Work "$name.check.txt")
            $verdict = if ($LASTEXITCODE -eq 0) { 'passed' } else { 'FAILED' }
            $xml = @(Get-ChildItem (Split-Path $core[0].FullName) -Recurse -Filter plugin.xml)
            if ($verdict -eq 'passed' -and $xml) {
                $manifest = Get-Content $xml[0].FullName -Raw
                $expected = @{ Dice = @('Id="acme.dice"'); Journal = @('Id="acme.journal"', 'Key="prefix"', 'Key="maxEntries"', 'Danger="High"'); Digest = @('Id="acme.digest"', 'aidevhelpers.notes', 'Danger="High"') }[$name]
                $missing = @($expected | Where-Object { -not $manifest.Contains($_) })
                if ($missing) { $verdict = "FAILED: plugin.xml lacks $($missing -join ', ')" }
            }
        }
        if ($verdict -ne 'passed') { $failed++ }
        $summary += "| $name | $verdict | $($reads.Count) | $($outside.Count) | $($codes -join ' ') |"
    }

    $summary | Set-Content $results
    $summary | Write-Host
    exit ([int]($failed -gt 0))
}
catch {
    Write-Host "run-trial failed: $($_.Exception.Message)"
    if (-not $NoPause) { Read-Host 'Press Enter to close' | Out-Null }
    exit 2
}
