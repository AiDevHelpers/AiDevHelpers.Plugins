# Runs the "Validate the plugin zips" step of the reusable workflow with a stub tool: a plugin that requires a contract is only
# verified when the other zips of the repo are passed as providers.
BeforeAll {
    $workflow = (Get-Content (Join-Path $PSScriptRoot '..\..\.github\workflows\build-test-pack.yml') -Raw).Replace("`r`n", "`n")
    if ($workflow -notmatch '- name: Validate the plugin zips\n(?s:.*?)run: \|\n(?<body>(?: {10}.*\n|\n)+)') { throw 'step not found' }
    $script:Step = ($Matches.body -split "`n" | ForEach-Object { $_ -replace '^ {10}', '' }) -join "`n"
}

Describe 'the validate step' {
    It 'passes every other zip as a provider' {
        $repo = Join-Path $TestDrive 'repo'
        $temp = Join-Path $TestDrive 'temp'
        New-Item -ItemType Directory -Force "$repo\artifacts", "$repo\src\A.Core", "$repo\src\B.Core", "$temp\plugins" | Out-Null
        Set-Content "$repo\artifacts\A-1.0.0.zip", "$repo\artifacts\B-2.0.0.zip", "$repo\src\A.Core\A.Core.csproj", "$repo\src\B.Core\B.Core.csproj" 'x'
        Set-Content "$temp\plugins\plugins.ps1" '$line = ($args | ForEach-Object { Split-Path $_ -Leaf }) -join " "; Add-Content $env:PLUGINS_LOG $line; exit 0'
        $env:RUNNER_TEMP = $temp
        $env:PLUGINS_LOG = Join-Path $TestDrive 'calls.txt'
        $env:PLUGINS_VERSION = '1.1.0'
        Set-Content "$TestDrive\step.ps1" ("function dotnet { `$global:LASTEXITCODE = 0 }`n" + $script:Step)
        Push-Location $repo
        try { & pwsh -NoProfile -NonInteractive -File "$TestDrive\step.ps1" | Out-Null } finally { Pop-Location }
        $LASTEXITCODE | Should -Be 0
        $calls = @(Get-Content $env:PLUGINS_LOG)
        $calls | Should -Contain 'validate A-1.0.0.zip --provider B-2.0.0.zip'
        $calls | Should -Contain 'validate B-2.0.0.zip --provider A-1.0.0.zip'
        $calls | Should -Contain 'dev A.Core.csproj --provider B-2.0.0.zip'
        $calls | Should -Contain 'dev B.Core.csproj --provider A-1.0.0.zip'
    }
}
