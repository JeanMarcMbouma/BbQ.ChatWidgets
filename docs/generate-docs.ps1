[CmdletBinding()]
param(
    [switch]$SkipJsDocs
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Assert-Command {
    param([Parameter(Mandatory = $true)][string]$Name)

    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        throw "Required command '$Name' was not found in PATH."
    }
}

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..')
Push-Location $repoRoot

try {
    Assert-Command dotnet
    Assert-Command docfx

    Write-Host 'Building .NET project (Release)...'
    dotnet build 'BbQ.ChatWidgets/BbQ.ChatWidgets.csproj' -c Release

    Write-Host 'Generating DocFX API metadata...'
    docfx metadata 'docfx.json'

    $siteDir = Join-Path $repoRoot '_site'
    if (Test-Path $siteDir) {
        Remove-Item -LiteralPath $siteDir -Recurse -Force
    }
    Write-Host 'Building DocFX site into ./_site ...'
    docfx build 'docfx.json' -o $siteDir

    if (-not $SkipJsDocs) {
        if (Get-Command npm -ErrorAction SilentlyContinue) {
            Assert-Command node
            Write-Host 'Installing JS dependencies (npm ci)...'
            Push-Location 'js'
            try {
                npm ci
                Write-Host 'Generating JS docs (TypeDoc) into ./_site/js ...'
                npm exec -- typedoc --out '../_site/js'
            }
            finally {
                Pop-Location
            }
            node 'scripts/finalize-docs.mjs' $siteDir
        }
        else {
            Write-Warning 'npm not found - skipping JS docs.'
        }
    }
}
finally {
    Pop-Location
}
