param(
    [string]$OutputDir = ".\publish\win-x64"
)

dotnet publish src/Xclener.App/Xclener.App.csproj `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $OutputDir

if ($LASTEXITCODE -eq 0) {
    Write-Host "Ejecutable portable generado en: $OutputDir" -ForegroundColor Green
}
