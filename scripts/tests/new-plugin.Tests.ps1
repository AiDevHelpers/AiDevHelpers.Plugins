# Scaffolds plugins outside the repo against packages packed from it, then builds, tests and validates them.
# With PLUGINS_RELEASE_FOLDER set, nothing is packed: the packages of that folder (a release or a dry-run artifact) are used.
BeforeAll {
    $script:Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
    $script:Work = Join-Path ([IO.Path]::GetTempPath()) "new plugin $([guid]::NewGuid().ToString('N'))"
    $script:Feed = Join-Path $script:Work 'packed'
    $script:Release = $env:PLUGINS_RELEASE_FOLDER
    if ($script:Release) {
        New-Item -ItemType Directory -Force $script:Feed | Out-Null
        Copy-Item (Join-Path $script:Release '*.nupkg') $script:Feed
    }
    else {
        foreach ($name in 'Abstractions', 'Approvals', 'Loader', 'Sdk', 'Testing', 'Cli') {
            dotnet pack (Join-Path $script:Repo "src\AiDevHelpers.Plugins.$name") -c Release -o $script:Feed --nologo -v:q | Out-Host
            if ($LASTEXITCODE -ne 0) { throw "pack failed: $name" }
        }
    }
    $script:Version = (Get-ChildItem $script:Feed -Filter 'AiDevHelpers.Plugins.Abstractions.*.nupkg')[0].Name -replace '^AiDevHelpers\.Plugins\.Abstractions\.|\.nupkg$', ''
    $script:Cli = Join-Path $script:Repo 'src\AiDevHelpers.Plugins.Cli\bin\Release\net10.0\AiDevHelpers.Plugins.Cli.dll'
    $script:OldPackages = $env:NUGET_PACKAGES
    $env:NUGET_PACKAGES = Join-Path $script:Work 'cache'
    if ($script:Release) {
        $tools = Join-Path $script:Work 'tool'
        # Its own config: a repository's source mapping forbids --add-source.
        $config = Join-Path $script:Work 'nuget.config'
        Set-Content $config "<configuration><packageSources><clear /><add key=`"release`" value=`"$script:Feed`" /></packageSources></configuration>"
        dotnet tool install AiDevHelpers.Plugins.Cli --tool-path $tools --version $script:Version --configfile $config | Out-Host
        if ($LASTEXITCODE -ne 0) { throw 'the released tool did not install' }
        $script:Cli = (Get-ChildItem (Join-Path $tools '.store') -Recurse -Filter AiDevHelpers.Plugins.Cli.dll)[0].FullName
    }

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
        $dev = Invoke-In $Folder @($script:Cli, 'dev', "src\$Name.Core\$Name.Core.csproj")
        $dev.Code | Should -Be 0 -Because $dev.Output
        $dev.Output | Should -Match 'passed SmokeTests\.GreetsAndLists'
    }
}

AfterAll {
    $env:NUGET_PACKAGES = $script:OldPackages
    dotnet build-server shutdown | Out-Null
    if (Test-Path $script:Work) { Remove-Item -Recurse -Force $script:Work -ErrorAction SilentlyContinue }
}

Describe 'plugins new' {
    It 'the released template package installs and creates a plugin' -Skip:(-not $env:PLUGINS_RELEASE_FOLDER) {
        $hive = Join-Path $script:Work 'hive'
        $package = (Get-ChildItem $script:Feed -Filter 'AiDevHelpers.Plugins.Templates.*.nupkg')[0].FullName
        $out = & dotnet new install $package --debug:custom-hive $hive 2>&1 | Out-String
        $LASTEXITCODE | Should -Be 0 -Because $out
    }
    It 'makes a package plugin that builds, tests and validates, and fails with no tests' {
        $plugin = New-Plugin 'Alpha' @()
        Test-Plugin $plugin 'Alpha'
        $install = Invoke-In $plugin @('tool', 'install', 'AiDevHelpers.Plugins.Cli', '--tool-path', '.plugins', '--version', $script:Version)
        $install.Code | Should -Be 0 -Because $install.Output
        $assets = Get-Content (Join-Path $plugin 'src\Alpha.Core\obj\project.assets.json') -Raw
        $assets | Should -Match ([regex]::Escape("AiDevHelpers.Plugins.Abstractions/$script:Version"))
        Remove-Item (Join-Path $plugin 'tests\Alpha.Tests\AlphaTests.cs')
        (Invoke-In $plugin @('test', '-m:1', '-nodeReuse:false')).Code | Should -Not -Be 0
    }
    It 'dev reports what is wrong, by code' {
        $plugin = New-Plugin 'Delta' @()
        $core = 'src\Delta.Core\Delta.Core.csproj'
        $smoke = Join-Path $plugin 'tests\Delta.Smoke\SmokeTests.cs'
        $tools = Join-Path $plugin 'src\Delta.Core\GreetingTools.cs'
        $good = Get-Content $smoke -Raw
        $goodTools = Get-Content $tools -Raw
        function Invoke-Dev([string]$Code) {
            $run = Invoke-In $plugin @($script:Cli, 'dev', $core)
            $run.Code | Should -Be 1 -Because $run.Output
            $run.Output | Should -Match $Code -Because $run.Output
            $run.Output
        }

        # A dangerous tool that is not allowed never runs: its body would write the marker.
        $marker = Join-Path $plugin 'ran.txt'
        Set-Content $tools ($goodTools.Replace('store.Add(name);', "System.IO.File.WriteAllText(@`"$marker`", name); store.Add(name);"))
        Set-Content $smoke ($good.Replace('(Allow = ["delta_greet"])', ''))
        Invoke-Dev 'PLG532' | Out-Null
        Test-Path $marker | Should -BeFalse

        Set-Content $tools ($goodTools.Replace('store.Add(name);', 'if (name.Length > 0) { throw new McpException("boom"); } store.Add(name);'))
        Set-Content $smoke $good
        Invoke-Dev 'PLG531' | Out-Null

        Set-Content $tools ($goodTools.Replace('store.Add(name);', 'System.Threading.Thread.Sleep(20000); store.Add(name);'))
        Set-Content $smoke ($good.Replace('["delta_greet"])', '["delta_greet"], TimeoutSeconds = 2)'))
        Invoke-Dev 'PLG531' | Should -Match 'within 2 seconds'

        Set-Content $tools $goodTools
        Set-Content $smoke "namespace Delta.Smoke;`npublic static class SmokeTests { }"
        Invoke-Dev 'PLG530' | Out-Null

        Set-Content $smoke $good.Replace('public static async Task', 'public static async ValueTask')
        Invoke-Dev 'PLG533' | Out-Null

        Set-Content $smoke $good
        $csproj = Join-Path $plugin 'tests\Delta.Smoke\Delta.Smoke.csproj'
        $goodProject = Get-Content $csproj -Raw
        Set-Content $csproj ($goodProject.Replace('</ItemGroup>', '<ProjectReference Include="..\..\src\Delta.Core\Delta.Core.csproj" /></ItemGroup>'))
        Invoke-Dev 'PLG533' | Out-Null
        Set-Content $csproj $goodProject

        $setup = Join-Path $plugin 'src\Delta.Core\DeltaPlugin.cs'
        $goodSetup = Get-Content $setup -Raw
        Set-Content $setup ($goodSetup.Replace('var folder = context.DataDirectory;', 'var folder = context.DataDirectory; if (folder.Length > -1) { throw new InvalidOperationException("no"); }'))
        Invoke-Dev 'PLG215' | Out-Null
        Set-Content $setup ($goodSetup.Replace('var folder = context.DataDirectory;', 'var folder = context.DataDirectory; System.Threading.Thread.Sleep(60000);'))
        Invoke-Dev 'PLG523' | Out-Null
        Set-Content $setup "$goodSetup broken"
        Invoke-Dev 'PLG527' | Out-Null

        Set-Content $setup $goodSetup
        $zip = Join-Path $plugin 'artifacts\Delta-1.0.0.zip'
        [IO.Compression.ZipFile]::OpenRead($zip).Entries.Name | Should -Not -Contain 'Delta.Smoke.dll'
        $hosted = Invoke-In $plugin @($script:Cli, 'dev', $core, '--host', '--host-exe', 'C:\no\host.exe')
        $hosted.Code | Should -Be 0 -Because $hosted.Output
        $hosted.Output | Should -Match 'no host found'
        $hosted.Output | Should -Match 'plugins dev add ".*obj\\Debug\\net10\.0\\plugin"'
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