# Kurulum dosyasını ve güncelleme paketlerini artifacts/releases klasörüne üretir.
# Önceki sürümün paketi o klasördeyse yalnız değişenleri içeren küçük paket de çıkar.
param(
    [Parameter(Mandatory)] [ValidatePattern('^\d+\.\d+\.\d+$')] [string] $Version,
    # Kurulum denemesi için: gerçek kurulumla karışmayan ad ve GitHub yerine bir klasör.
    [string] $Id = 'Wordurak',
    [string] $UpdateSource = ''
)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)

$app = 'artifacts/app'
if (Test-Path $app) { Remove-Item $app -Recurse -Force }
$options = @("-p:Version=$Version")
if ($UpdateSource) { $options += "-p:UpdateSource=$UpdateSource" }
dotnet publish src/Wordurak -c Release -o $app @options
if ($LASTEXITCODE) { throw 'Derlenemedi.' }

# Program .NET'i ve Velopack'i içinde taşır; lisansları birlikte dağıtılır.
$dotnet = Split-Path (Get-Command dotnet).Source
Copy-Item LICENSE "$app/LICENSE.txt"
Copy-Item data/LICENSE.md "$app/WORDS-LICENSE.md"
Copy-Item packaging/VELOPACK-LICENSE.txt $app
Copy-Item "$dotnet/LICENSE.txt" "$app/DOTNET-LICENSE.txt"
Copy-Item "$dotnet/ThirdPartyNotices.txt" "$app/THIRD-PARTY-NOTICES.txt"

dotnet tool restore
if ($LASTEXITCODE) { throw 'vpk yüklenemedi.' }
dotnet vpk pack --packId $Id --packVersion $Version --packDir $app --mainExe Wordurak.exe `
    --packTitle Wordurak --packAuthors Wordurak --icon src/Wordurak/wordurak.ico `
    --splashImage packaging/kurulum.png --splashProgressColor '#2F6B57' `
    --shortcuts StartMenuRoot --outputDir artifacts/releases
if ($LASTEXITCODE) { throw 'Paketlenemedi.' }
