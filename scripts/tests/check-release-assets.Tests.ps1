BeforeAll {
    $script:Script = (Resolve-Path (Join-Path $PSScriptRoot '..\check-release-assets.ps1') -ErrorAction SilentlyContinue)
    $script:Names = 'Abstractions', 'Approvals', 'Cli', 'Loader', 'Sdk', 'Templates', 'Testing'

    function New-Assets([string[]]$Names, [string]$Version = '1.1.3-alpha') {
        $folder = Join-Path $TestDrive ([guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory $folder | Out-Null
        foreach ($name in $Names) { Set-Content (Join-Path $folder "AiDevHelpers.Plugins.$name.$Version.nupkg") $name }
        $folder
    }
    function Invoke-Check([string]$Folder) {
        $out = & pwsh -NoProfile -NonInteractive -File $script:Script -Folder $Folder -NoPause 2>&1 | Out-String
        [pscustomobject]@{ Output = $out; Code = $LASTEXITCODE }
    }
}

Describe 'check-release-assets' {
    It 'passes the seven packages at one version and prints it' {
        $run = Invoke-Check (New-Assets $script:Names)
        $run.Code | Should -Be 0 -Because $run.Output
        $run.Output | Should -Match '1\.1\.3-alpha'
    }
    It 'fails on a missing package' {
        $run = Invoke-Check (New-Assets ($script:Names | Where-Object { $_ -ne 'Templates' }))
        $run.Code | Should -Be 1
        $run.Output | Should -Match 'Templates'
    }
    It 'fails on an extra file' {
        $folder = New-Assets $script:Names
        Set-Content (Join-Path $folder 'Other.1.0.0.nupkg') 'x'
        $run = Invoke-Check $folder
        $run.Code | Should -Be 1
        $run.Output | Should -Match 'Other'
    }
    It 'fails on mixed versions' {
        $folder = New-Assets ($script:Names | Where-Object { $_ -ne 'Cli' })
        Set-Content (Join-Path $folder 'AiDevHelpers.Plugins.Cli.1.0.2-alpha.nupkg') 'x'
        $run = Invoke-Check $folder
        $run.Code | Should -Be 1
        $run.Output | Should -Match 'version'
    }
}
