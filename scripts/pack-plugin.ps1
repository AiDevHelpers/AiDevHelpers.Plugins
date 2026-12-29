# Builds <Name>-<Version>.zip from a plugin's build output and its hand-written plugin.xml, README.md and CHANGELOG.md.
# The script writes the version and each listed assembly's SHA-256 into plugin.xml. Check the zip with `plugins validate`.
param(
    [string]$PluginFolder,
    [string]$BuildOutput,
    [string]$Version,
    [string]$OutputDir,
    [switch]$NoPause
)

try {
    $ErrorActionPreference = 'Stop'
    foreach ($name in 'PluginFolder', 'BuildOutput', 'Version', 'OutputDir') {
        if (-not (Get-Variable $name -ValueOnly)) { throw "-$name is required." }
    }
    if ($Version -notmatch '^\d+(\.\d+){1,3}$') { throw "Version '$Version' must be digits and dots only." }

    # Assemblies the host already has; a plugin never ships these.
    $hostProvided = 'AiDevHelpers.Plugins.Abstractions.dll', 'ModelContextProtocol*.dll',
        'Microsoft.Extensions.DependencyInjection*.dll', 'Microsoft.Extensions.Configuration*.dll', 'Microsoft.Extensions.Logging*.dll',
        'Microsoft.Extensions.Options*.dll', 'Microsoft.Extensions.Primitives.dll',
        'Microsoft.Extensions.Hosting.Abstractions.dll', 'Microsoft.Extensions.Diagnostics.Abstractions.dll', 'Microsoft.Extensions.FileProviders.Abstractions.dll'

    foreach ($file in 'plugin.xml', 'README.md', 'CHANGELOG.md') {
        if (-not (Test-Path (Join-Path $PluginFolder $file))) { throw "$file is missing from $PluginFolder." }
    }
    $xml = [xml]::new()
    $xml.PreserveWhitespace = $true
    $xml.Load((Resolve-Path (Join-Path $PluginFolder 'plugin.xml')).Path)
    $xml.DocumentElement.SetAttribute('Version', $Version)
    $pluginName = $xml.DocumentElement.GetAttribute('Name')
    if ($pluginName -notmatch '^[A-Za-z][A-Za-z0-9.]*$') { throw "Plugin Name '$pluginName' cannot be used as a file name." }
    $listed = @($xml.DocumentElement.Assemblies.ChildNodes | Where-Object { $_.NodeType -eq 'Element' })
    $listedNames = @($listed | ForEach-Object { $_.GetAttribute('File') })

    $stray = @(Get-ChildItem $BuildOutput -Filter *.dll | Where-Object {
            $dll = $_.Name
            $dll -notin $listedNames -and -not ($hostProvided | Where-Object { $dll -like $_ })
        })
    if ($stray) { throw "Not listed in plugin.xml and not provided by the host: $($stray.Name -join ', ')." }

    New-Item -ItemType Directory -Force $OutputDir | Out-Null
    $stage = Join-Path (Resolve-Path $OutputDir).Path ".stage-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory $stage | Out-Null
    try {
        foreach ($element in $listed) {
            $file = $element.GetAttribute('File')
            if ($file -ne [IO.Path]::GetFileName($file)) { throw "Assembly '$file' must be a plain file name." }
            Copy-Item (Join-Path $BuildOutput $file) $stage
            $element.SetAttribute('Sha256', (Get-FileHash (Join-Path $stage $file) -Algorithm SHA256).Hash)
        }
        $xml.Save((Join-Path $stage 'plugin.xml'))
        Copy-Item (Join-Path $PluginFolder 'README.md'), (Join-Path $PluginFolder 'CHANGELOG.md') $stage
        Get-ChildItem $BuildOutput -Directory | ForEach-Object {
            $satellites = @(Get-ChildItem $_.FullName -Filter *.resources.dll | Where-Object { ($_.Name -replace '\.resources\.dll$', '.dll') -in $listedNames })
            if ($satellites) {
                $culture = New-Item -ItemType Directory (Join-Path $stage $_.Name)
                Copy-Item $satellites.FullName $culture
            }
        }
        $zip = Join-Path (Resolve-Path $OutputDir).Path "$pluginName-$Version.zip"
        if (Test-Path $zip) { Remove-Item $zip }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip)
        Write-Host "Built $zip"
    }
    finally {
        Remove-Item -Recurse -Force $stage
    }
}
catch {
    Write-Host "pack-plugin failed: $($_.Exception.Message)"
    if (-not $NoPause) { Read-Host 'Press Enter to close' | Out-Null }
    exit 1
}
