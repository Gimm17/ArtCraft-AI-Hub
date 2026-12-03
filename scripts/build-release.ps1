param(
  [string]$Version = "",
  [switch]$Upload
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
Set-Location $Root

if (-not $Version) {
  [xml]$csproj = Get-Content (Join-Path $Root "ArtCraftAIHub.csproj")
  $Version = $csproj.Project.PropertyGroup.Version.Trim()
}
$Tag = if ($Version.StartsWith("v")) { $Version } else { "v$Version" }
$SemVer = $Tag.TrimStart("v", "V")

Write-Host "=== Building ArtCraft AI Hub $Tag ($SemVer) ===" -ForegroundColor Cyan

Remove-Item "dist-portable", "release-assets" -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path "release-assets" -Force | Out-Null

# 1. Self-contained Single-File Portable build (win-x64)
dotnet publish "ArtCraftAIHub.csproj" `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:Version=$SemVer `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none `
  -p:DebugSymbols=false `
  -o "dist-portable" `
  --nologo

# Bundle standalone Gemini Web proxy scripts & icons into Portable folder
New-Item -ItemType Directory -Path "dist-portable\gemini-proxy" -Force | Out-Null
Copy-Item "Start_Gemini_Web_MCP.bat", "icon.ico", "app_icon.png", "README.md" "dist-portable\" -Force
Copy-Item "gemini-proxy\package.json", "gemini-proxy\package-lock.json", "gemini-proxy\artcraft-figcraft-wrapper.mjs" "dist-portable\gemini-proxy\" -Force

$PortableExe = "release-assets\ArtCraft-AI-Hub-Portable-$Tag-win-x64.exe"
$PortableZip = "release-assets\ArtCraft-AI-Hub-Portable-$Tag-win-x64.zip"
$PayloadZip  = "release-assets\payload.zip"

Copy-Item "dist-portable\ArtCraftAIHub.exe" $PortableExe -Force
Compress-Archive -Path "dist-portable\*" -DestinationPath $PortableZip -Force
Copy-Item $PortableZip $PayloadZip -Force

# 2. Compile Native Windows Setup Installer (.exe) embedding payload.zip
$SetupOutDir = "release-assets\setup-tmp"
dotnet publish "installer\ArtCraftSetup\ArtCraftSetup.csproj" `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:Version=$SemVer `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none `
  -p:DebugSymbols=false `
  -o $SetupOutDir `
  --nologo

$SetupExe = "release-assets\ArtCraft-AI-Hub-Setup-$Tag.exe"
Copy-Item "$SetupOutDir\ArtCraftAIHubSetup.exe" $SetupExe -Force
Remove-Item $SetupOutDir, $PayloadZip -Recurse -Force -ErrorAction SilentlyContinue

Write-Host ""
Write-Host "Release artifacts built:" -ForegroundColor Green
Get-ChildItem "release-assets" | Format-Table Name, @{Label="Size (MB)"; Expression={[math]::Round($_.Length / 1MB, 2)}}

if ($Upload) {
  Write-Host "Uploading release $Tag to GitHub (Gimm17/ArtCraft-AI-Hub)..." -ForegroundColor Cyan
  $exists = $true
  try { gh release view $Tag --repo "Gimm17/ArtCraft-AI-Hub" | Out-Null } catch { $exists = $false }
  if ($exists) {
    gh release upload $Tag $SetupExe $PortableExe $PortableZip --repo "Gimm17/ArtCraft-AI-Hub" --clobber
  } else {
    gh release create $Tag $SetupExe $PortableExe $PortableZip `
      --repo "Gimm17/ArtCraft-AI-Hub" `
      --title "ArtCraft AI Hub $Tag — Warm Compact Studio" `
      --generate-notes
  }
}
