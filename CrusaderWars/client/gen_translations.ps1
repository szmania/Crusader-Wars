#!/usr/bin/env pwsh
# Generates the 10 culture-specific Strings.*.resx files from translations/<lang>.json.
# Reads the canonical key order from Strings.resx; keys without a translation are omitted
# so ResourceManager falls back to the neutral (English) value at runtime.
$ErrorActionPreference = 'Stop'
$base = $PSScriptRoot
$src = Join-Path $base 'Strings.resx'
$trDir = Join-Path $base 'translations'

$raw = Get-Content -Raw -Encoding UTF8 $src
$m = [regex]::Matches($raw, '(?s)<data name="([^"]+)"[^>]*>\s*<value>(.*?)</value>\s*</data>')
$keys = New-Object System.Collections.ArrayList
foreach ($x in $m) { [void]$keys.Add($x.Groups[1].Value) }
Write-Output ("base keys: " + $keys.Count)

$header = @"
<?xml version="1.0" encoding="utf-8"?>
<root>
  <resheader name="resmimetype">
    <value>text/microsoft-resx</value>
  </resheader>
  <resheader name="version">
    <value>2.0</value>
  </resheader>
  <resheader name="reader">
    <value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
  <resheader name="writer">
    <value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
"@

function Esc([string]$s) {
    if ($null -eq $s) { return '' }
    return [System.Security.SecurityElement]::Escape($s)
}

$langs = @('fr','de','ja','ko','pl','ru','zh-CN','es','pt','tr')
foreach ($lang in $langs) {
    $tPath = Join-Path $trDir ($lang + '.json')
    if (-not (Test-Path $tPath)) { Write-Output ("SKIP (no file): " + $lang); continue }
    $map = Get-Content -Raw -Encoding UTF8 $tPath | ConvertFrom-Json
    $sb = New-Object System.Text.StringBuilder
    [void]$sb.Append($header)
    $missing = 0
    foreach ($k in $keys) {
        $v = $null
        if ($map.PSObject.Properties.Name -contains $k) { $v = $map.$k }
        # Omit keys with no translation so ResourceManager falls back to the neutral (English) value.
        if ($null -eq $v -or $v -eq '') { $missing++; continue }
        [void]$sb.Append("  <data name=`"$k`" xml:space=`"preserve`">`r`n    <value>$(Esc $v)</value>`r`n  </data>`r`n")
    }
    [void]$sb.Append("</root>`r`n")
    $out = Join-Path $base ("Strings." + $lang + ".resx")
    Set-Content -Path $out -Value $sb.ToString() -Encoding UTF8 -NoNewline
    Write-Output ("wrote " + $out + " translated=" + ($keys.Count - $missing) + " fallback=" + $missing)
}
Write-Output 'DONE'
