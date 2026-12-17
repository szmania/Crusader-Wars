# Removes duplicate <data> entries from Strings.resx, keeping the FIRST occurrence.
$path = Join-Path $PSScriptRoot 'Strings.resx'
$raw = Get-Content -Raw -Encoding UTF8 $path
$m = [regex]::Matches($raw, '(?s)<data name="([^"]+)"[^>]*>\s*<value>(.*?)</value>\s*</data>')
$seen = @{}
$removed = 0
$sb = New-Object System.Text.StringBuilder
$last = 0
foreach ($x in $m) {
    $name = $x.Groups[1].Value
    if ($seen.ContainsKey($name)) {
        # skip this duplicate block
        [void]$sb.Append($raw.Substring($last, $x.Index - $last))
        $last = $x.Index + $x.Length
        $removed++
        Write-Output ("removed dup: " + $name)
    } else {
        $seen[$name] = $true
    }
}
[void]$sb.Append($raw.Substring($last))
Set-Content -Path $path -Value $sb.ToString() -Encoding UTF8 -NoNewline
Write-Output ("removed=" + $removed + " unique=" + $seen.Count)
