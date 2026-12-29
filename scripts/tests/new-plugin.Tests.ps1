# Scaffolds plugins outside the repo against packages packed from it, then builds, tests and validates them.
BeforeAll {
    $script:Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
    $script:Work = Join-Path ([IO.Path]::GetTempPath()) "new plugin $([guid]::NewGuid().ToString('N'))"
    $script:Feed = Join-Path $script:Work 'packed'
    foreach ($name in 'Abstractions', 'Approvals', 'Loader', 'Sdk', 'Testing', 'Cli') {
        dotnet pack (Join-Path $script:Repo "src\AiDevHelpers.Plugins.$name") -c Release -o $script:Feed --nologo -v:q | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "pack failed: $name" }
    }
    $script:Version = (Get-ChildItem $script:Feed -Filter 'AiDevHelpers.Plugins.Abstractions.*.nupkg')[0].Name -replace '^AiDevHelpers\.Plugins\.Abstractions\.|\.nupkg$', ''
    $script:Cli = Join-Path $script:Repo 'src\AiDevHelpers.Plugins.Cli\bin\Release\net10.0\AiDevHelpers.Plugins.Cli.dll'
    $script:OldPackages = $env:NUGET_PACKAGES
    $env:NUGET_PACKAGES = Join-Path $script:Work 'cache'

    function New-Plugin([string]$Name, [string[]]$More) {
        $target = Join-Path $script:Work $Name
        $out = & dotnet $script:Cli new $Name --id-prefix acme --author 'A. Author' --plugins-version $script:Version --output $target @More 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) { throw "plugins new failed: $out" }
        Copy-Item (Join-Path $script:Feed '*.nupkg') (Join-Path $target 'feed')
        $target
    }
    function Invoke-In([string]$Folder, [string[]]$Arguments) {
        Push-Location $Folder
        try {
            $out = & dotnet @Arguments 2>&1 | Out-String
            [pscustomobject]@{ Output = $out; Code = $LASTEXITCODE }
        }
        finally { Pop-Location }
    }
    function Test-Plugin([string]$Folder, [string]$Name) {
        $test = Invoke-In $Folder @('test', '-m:1', '-nodeReuse:false')
        $test.Code | Should -Be 0 -Because $test.Output
        $check = Invoke-In $Folder @($script:Cli, 'validate', "artifacts\$Name-1.0.0.zip")
        $check.Code | Should -Be 0 -Because $check.Output
    }
}

AfterAll {
    $env:NUGET_PACKAGES = $script:OldPackages
    dotnet build-server shutdown | Out-Null
    if (Test-Path $script:Work) { Remove-Item -Recurse -Force $script:Work -ErrorAction SilentlyContinue }
}

Describe 'plugins new' {
    It 'makes a package plugin that builds, tests and validates, and fails with no tests' {
        $plugin = New-Plugin 'Alpha' @()
        Test-Plugin $plugin 'Alpha'
        $assets = Get-Content (Join-Path $plugin 'src\Alpha.Core\obj\project.assets.json') -Raw
        $assets | Should -Match ([regex]::Escape("AiDevHelpers.Plugins.Abstractions/$script:Version"))
        Remove-Item (Join-Path $plugin 'tests\Alpha.Tests\AlphaTests.cs')
        (Invoke-In $plugin @('test', '-m:1', '-nodeReuse:false')).Code | Should -Not -Be 0
    }
    It 'makes a plugin with an IDE project' {
        Test-Plugin (New-Plugin 'Beta' @('--ide', 'vs2026')) 'Beta'
    }
    It 'makes a plugin on the submodule' {
        $plugin = New-Plugin 'Gamma' @('--source', 'submodule', '--plugins-repo', $script:Repo)
        Test-Path (Join-Path $plugin 'external\Plugins\AiDevHelpers.Plugins.slnx') | Should -BeTrue
        Test-Plugin $plugin 'Gamma'
    }
}