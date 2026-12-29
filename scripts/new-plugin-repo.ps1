# Creates AiDevHelpers.Plugins.<Name> on GitHub (public), scaffolds it, creates wip, dev and main (wip is the default branch)
# and prints the submodule command for the host repo. Not elevated: it needs no hash pin.
# -DryRun prints every command and changes nothing. It refuses a repo that already exists and never force-pushes.
# Usage: pwsh scripts/new-plugin-repo.ps1 -Name FileEdit [-Owner AiDevHelpers] [-Folder F:\source] [-DryRun]
param(
    [Parameter(Mandatory = $true)][AllowEmptyString()][string]$Name,
    [string]$Owner = 'AiDevHelpers',
    [string]$Folder = 'F:\source',
    [switch]$DryRun,
    [switch]$NoPause   # for tests only: skip the Enter prompt in the catch
)

try {
    if ($Name -notmatch '^[A-Z][A-Za-z0-9]{0,40}$') { throw "'$Name' is not a valid plugin name (a capital letter, then letters and digits only)." }
    if ($Owner -notmatch '^[A-Za-z0-9][A-Za-z0-9-]{0,38}$') { throw "'$Owner' is not a valid GitHub owner." }

    $repo = "AiDevHelpers.Plugins.$Name"
    $full = "$Owner/$repo"
    $target = Join-Path $Folder $repo

    function Invoke-Step([string]$Text, [scriptblock]$Action) {
        if ($DryRun) { Write-Host "[dry run] $Text"; return }
        Write-Host $Text
        & $Action
        if ($LASTEXITCODE -ne 0) { throw "Step failed ($LASTEXITCODE): $Text" }
    }

    if (-not $DryRun) {
        gh repo view $full 2>$null | Out-Null
        if ($LASTEXITCODE -eq 0) { throw "$full already exists. This script never touches an existing repo." }
        if (Test-Path $target) { throw "$target already exists." }
    }

    Invoke-Step "gh repo create $full --public --description `"AiDevHelpers plugin: $Name`"" { gh repo create $full --public --description "AiDevHelpers plugin: $Name" }
    Invoke-Step "git clone https://github.com/$full.git $target" { git clone "https://github.com/$full.git" $target }

    $files = @{
        'version.json' = '{"$schema":"https://raw.githubusercontent.com/dotnet/Nerdbank.GitVersioning/main/src/NerdBank.GitVersioning/version.schema.json","version":"1.0-alpha","publicReleaseRefSpec":["^refs/heads/main$"],"cloudBuild":{"setVersionVariables":true}}'
        'README.md'    = "# $repo`n`nAiDevHelpers plugin $Name. Licensed under MIT.`n"
        'CLAUDE.md'    = "# $repo`n`nAll new work branches from ``wip``. Push the unit's own branch; push ``wip`` only when the user says so.`n"
        '.gitattributes' = "* text=auto eol=lf`n"
        'LICENSE'      = (Get-Content (Join-Path $PSScriptRoot '..\LICENSE') -Raw)
        '.github/workflows/ci.yml' = "name: ci`non:`n  push:`n    branches: [wip, dev, main]`n  pull_request:`n    branches: [dev, main]`njobs:`n  ci:`n    uses: AiDevHelpers/AiDevHelpers.Plugins/.github/workflows/build-test-pack.yml@wip`n"
    }
    foreach ($path in $files.Keys) {
        Invoke-Step "write $path" {
            $dest = Join-Path $target $path
            New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
            [IO.File]::WriteAllText($dest, $files[$path])
            $global:LASTEXITCODE = 0
        }
    }

    Invoke-Step "git -C $target submodule add https://github.com/AiDevHelpers/AiDevHelpers.Plugins.git external/Plugins" { git -C $target submodule add https://github.com/AiDevHelpers/AiDevHelpers.Plugins.git external/Plugins }
    Invoke-Step "git -C $target add -A; git -C $target commit -m 'chore: scaffold $repo'" { git -C $target add -A; git -C $target commit -m "chore: scaffold $repo" }
    Invoke-Step "git -C $target branch -M wip; git -C $target push -u origin wip" { git -C $target branch -M wip; git -C $target push -u origin wip }
    Invoke-Step "gh repo edit $full --default-branch wip" { gh repo edit $full --default-branch wip }
    foreach ($branch in 'dev', 'main') {
        Invoke-Step "gh api -X POST repos/$full/git/refs -f ref=refs/heads/$branch -f sha=<wip sha>" {
            $sha = gh api "repos/$full/git/ref/heads/wip" --jq .object.sha
            gh api -X POST "repos/$full/git/refs" -f "ref=refs/heads/$branch" -f "sha=$sha" | Out-Null
        }
    }

    Write-Host ''
    Write-Host 'Add the plugin''s projects with: dotnet run --project external/Plugins/src/AiDevHelpers.Plugins.Cli -- new <Name> --id-prefix <prefix> --author <author> --source submodule'
    Write-Host 'Next, in the host repo on a branch from wip (push this repo first):'
    Write-Host "git submodule add https://github.com/$full.git external/Plugins.$Name"
}
catch {
    Write-Host "new-plugin-repo failed: $_" -ForegroundColor Red
    if (-not $NoPause) { Read-Host 'Press Enter to close' }
    exit 1
}
