param(
    [string]$Filter = ""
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
        throw "未找到 .NET SDK。请先安装 .NET 8 SDK（或更高版本），或按 README 放入便携 SDK。"
    }

    $dotnet = $command.Source
}

$env:DOTNET_NOLOGO = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$arguments = @(
    "run",
    "--project", (Join-Path $PSScriptRoot "Blur.Tests\Blur.Tests.csproj"),
    "-c", "Release"
)
if (-not [string]::IsNullOrWhiteSpace($Filter)) {
    $arguments += "--"
    $arguments += "--filter"
    $arguments += $Filter
}

& $dotnet @arguments
exit $LASTEXITCODE
