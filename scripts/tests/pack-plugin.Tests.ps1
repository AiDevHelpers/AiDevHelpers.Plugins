# Pester tests for scripts/pack-plugin.ps1 and plugins validate, using the Fixture test plugin.
BeforeAll {
    $script:Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
    $script:Pack = Join-Path $script:Repo 'scripts\pack-plugin.ps1'
    dotnet build (Join-Path $script:Repo 'tests\Fixtures\Fixture.Core') -c Release | Out-Null
    dotnet build (Join-Path $script:Repo 'src\AiDevHelpers.Plugins.Cli') -c Release | Out-Null
    $script:Check = Join-Path $script:Repo 'src\AiDevHelpers.Plugins.Cli\bin\Release\net10.0\AiDevHelpers.Plugins.Cli.dll'
    $script:Build = Join-Path $script:Repo 'tests\Fixtures\Fixture.Core\bin\Release\net10.0'
    $script:Work = Join-Path $script:Repo "artifacts\pack-tests\$([guid]::NewGuid().ToString('N'))"

    function New-Case {
        $case = Join-Path $script:Work ([guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Force "$case\source", "$case\build", "$case\out" | Out-Null
        Copy-Item (Join-Path $script:Repo 'tests\Fixtures\Fixture.Package\*') "$case\source"
        Copy-Item "$script:Build\*.dll" "$case\build"
        $case
    }
    function Invoke-Pack([string]$Case, [string]$Version = '1.0.0') {
        $out = & pwsh -NoProfile -File $script:Pack -PluginFolder "$Case\source" -BuildOutput "$Case\build" -Version $Version -OutputDir "$Case\out" -NoPause 2>&1 | Out-String
        [pscustomobject]@{ Output = $out; Code = $LASTEXITCODE; Zip = "$Case\out\Fixture-$Version.zip" }
    }
    function Invoke-Check([string]$Zip) {
        $out = & dotnet $script:Check validate $Zip 2>&1 | Out-String
        [pscustomobject]@{ Output = $out; Code = $LASTEXITCODE }
    }
}

AfterAll { if (Test-Path $script:Work) { Remove-Item -Recurse -Force $script:Work } }

Describe 'pack-plugin.ps1' {
    It 'builds a zip the loader accepts, without host assemblies' {
        $r = Invoke-Pack (New-Case)
        $r.Output | Should -Not -Match 'failed'
        $r.Code | Should -Be 0
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::OpenRead($r.Zip)
        try { $names = $zip.Entries.FullName | Sort-Object } finally { $zip.Dispose() }
        $names | Should -Be @('CHANGELOG.md', 'Fixture.Common.dll', 'Fixture.Core.dll', 'Microsoft.Extensions.FixtureExtra.dll', 'plugin.xml', 'README.md' | Sort-Object)
        (Invoke-Check $r.Zip).Output | Should -Match '(?m)^OK'
    }
    It 'fails on a dll that is neither listed nor provided by the host' {
        $case = New-Case
        Copy-Item "$case\build\Fixture.Core.dll" "$case\build\Stray.dll"
        $r = Invoke-Pack $case
        $r.Code | Should -Be 1
        $r.Output | Should -Match 'Stray\.dll'
    }
    It 'leaves out the hosting assemblies the host provides' {
        $case = New-Case
        Copy-Item "$case\build\Fixture.Core.dll" "$case\build\Microsoft.Extensions.Hosting.Abstractions.dll"
        $r = Invoke-Pack $case
        $r.Code | Should -Be 0
    }
    It 'fails without a README' {
        $case = New-Case
        Remove-Item "$case\source\README.md"
        (Invoke-Pack $case).Code | Should -Be 1
    }
    It 'fails on a version with a suffix' {
        (Invoke-Pack (New-Case) '1.0.0-alpha').Code | Should -Be 1
    }
}

Describe 'plugins validate' {
    It 'fails when an assembly in the zip was changed' {
        $r = Invoke-Pack (New-Case)
        $zip = [IO.Compression.ZipFile]::Open($r.Zip, 'Update')
        try {
            $zip.GetEntry('Fixture.Common.dll').Delete()
            $writer = [IO.StreamWriter]::new($zip.CreateEntry('Fixture.Common.dll').Open())
            $writer.Write('tampered'); $writer.Dispose()
        }
        finally { $zip.Dispose() }
        $check = Invoke-Check $r.Zip
        $check.Code | Should -Be 1
        $check.Output | Should -Match 'PLG207'
    }
    It 'fails when the manifest lists a tool the plugin does not register' {
        $case = New-Case
        $xml = "$case\source\plugin.xml"
        (Get-Content $xml -Raw).Replace('<Tool Name="fixture_echo" />', '<Tool Name="fixture_echo" /><Tool Name="fixture_gone" />') | Set-Content $xml -NoNewline
        $r = Invoke-Pack $case
        $check = Invoke-Check $r.Zip
        $check.Code | Should -Be 1
        $check.Output | Should -Match 'PLG216'
    }
}
