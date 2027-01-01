# Run from the repository root. This never starts the importer or Gateway.
param([switch] $PublicChecksOnly)

$ErrorActionPreference = 'Stop'
$project = 'src/FuzzyTurtle.InteractiveBrokers'
dotnet restore $project --locked-mode
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

function Assert-SdkRejected([string] $Directory, [string] $Code) {
  $PSNativeCommandUseErrorActionPreference = $false
  $log = dotnet build $project --no-restore -c Release "-p:TwsApiDirectory=$Directory" 2>&1
  if ($LASTEXITCODE -eq 0 -or !($log -match "error ${Code}:")) {
    throw "Expected $Code from the importer build. $log"
  }
  Write-Host "Confirmed rejection with $Code."
}

$directory = [System.IO.Directory]::CreateTempSubdirectory()
$file = Join-Path $directory.FullName 'CSharpAPI.dll'
try {
  Assert-SdkRejected $directory.FullName 'IBKR001'
  Set-Content -LiteralPath $file -Value 'invalid'
  Assert-SdkRejected $directory.FullName 'IBKR002'
} finally {
  if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
  Remove-Item -LiteralPath $directory.FullName
}

if ($PublicChecksOnly) { exit 0 }

dotnet build $project --no-restore -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
dotnet format $project --verify-no-changes --no-restore
exit $LASTEXITCODE
