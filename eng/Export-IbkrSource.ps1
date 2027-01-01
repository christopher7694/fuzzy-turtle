# Stage only source and attribution files for review, never installed binaries.
param(
  [Parameter(Mandatory)] [string] $SdkRoot,
  [Parameter(Mandatory)] [string] $Installer,
  [Parameter(Mandatory)] [string] $Destination
)

. "$PSScriptRoot/IbkrSource.ps1"
$installerHash = (Get-FileHash -LiteralPath $Installer -Algorithm SHA256).Hash
$client = Join-Path $SdkRoot 'source/csharpclient/client'
$unexpected = Get-ChildItem -LiteralPath $client -Directory -Force |
  Where-Object Name -CNotIn 'Properties', 'protobuf', 'bin', 'obj'
if ($unexpected) { throw "Unexpected client directories: $unexpected" }
if (Test-Path -LiteralPath $Destination) { throw "Destination already exists: $Destination" }
$output = New-Item -ItemType Directory -Path $Destination
foreach ($name in $metadata) {
  Copy-Item -LiteralPath (Join-Path $SdkRoot $name) -Destination $output.FullName
}

$sets = @{
  'client' = @($client, '*.cs')
  'client/Properties' = @("$client/Properties", '*.cs')
  'client/protobuf' = @("$client/protobuf", '*.cs')
  'proto' = @("$SdkRoot/source/proto", '*.proto')
  'THIRD_PARTY_LICENSES' = @("$SdkRoot/THIRD_PARTY_LICENSES", '*.txt')
}

foreach ($path in $sets.Keys) {
  $source, $pattern = $sets[$path]
  if ($path -ne 'client' -and (Get-ChildItem -LiteralPath $source -Directory -Force)) {
    throw "Unexpected subdirectory in $source"
  }
  $target = Join-Path $output.FullName $path
  [void][System.IO.Directory]::CreateDirectory($target)
  $files = Get-ChildItem -LiteralPath $source -Filter $pattern -File
  if (!$files) { throw "No $pattern files in $source" }
  $files | Copy-Item -Destination $target
}
Copy-Item -LiteralPath "$client/.editorconfig", "$client/CSharpAPI.csproj" -Destination "$output/client"

foreach ($required in 'client/EClient.cs', 'client/EWrapper.cs', 'client/Properties/AssemblyInfo.cs') {
  if (!(Test-Path -LiteralPath "$output/$required" -PathType Leaf)) { throw "Missing $required" }
}
$candidate = Get-IbkrManifest $output.FullName $installerHash
$current = Get-IbkrManifest $vendorRoot $installerHash
Write-Host "IBKR $($current.version) -> $($candidate.version), installer SHA-256 $installerHash"
Compare-IbkrSource $vendorRoot $output.FullName $current.files $candidate.files
$json = ($candidate | ConvertTo-Json -Depth 4).Replace("`r`n", "`n")
[IO.File]::WriteAllText("$output/upstream.json", "$json`n")
