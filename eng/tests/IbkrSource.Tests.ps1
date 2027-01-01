$ErrorActionPreference = 'Stop'
$eng = Split-Path $PSScriptRoot
. "$eng/IbkrSource.ps1"

function Assert-Rejected([scriptblock] $Action, [string] $Message) {
  try {
    & $Action
  } catch {
    if ($_.Exception.Message.Contains($Message)) { return }
    throw
  }
  throw "Expected failure containing $Message"
}

$fixture = [IO.Directory]::CreateTempSubdirectory('ibkr-test-').FullName
try {
  $sdk = "$fixture/sdk"
  $client = "$sdk/source/csharpclient/client"
  foreach ($path in "$client/Properties", "$client/protobuf", "$sdk/source/proto", "$sdk/THIRD_PARTY_LICENSES") {
    [void][IO.Directory]::CreateDirectory($path)
  }
  foreach ($path in "$sdk/LICENSE", "$sdk/NOTICE", "$sdk/THIRD_PARTY_LICENSES/BSD.txt",
    "$sdk/source/proto/Test.proto", "$client/Properties/AssemblyInfo.cs", "$client/protobuf/Test.cs",
    "$client/EClient.cs", "$client/EWrapper.cs", "$client/.editorconfig", "$client/skip.dll") {
    Set-Content -LiteralPath $path -Value 'fixture'
  }
  Set-Content "$sdk/API_VersionNum.txt" 'API_Version=1054.01'
  Set-Content "$client/CSharpAPI.csproj" '<Project><TargetFramework>net8.0</TargetFramework></Project>'
  Set-Content "$fixture/installer" 'test'
  $argsForExport = @{ SdkRoot = $sdk; Installer = "$fixture/installer" }
  $first = "$fixture/first"
  $second = "$fixture/second"
  foreach ($destination in $first, $second) {
    & "$eng/Export-IbkrSource.ps1" @argsForExport -Destination $destination | Out-Null
    if (Test-Path "$destination/client/skip.dll") { throw 'Export included a DLL' }
  }
  if ((Get-FileHash "$first/upstream.json").Hash -ne (Get-FileHash "$second/upstream.json").Hash) {
    throw 'Repeated exports differ'
  }
  Set-Content "$first/CSharpAPI.csproj" 'local build settings'
  & "$eng/Test-IbkrSource.ps1" -Root $first
  Assert-Rejected { & "$eng/Test-IbkrSource.ps1" -Root $first -Installer "$sdk/NOTICE" } 'Installer SHA-256 differs'
  Assert-Rejected { & "$eng/Export-IbkrSource.ps1" @argsForExport -Destination $first } 'already exists'
  if ((Get-Content "$first/CSharpAPI.csproj") -ne 'local build settings') { throw 'Build project overwritten' }

  Set-Content "$first/client/CSharpAPI.csproj" '<Project><TargetFramework>net11.0</TargetFramework></Project>'
  Set-Content "$first/client/EClient.cs" '// Copyright changed'
  Set-Content "$first/NOTICE" 'new terms'
  Set-Content "$first/client/Extra.cs" 'added'
  Remove-Item -LiteralPath "$first/client/EWrapper.cs"
  $hash = (Get-FileHash "$fixture/installer").Hash
  $before = Get-IbkrManifest $second $hash
  $after = Get-IbkrManifest $first $hash
  $report = Compare-IbkrSource $second $first $before.files $after.files
  foreach ($change in 'Added client/Extra.cs', 'Removed client/EWrapper.cs', 'Modified client/EClient.cs',
    'Review license or notice NOTICE', 'Review copyright, license or build declarations in client/EClient.cs',
    'Review copyright, license or build declarations in client/CSharpAPI.csproj') {
    if ($report -cnotcontains $change) { throw "Missing report entry $change" }
  }
  Assert-Rejected { & "$eng/Test-IbkrSource.ps1" -Root $first } 'Modified client/EClient.cs'
  Remove-Item -LiteralPath "$client/EClient.cs"
  Assert-Rejected { & "$eng/Export-IbkrSource.ps1" @argsForExport -Destination "$fixture/bad" } 'Missing client/EClient.cs'
  [void][IO.Directory]::CreateDirectory("$client/new")
  Assert-Rejected { & "$eng/Export-IbkrSource.ps1" @argsForExport -Destination "$fixture/new" } 'Unexpected client directories'
  Write-Host 'SDK maintenance checks passed.'
} finally {
  $expectedParent = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar)
  if ((Split-Path $fixture) -eq $expectedParent -and (Split-Path $fixture -Leaf) -like 'ibkr-test-*') {
    Remove-Item -LiteralPath $fixture -Recurse -Force
  }
}
