param(
  [string] $Root = "$PSScriptRoot/../external/InteractiveBrokers",
  [string] $Installer
)
. "$PSScriptRoot/IbkrSource.ps1"

$expected = Get-Content -Raw -LiteralPath "$Root/upstream.json" | ConvertFrom-Json -AsHashtable
if ($Installer) {
  if ((Get-FileHash -LiteralPath $Installer -Algorithm SHA256).Hash -cne $expected.installerSha256) {
    throw 'Installer SHA-256 differs from upstream.json.'
  }
  $signature = Get-AuthenticodeSignature -LiteralPath $Installer
  if ($signature.Status -ne 'Valid' -or
      $signature.SignerCertificate.GetNameInfo('SimpleName', $false) -ne 'Interactive Brokers Group, Inc.') {
    throw 'Expected a valid Interactive Brokers Group, Inc. signature.'
  }
}
$actual = Get-IbkrManifest $Root $expected.installerSha256
if ($expected.version -cne $actual.version) { throw 'SDK version differs from upstream.json.' }
$changes = @(Compare-IbkrSource $Root $Root $expected.files $actual.files)
if ($changes.Count) { throw "IBKR source differs from upstream.json`n$($changes -join "`n")" }
Write-Host "Verified IBKR $($actual.version), $($actual.files.Count) files."
