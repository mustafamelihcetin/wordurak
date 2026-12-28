# Microsoft Store paketini (.msix) artifacts/store klasörüne üretir. Paket imzasızdır; Store kendisi imzalar.
param(
    # Store ilk sayının 0 olmasını kabul etmez ve bunu ancak yüklerken söyler.
    [Parameter(Mandatory)] [ValidatePattern('^[1-9]\d*\.\d+\.\d+$')] [string] $Version,
    # Üçü de Partner Center > Product identity sayfasından harfi harfine.
    [Parameter(Mandatory)] [string] $IdentityName,
    [Parameter(Mandatory)] [ValidatePattern('^CN=')] [string] $Publisher,
    [Parameter(Mandatory)] [string] $PublisherDisplayName
)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path (Split-Path $PSScriptRoot))

$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe" |
    Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1 -ExpandProperty DirectoryName
if (-not $sdk) { throw 'Windows SDK bulunamadı.' }

$out = 'artifacts/store'
$app = "$out/app"
foreach ($old in $app, "$out/resources") { if (Test-Path $old) { Remove-Item $old -Recurse -Force } }
dotnet publish src/Wordurak -c Release -o $app -p:Store=true "-p:Version=$Version"
if ($LASTEXITCODE) { throw 'Derlenemedi.' }

$dotnet = Split-Path (Get-Command dotnet).Source
Copy-Item LICENSE "$app/LICENSE.txt"
Copy-Item data/LICENSE.md "$app/WORDS-LICENSE.md"
Copy-Item "$dotnet/LICENSE.txt" "$app/DOTNET-LICENSE.txt"
Copy-Item "$dotnet/ThirdPartyNotices.txt" "$app/THIRD-PARTY-NOTICES.txt"

[xml]$manifest = Get-Content packaging/store/AppxManifest.xml -Raw -Encoding UTF8
$manifest.Package.Identity.Name = $IdentityName
$manifest.Package.Identity.Publisher = $Publisher
$manifest.Package.Identity.Version = "$Version.0"
$manifest.Package.Properties.PublisherDisplayName = $PublisherDisplayName
$manifest.Save((Join-Path (Get-Location) "$app/AppxManifest.xml"))

# makepri yalnız simgelerin bulunduğu klasörü görmeli; yoksa bütün dll'leri de kaynak sayar.
Copy-Item packaging/store/Assets "$app/Assets" -Recurse
New-Item -ItemType Directory "$out/resources" | Out-Null
Copy-Item packaging/store/Assets "$out/resources/Assets" -Recurse
& "$sdk/makepri.exe" createconfig /cf "$out/priconfig.xml" /dq tr-TR /pv 10.0.0 /o | Out-Null
[xml]$config = Get-Content "$out/priconfig.xml" -Raw
$packaging = $config.resources.SelectSingleNode('packaging')
if ($packaging) { [void]$config.resources.RemoveChild($packaging) }
$config.Save((Join-Path (Get-Location) "$out/priconfig.xml"))
& "$sdk/makepri.exe" new /pr "$out/resources" /cf "$out/priconfig.xml" /of "$app/resources.pri" /mn "$app/AppxManifest.xml" /o | Out-Null
if ($LASTEXITCODE) { throw 'Kaynak dosyası üretilemedi.' }

$package = "$out/Wordurak-$Version.0-x64.msix"
& "$sdk/makeappx.exe" pack /d $app /p $package /o | Select-Object -Last 1
if ($LASTEXITCODE) { throw 'Paketlenemedi.' }
Get-Item $package
