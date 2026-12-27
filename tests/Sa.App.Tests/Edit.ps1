param([Parameter(Mandatory)][string]$Root)
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath $Root).Path
if ((Get-Content -LiteralPath (Join-Path $Root 'test-only.txt') -Raw) -cne 'Launcher R04') {
    throw 'Expected an isolated R04 test project.'
}

$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$dll = Join-Path $repo 'tests/Sa.App.Tests/bin/Release/net10.0/Sa.App.Tests.dll'
$project = Join-Path $Root 'project'
$ledger = Join-Path $project 'ked-sources.json'
$before = (Get-FileHash -LiteralPath $ledger).Hash
$oldRoot = $env:SA_R04_EDIT_ROOT
$oldRender = $env:SA_RENDER_DIR
try {
    $env:SA_R04_EDIT_ROOT = $Root
    $env:SA_RENDER_DIR = Join-Path $Root 'assets-render'
    dotnet vstest $dll '--TestCaseFilter:FullyQualifiedName=Sa.App.Tests.OriginWindowTests.RoundTrip'
    if ($LASTEXITCODE -ne 0) { throw 'Assets R04 edit failed.' }

    $expected = [ordered]@{
        'assets/backgrounds/night.png' = 'Blue.png'
        'assets/portraits/mina/a/01.png' = 'Red.png'
        'assets/portraits/mina/a/02.png' = 'Red.png'
    }
    foreach ($path in $expected.Keys) {
        $hash = (Get-FileHash -LiteralPath (Join-Path $project $path)).Hash
        $fixture = Join-Path $repo ('tests/R04/' + $expected[$path])
        if ($hash -ne (Get-FileHash -LiteralPath $fixture).Hash) { throw "Unexpected image: $path" }
        Write-Output "$path $hash"
    }
    if ((Get-FileHash -LiteralPath $ledger).Hash -ne $before) { throw 'The project ledger changed.' }
    Write-Output "ked-sources.json $before"
} finally {
    $env:SA_R04_EDIT_ROOT = $oldRoot
    $env:SA_RENDER_DIR = $oldRender
}
