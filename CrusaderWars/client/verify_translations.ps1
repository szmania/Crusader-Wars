# Verifies entry counts and missing keys for each Strings.<lang>.resx.
$base = $PSScriptRoot
$keys = Get-Content (Join-Path $base 'keynames.txt') | ForEach-Object { $_.Trim() } | Where-Object { $_ }
foreach ($f in Get-ChildItem (Join-Path $base 'Strings*.resx')) {
    $raw = Get-Content -Raw -Encoding UTF8 $f.FullName
    $m = [regex]::Matches($raw, '<data name="([^"]+)"')
    $names = @()
    foreach ($x in $m) { $names += $x.Groups[1].Value }
    $missing = @()
    foreach ($k in $keys) { if ($names -notcontains $k) { $missing += $k } }
    $extra = if ($missing.Count -gt 0 -and $missing.Count -le 12) { ' [' + ($missing -join ',') + ']' } else { '' }
    Write-Output ($f.Name + ': entries=' + $names.Count + ' missing=' + $missing.Count + $extra)
}
