# Store paketini gerçekten kurup sınar. Yönetici izni ister ve ekranda pencere açar: yalnız GitHub'ın
# deneme bilgisayarında (.github/workflows/store.yml) koşulur, kişisel bilgisayarda çalıştırma.
param([string] $Version = '1.0.0', [string] $Out = 'artifacts/store/sonuc')
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'Bu betik yalnız GitHub Actions içindir.' }
New-Item -ItemType Directory -Force $Out | Out-Null
$failed = @()
function Check($name, $ok, $detail = '') {
    $line = "$(if ($ok) { 'GECTI' } else { 'KALDI' }) | $name | $detail"
    $line; Add-Content "$Out/sonuc.txt" $line -Encoding utf8
    if (-not $ok) { $script:failed += "$name ($detail)" }
}
function Shot($name) {
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    $area = [Windows.Forms.SystemInformation]::VirtualScreen
    $image = New-Object Drawing.Bitmap $area.Width, $area.Height
    [Drawing.Graphics]::FromImage($image).CopyFromScreen($area.Location, [Drawing.Point]::Empty, $area.Size)
    $image.Save((Join-Path (Resolve-Path $Out) "$name.png"))
}

$subject = 'CN=WordurakDeneme'
./packaging/store/pack-store.ps1 -Version $Version -IdentityName WordurakDeneme -Publisher $subject -PublisherDisplayName Deneme
$package = "artifacts/store/Wordurak-$Version.0-x64.msix"

$certificate = New-SelfSignedCertificate -Type Custom -Subject $subject -KeyUsage DigitalSignature -CertStoreLocation Cert:\CurrentUser\My `
    -TextExtension '2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}'
Export-Certificate -Cert $certificate -FilePath "$env:RUNNER_TEMP/deneme.cer" | Out-Null
Import-Certificate "$env:RUNNER_TEMP/deneme.cer" -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\signtool.exe" | Select-Object -Last 1 -ExpandProperty FullName
& $signtool sign /fd SHA256 /sha1 $certificate.Thumbprint $package | Out-Null
Check 'Paket imzalandi' ($LASTEXITCODE -eq 0)

# GitHub sürümünden geçen kişi: %AppData%'da eski ilerleme var.
$old = "$env:APPDATA\Wordurak"
New-Item -ItemType Directory -Force $old | Out-Null
Copy-Item tests/Wordurak.Tests/saved-v2.json "$old\progress.json"
$before = (Get-FileHash "$old\progress.json").Hash

Add-AppxPackage $package
$app = Get-AppxPackage WordurakDeneme
Check 'Paket kuruldu' ($null -ne $app) $app.PackageFullName
$data = "$env:LOCALAPPDATA\Packages\$($app.PackageFamilyName)\LocalState"
function Launch { Start-Process explorer.exe "shell:AppsFolder\$($app.PackageFamilyName)!Wordurak" }
function Mine { Get-Process Wordurak -ErrorAction SilentlyContinue }

Launch; Start-Sleep 12
Check 'Calisiyor' (@(Mine).Count -eq 1) "surec $(@(Mine).Count)"
Shot 'acilis'
Check 'Eski ilerleme aktarildi' (Test-Path "$data\progress.json") $data
$words = (Get-Content "$data\progress.json" -Raw | ConvertFrom-Json).Words.PSObject.Properties.Name
Check 'Kelimeler ayni' (@('discuss', 'apply', 'avoid' | Where-Object { $_ -notin $words }).Count -eq 0) ($words -join ',')
Check 'Eski dosya degismedi' ((Get-FileHash "$old\progress.json").Hash -eq $before)
Check 'AppData yonlendirmesi yok' (-not (Test-Path "$env:LOCALAPPDATA\Packages\$($app.PackageFamilyName)\LocalCache\Roaming\Wordurak"))

Launch; Start-Sleep 6
Check 'Ikinci acilista tek kopya' (@(Mine).Count -eq 1)
$window = (Mine).MainWindowTitle
Check 'Ikinci acilista ayarlar acildi' ($window -eq 'Wordurak') $window
Shot 'ayarlar'

# "Windows ile başlat" anahtarı gerçek göreve yazıyor mu?
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$root = [Windows.Automation.AutomationElement]::FromHandle((Mine).MainWindowHandle)
$byName = { param($n) $root.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), $n)) }
# Yanındaki yazı da aynı adı taşır; anahtar olan aranır.
$switch = $root.FindFirst('Descendants', (New-Object Windows.Automation.AndCondition @(
    (New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), 'Windows ile başlat'),
    (New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::IsTogglePatternAvailableProperty), $true))))
$toggle = $switch.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern)
Check 'Baslangic kapali gelir' ($toggle.Current.ToggleState -eq 'Off') $toggle.Current.ToggleState
$toggle.Toggle(); Start-Sleep 2
$key = "HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\$($app.PackageFamilyName)\WordurakStartup"
$state = (Get-ItemProperty $key -ErrorAction SilentlyContinue).State
Check 'Baslangic gorevi acildi' ($toggle.Current.ToggleState -eq 'On' -and $state -eq 2) "anahtar $($toggle.Current.ToggleState), Windows $state"
Check 'Guncelleme satiri yok' ($null -eq (& $byName 'Kendiliğinden güncelle'))
Check 'Ag baglantisi yok' (@(Get-NetTCPConnection -OwningProcess (Mine).Id -ErrorAction SilentlyContinue).Count -eq 0)

Mine | Stop-Process; Start-Sleep 2
Launch; Start-Sleep 8
Check 'Yeniden acilis' (@(Mine).Count -eq 1)
Check 'Hata dosyasi yok' (-not (Test-Path "$data\last-error.txt"))
Mine | Stop-Process; Start-Sleep 2

Remove-AppxPackage $app.PackageFullName; Start-Sleep 3
Check 'Temiz kaldirma' (-not (Test-Path $data) -and (Test-Path "$old\progress.json"))

# Microsoft'un kendi denetimi.
$kit = "${env:ProgramFiles(x86)}\Windows Kits\10\App Certification Kit\appcert.exe"
if (Test-Path $kit) {
    & $kit reset | Out-Null
    & $kit test -appxpackagepath (Resolve-Path $package).Path -reportoutputpath (Join-Path (Resolve-Path $Out) 'wack.xml') | Select-Object -Last 5
    [xml]$report = Get-Content "$Out/wack.xml" -Raw
    $bad = @($report.SelectNodes('//TEST') | Where-Object { $_.RESULT.InnerText -notin 'PASS', 'NOT RUN' -and $_.RESULT -notin 'PASS', 'NOT RUN' })
    $names = ($bad | ForEach-Object { "$($_.NAME)=$($_.RESULT.InnerText)[istege bagli: $($_.OPTIONAL)]" }) -join '; '
    Check 'WACK' ($report.REPORT.OVERALL_RESULT -eq 'PASS') "sonuc $($report.REPORT.OVERALL_RESULT) $names"
} else { Check 'WACK' $false 'arac yok' }
if ($failed) { throw "Kalanlar: $($failed -join ', ')" }
