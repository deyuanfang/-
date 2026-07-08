# Build Script for FlowTrans V1.0
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1

$ErrorActionPreference = "Stop"
$Version = "1.0.0"
$BuildDir = ".\build"
$PublishDir = "$BuildDir\publish"
$PackageDir = "$BuildDir\package"

Write-Host "=== FlowTrans Build Pipeline v$Version ===" -ForegroundColor Cyan

# Step 1: Clean
Write-Host "[1/6] Cleaning..." -ForegroundColor Yellow
Remove-Item -Recurse -Force $BuildDir -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $PublishDir, $PackageDir | Out-Null

# Step 2: Restore
Write-Host "[2/6] Restoring NuGet packages..." -ForegroundColor Yellow
dotnet restore FlowTrans.sln

# Step 3: Build
Write-Host "[3/6] Building solution..." -ForegroundColor Yellow
dotnet build FlowTrans.sln --configuration Release --no-restore

# Step 4: Test
Write-Host "[4/6] Running tests..." -ForegroundColor Yellow
dotnet test FlowTrans.sln --configuration Release --no-build --verbosity normal

if ($LASTEXITCODE -ne 0) {
    Write-Host "TESTS FAILED! Aborting build." -ForegroundColor Red
    exit 1
}

# Step 5: Publish (single-file self-contained)
Write-Host "[5/6] Publishing..." -ForegroundColor Yellow
dotnet publish FlowTrans.App\FlowTrans.App.csproj `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    --output $PublishDir

# Step 6: Generate icons
Write-Host "[6/6] Generating icons..." -ForegroundColor Yellow
dotnet run --project FlowTrans.App --generate-icons

# Copy docs
Copy-Item -Path "docs\*" -Destination $PackageDir -Recurse

Write-Host ""
Write-Host "=== Build Complete ===" -ForegroundColor Green
Write-Host "Published app: $PublishDir\FlowTrans.exe" -ForegroundColor Green
Write-Host "Package dir:    $PackageDir" -ForegroundColor Green
Write-Host ""
Write-Host "To create MSI installer, run:" -ForegroundColor Cyan
Write-Host "  dotnet build FlowTrans.Installer\FlowTrans.Installer.wixproj --configuration Release"
