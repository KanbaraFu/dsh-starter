param(
    [ValidateSet('All', 'Framework48', 'Net8')]
    [string]$Variant = 'All'
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root 'src\DshStarter\DshStarter.csproj'
$dist = Join-Path $root 'dist'

function Reset-OutputDirectory {
    param([string]$Path)
    if (Test-Path -LiteralPath $Path) {
        Get-ChildItem -LiteralPath $Path -Force | ForEach-Object {
            Remove-Item -LiteralPath $_.FullName -Recurse -Force
        }
    } else {
        New-Item -ItemType Directory -Path $Path -Force | Out-Null
    }
}

function Invoke-Checked {
    param([string[]]$Arguments)
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet 命令失败，退出码 $LASTEXITCODE"
    }
}

if ($Variant -eq 'All' -or $Variant -eq 'Framework48') {
    $out = Join-Path $dist 'framework48'
    Reset-OutputDirectory -Path $out
    Invoke-Checked @('build', $project, '-c', 'Release', '-f', 'net48', '--nologo')
    $exe = Join-Path $root 'src\DshStarter\bin\Release\net48\DshStarter.exe'
    if (-not (Test-Path -LiteralPath $exe)) {
        throw "未找到 .NET Framework 4.8 构建产物: $exe"
    }
    Copy-Item -LiteralPath $exe -Destination (Join-Path $out 'DshStarter.exe') -Force
    Get-ChildItem -LiteralPath $out -Filter '*.pdb' -ErrorAction SilentlyContinue | ForEach-Object {
        Remove-Item -LiteralPath $_.FullName -Force
    }
    Write-Host "[OK] dist\framework48\DshStarter.exe"
}

if ($Variant -eq 'All' -or $Variant -eq 'Net8') {
    $out = Join-Path $dist 'net8'
    Reset-OutputDirectory -Path $out
    Invoke-Checked @(
        'publish', $project, '-c', 'Release', '-f', 'net8.0-windows',
        '-r', 'win-x64', '--self-contained', 'false',
        '-p:PublishSingleFile=true', '-p:DebugType=none', '-p:DebugSymbols=false',
        '-o', $out, '--nologo'
    )
    $exe = Join-Path $out 'DshStarter.exe'
    if (-not (Test-Path -LiteralPath $exe)) {
        throw "未找到 .NET 8 构建产物: $exe"
    }
    Get-ChildItem -LiteralPath $out -Filter '*.pdb' -ErrorAction SilentlyContinue | ForEach-Object {
        Remove-Item -LiteralPath $_.FullName -Force
    }
    Write-Host "[OK] dist\net8\DshStarter.exe"
}

Get-ChildItem -LiteralPath $dist -Recurse -File | ForEach-Object {
    '{0,8:N0} KB  {1}' -f ($_.Length / 1KB), $_.FullName.Substring($root.Length + 1)
}
