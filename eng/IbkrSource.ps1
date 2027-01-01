# Shared by the exporter and the offline check. Only upstream paths belong here.
$ErrorActionPreference = 'Stop'
$vendorRoot = Join-Path $PSScriptRoot '../external/InteractiveBrokers'
$metadata = 'LICENSE', 'NOTICE', 'API_VersionNum.txt'
$trees = 'client', 'proto', 'THIRD_PARTY_LICENSES'

function Get-IbkrManifest([string] $Root, [string] $InstallerHash) {
  if ($InstallerHash -cnotmatch '^[0-9A-F]{64}$') { throw 'Invalid installer SHA-256.' }
  $base = (Get-Item -LiteralPath $Root).FullName
  $version = (Get-Content -Raw -LiteralPath "$base/API_VersionNum.txt").Trim()
  if ($version -cnotmatch '^API_Version=(\d+\.\d+)$') { throw "Unexpected version file in $base" }
  $release = $Matches[1]
  $files = foreach ($name in $metadata) { Get-Item -LiteralPath "$base/$name" }
  $files += foreach ($tree in $trees) { Get-ChildItem -LiteralPath "$base/$tree" -Recurse -File -Force }
  $hashes = [Collections.Generic.SortedDictionary[string,string]]::new([StringComparer]::Ordinal)
  foreach ($file in $files) {
    $path = [IO.Path]::GetRelativePath($base, $file.FullName).Replace('\', '/')
    if ($file.LinkType -or !$file.Length) { throw "Invalid upstream file $path" }
    $hashes.Add($path, (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash)
  }
  return [ordered]@{ version = $release; installerSha256 = $InstallerHash; files = $hashes }
}

function Compare-IbkrSource([string] $Before, [string] $After, $OldFiles, $NewFiles) {
  foreach ($path in $OldFiles.Keys) {
    if (!$NewFiles.ContainsKey($path)) {
      "Removed $path"
    } elseif ($OldFiles[$path] -cne $NewFiles[$path]) {
      "Modified $path"
      if ($Before -eq $After) { continue }
      if ($path -match '^(LICENSE|NOTICE|THIRD_PARTY_LICENSES/)') { "Review license or notice $path" }
      if ($path -match '\.(cs|proto|csproj)$') {
        $pattern = 'copyright|license|warranty|targetframework|packagereference'
        $old = Select-String -LiteralPath "$Before/$path" -Pattern $pattern | ForEach-Object Line
        $new = Select-String -LiteralPath "$After/$path" -Pattern $pattern | ForEach-Object Line
        if (($old -join "`n") -cne ($new -join "`n")) {
          "Review copyright, license or build declarations in $path"
          if ($path.EndsWith('.csproj')) {
            "Previous: $($old -join ' ')"
            "Proposed: $($new -join ' ')"
          }
        }
      }
    }
  }
  foreach ($path in $NewFiles.Keys) {
    if (!$OldFiles.ContainsKey($path)) { "Added $path" }
  }
}
