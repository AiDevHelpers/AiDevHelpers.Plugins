try {
    $r = Invoke-Pester scripts/tests -PassThru -Output None
    "passed $($r.PassedCount) failed $($r.FailedCount)"
    foreach ($f in $r.Failed) { $f.Name; $f.ErrorRecord | Out-String -Width 250 | ForEach-Object { $_.Substring(0, [Math]::Min(3000, $_.Length)) } }
    foreach ($b in $r.FailedBlocks) { $b.ErrorRecord | Out-String }
}
catch { $_.Exception.Message; exit 1 }
