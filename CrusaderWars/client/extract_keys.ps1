$raw = Get-Content -Raw -Encoding UTF8 Strings.resx
$m = [regex]::Matches($raw, '(?s)<data name="([^"]+)"[^>]*>\s*<value>(.*?)</value>\s*</data>')
Write-Output ("count=" + $m.Count)
$out = @()
foreach ($x in $m) { $out += ($x.Groups[1].Value + '|||' + $x.Groups[2].Value) }
$out | Out-File -FilePath keys.txt -Encoding UTF8
Write-Output 'written'
