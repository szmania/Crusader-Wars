$raw = Get-Content -Raw -Encoding UTF8 Strings.resx
$m = [regex]::Matches($raw, '(?s)<data name="([^"]+)"[^>]*>\s*<value>(.*?)</value>\s*</data>')
$names = @()
foreach ($x in $m) { $names += $x.Groups[1].Value }
$dupes = $names | Group-Object | Where-Object { $_.Count -gt 1 }
if ($dupes) { $dupes | ForEach-Object { Write-Output ($_.Name + ' x' + $_.Count) } } else { Write-Output 'NO DUPES' }
Write-Output ('total=' + $names.Count)
