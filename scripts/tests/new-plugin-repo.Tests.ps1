# Pester tests for scripts/new-plugin-repo.ps1. They never touch GitHub: every run uses -DryRun, which prints the commands.
BeforeAll {
    $script:Script = Join-Path $PSScriptRoot '..\new-plugin-repo.ps1'
    $script:Text = Get-Content $script:Script -Raw
    function Invoke-Dry([string[]]$Arguments) {
        $out = & pwsh -NoProfile -File $script:Script @Arguments -DryRun -NoPause 2>&1 | Out-String
        [pscustomobject]@{ Output = $out; Code = $LASTEXITCODE }
    }
}

Describe 'new-plugin-repo.ps1 shape' {
    It 'wraps everything in one try/catch and waits for Enter only in the catch' {
        $script:Text | Should -Match '(?s)^\s*(#.*\r?\n)*\s*param\(.*?\)\s*try\s*\{'
        ([regex]::Matches($script:Text, 'Read-Host')).Count | Should -Be 1
        $script:Text | Should -Match '(?s)catch\s*\{.*Read-Host.*exit 1'
    }
    It 'does not elevate, so it needs no hash pin' {
        $script:Text | Should -Not -Match 'RunAs|-Verb'
        $script:Text | Should -Match 'not elevated'
    }
    It 'never force-pushes' {
        $script:Text | Should -Not -Match '--force|-f\b.*push|push.*--force'
    }
}

Describe 'new-plugin-repo.ps1 behavior (dry run)' {
    It 'prints the gh commands for a valid name and creates a public repo in the AiDevHelpers org' {
        $r = Invoke-Dry @('-Name', 'FileEdit')
        $r.Code | Should -Be 0
        $r.Output | Should -Match 'gh repo create AiDevHelpers/AiDevHelpers\.Plugins\.FileEdit --public'
        $r.Output | Should -Match 'refs/heads/dev'
        $r.Output | Should -Match 'refs/heads/main'
        $r.Output | Should -Match 'git submodule add .*external/Plugins\.FileEdit'
    }
    It 'accepts another owner' {
        (Invoke-Dry @('-Name', 'Gate', '-Owner', 'SomeOrg')).Output | Should -Match 'SomeOrg/AiDevHelpers\.Plugins\.Gate'
    }
    It 'refuses a bad name' {
        foreach ($bad in 'bad name', 'a/b', '1Start', '', '..\x', 'Has.Dot') {
            $r = Invoke-Dry @('-Name', $bad)
            $r.Code | Should -Not -Be 0
            $r.Output | Should -Match 'not a valid plugin name'
        }
    }
}
