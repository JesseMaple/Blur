param(
    [string]$Output = ""
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$localSdk = Join-Path $repoRoot ".envs\dotnetenvs\sdk-8.x"
if (Test-Path -LiteralPath (Join-Path $localSdk "dotnet.exe")) {
    $env:DOTNET_ROOT = $localSdk
    $env:PATH = "$localSdk;$env:PATH"
    $dotnet = Join-Path $localSdk "dotnet.exe"
}
else {
    $command = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $command) {
        throw "未找到 .NET SDK，无法运行界面自检。"
    }

    $dotnet = $command.Source
}

if ([string]::IsNullOrWhiteSpace($Output)) {
    $Output = Join-Path $repoRoot "result\screenshots\self-check.png"
}

$env:DOTNET_NOLOGO = "1"
& $dotnet run --project (Join-Path $repoRoot "src\Blur.csproj") -c Release -- --self-check $Output
exit $LASTEXITCODE
