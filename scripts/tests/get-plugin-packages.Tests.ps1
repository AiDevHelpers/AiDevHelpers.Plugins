# Pester tests for scripts/get-plugin-packages.ps1. They never download: every run uses -SourceFolder.
BeforeAll {
    $script:Script = (Resolve-Path (Join-Path $PSScriptRoot '..\get-plugin-packages.ps1')).Path
    $script:Work = Join-Path (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path "artifacts\get-tests\$([guid]::NewGuid().ToString('N'))"

    function New-Release([string]$Name = 'A.1.0.0.nupkg', [switch]$BadHash) {
        $case = Join-Path $script:Work ([guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Force "$case\release", "$case\feed" | Out-Null
        Set-Content "$case\release\A.1.0.0.nupkg" 'package'
        $hash = if ($BadHash) { '0' * 64 } else { (Get-FileHash "$case\release\A.1.0.0.nupkg").Hash }
        Set-Content "$case\release\SHA256SUMS" "$hash  $Name"
        $case
    }
    function Invoke-Get([string]$Case) {
        $out = & pwsh -NoProfile -File $script:Script -Version 1.0.0 -Destination "$Case\feed" -SourceFolder "$Case\release" -NoPause 2>&1 | Out-String
        [pscustomobject]@{ Output = $out; Code = $LASTEXITCODE }
    }
}

AfterAll { if (Test-Path $script:Work) { Remove-Item -Recurse -Force $script:Work } }

Describe 'get-plugin-packages.ps1' {
    It 'saves packages that match their checksums' {
        $case = New-Release
        (Invoke-Get $case).Code | Should -Be 0
        "$case\feed\A.1.0.0.nupkg" | Should -Exist
    }
    It 'saves nothing when a checksum is wrong' {
        $case = New-Release -BadHash
        (Invoke-Get $case).Code | Should -Be 1
        @(Get-ChildItem "$case\feed") | Should -HaveCount 0
    }
    It 'refuses a file name that leaves the feed folder' {
        $case = New-Release -Name '..\A.1.0.0.nupkg'
        $r = Invoke-Get $case
        $r.Code | Should -Be 1
        $r.Output | Should -Match 'Bad SHA256SUMS line'
    }
}
