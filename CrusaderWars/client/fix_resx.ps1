$path = Join-Path $PSScriptRoot 'Strings.resx'
$c = Get-Content -Raw -Encoding UTF8 $path
$bad = "  </data>`r`n  </data>`r`n  <data name=`"LoadingBattleTools`""
$good = "  </data>`r`n  <data name=`"LoadingBattleTools`""
if ($c.Contains($bad)) {
    $c = $c.Replace($bad, $good)
    Set-Content -Path $path -Value $c -Encoding UTF8 -NoNewline
    Write-Output 'FIXED: removed stray </data>'
} else {
    Write-Output 'PATTERN NOT FOUND - inspecting tail'
    $c.Substring($c.Length - 500)
}
