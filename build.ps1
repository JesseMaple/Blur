param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [switch]$Publish,
    [switch]$RunTests
)

$ErrorActionPreference = "Stop"
$repoRoot = $PSScriptRoot
$localSdk = Join-Path $repoRoot ".envs\dotnetenvs\sdk-8.x"
if (Test-Path -LiteralPath (Join-Path $localSdk "dotnet.exe")) {
    $env:DOTNET_ROOT = $localSdk
    $env:PATH = "$localSdk;$env:PATH"
    $dotnet = Join-Path $localSdk "dotnet.exe"
}
else {
    $command = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $command) {
        throw "未找到 .NET SDK。请先安装 .NET 8 SDK（或更高版本），然后重新运行 build.ps1。"
    }

    $dotnet = $command.Source
}

$env:DOTNET_NOLOGO = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$project = Join-Path $repoRoot "src\Blur.csproj"

Write-Host "正在还原并构建 Blur（$Configuration）..."
& $dotnet restore $project --nologo
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

& $dotnet build $project -c $Configuration --no-restore --nologo
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

if ($Publish) {
    $outputDirectory = Join-Path $repoRoot "result\publish"
    Write-Host "正在发布 win-x64 单文件自包含产物到 $outputDirectory ..."
    & $dotnet publish $project -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:DebugType=None -p:DebugSymbols=false `
        -o $outputDirectory --nologo
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

if ($RunTests) {
    & (Join-Path $repoRoot "tests\run-tests.ps1")
    exit $LASTEXITCODE
}

exit 0
