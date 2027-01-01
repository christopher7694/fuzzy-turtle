# Stage only source and attribution files for review, never installed binaries.
param(
  [Parameter(Mandatory)] [string] $SdkRoot,
  [Parameter(Mandatory)] [string] $Destination
)

$ErrorActionPreference = 'Stop'
$client = Join-Path $SdkRoot 'source/csharpclient/client'
$output = New-Item -ItemType Directory -Path $Destination
foreach ($name in 'LICENSE', 'NOTICE', 'API_VersionNum.txt') {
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
  $target = Join-Path $output.FullName $path
  [void][System.IO.Directory]::CreateDirectory($target)
  $files = Get-ChildItem -LiteralPath $source -Filter $pattern -File
  if (!$files) { throw "No $pattern files in $source" }
  $files | Copy-Item -Destination $target
}
Copy-Item -LiteralPath "$client/.editorconfig", "$client/CSharpAPI.csproj" -Destination "$output/client"
