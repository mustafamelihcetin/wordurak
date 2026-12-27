# Wordurak

Windows ekranının köşesinde sessizce duran, bakınca İngilizce kelime öğreten küçük program. Ücretsiz, açık kaynak, reklamsız.

Şeritte tek kelime durur. Merak edince imleci üstüne getirirsin, küçük bir soru açılır; yanıtlarsın, doğrusunu görürsün, kapanır. Hiç bakmazsan hiçbir şey olmaz.

## Seni rahatsız etmez

- Bildirim, kendiliğinden ses, animasyon, seri, puan ya da "bugün çalışmadın" yok.
- Kelime en erken 10 dakikada bir ve yalnız sen kısa bir ara verdiğinde değişir. Yazarken değişmez.
- Yazdığın yerden odağı almaz. Tek istisna, yanıt yazmak için karttaki kutuya kendin tıklamandır; kart kapanınca kaldığın yere dönersin.
- Oyun, film ya da sunum tam ekrandayken gizlenir; bitince geri gelir.
- Günde en çok 3 yeni kelime gelir (1, 2, 3 ya da 5 seçebilirsin). Yanıtlaman gereken 5 kelime varsa yenisi gelmez. Birkaç gün ara verirsen birikenler günlere yayılır.

## Nasıl çalışır

"Bildim" düğmesi yoktur: yanıtı program denetler. Her kelime yedi kez, gittikçe açılan aralarla karşına çıkar:

| | Ne zaman | Ne yaparsın |
|---|---|---|
| 1 | ilk gün | cümlede görür, anlamını üç seçenekten tahmin edersin |
| 2 | aynı gün; "Devam" demezsen en az 1 saat sonra | karışık harflerden kelimeyi kurarsın |
| 3 | 1 gün sonra | Türkçesinden yazarsın |
| 4 | 3 gün sonra | cümledeki boşluğa doğru biçimiyle yazarsın |
| 5 | 7 gün sonra | yanında gelen kelimeyi yazarsın (apply **for**); yoksa yine boşluk |
| 6 | 14 gün sonra | Türkçesinden yazarsın; doğruysa "Öğrendim" listesine geçer |
| 7 | 30 gün sonra | son bir kez yoklanır |

Yanıtladıktan sonra "Yeter" dersen ya da imleci çekersen kart kapanır. "Devam" dersen sıradaki soru gelir; ilk gün üç yeni kelimeyi tanıyıp harflerinden kurabilirsin. Sorulacak bir şey kalmayınca köşede yalnız küçük bir nokta durur. 3. adımdan sonraki günler "Devam" ile öne çekilemez.

Anlamı tutan başka bir kelime yazarsan (suppose yerine guess) hakkın yanmaz; aradığı kelimenin kaç harfli olduğunu söyler, yeniden denersin.

Yanlış yazarsan nerede yanıldığını gösterir ve bir kez daha denersin. Yine olmazsa doğrusunu cümlesi ve kısa bir notla görürsün; kelime ertesi gün yeniden gelir. İlk adımdaki tahmin yalnız tanıtımdır; ondan sonra hiçbir kelime yanlış yanıtla ilerlemez.

Yazarak hatırlamanın, yanlıştan sonra doğruyu görmenin ve tekrarı günlere yaymanın işe yaradığını gösteren araştırmalar var. Bu yedi adımın sırası ve gün sayıları ise bizim seçimimiz; programın kendisi bir öğrenme deneyiyle sınanmadı.

Şimdilik 300 kelime var; sıklık sırasına göre Kolay, Orta ve İleri olarak üçe ayrılır. Bunlar resmî dil düzeyi değildir. Nereden başlayacağını kendin seçer ya da 20 soruluk kısa testle bulursun.

## Kurulum

1. Sürümler (Releases) sayfasından `Wordurak-win-x64.zip` dosyasını indir ve aç.
2. `Wordurak.exe` dosyasını kalıcı bir klasöre koy ve çalıştır. Kurulum yoktur, yönetici izni istemez.
3. Simge saatin yanındadır. Tıklayınca ayarlar açılır: seviye, günde yeni kelime, şeridin köşesi, görünüm ve Windows ile başlatma. "Bugün gizle" ve "Çıkış" sağ tık menüsündedir.

64 bit Windows 10 ya da 11 gerekir. Sesli okunuş için Windows'ta ABD İngilizcesi sesi kurulu olmalıdır; yoksa ses düğmesi görünmez.

### Windows uyarı gösterecek

Program ücretli bir kod imzalama sertifikasıyla imzalanmadı. Bu yüzden:

- **SmartScreen** ilk açılışta "Windows kişisel bilgisayarınızı korudu" diyebilir. Dosyayı bu sayfadan indirdiysen "Ek bilgi", sonra "Yine de çalıştır" ile açabilirsin.
- **Akıllı Uygulama Denetimi** açıksa Windows programı tamamen engelleyebilir ve tek bir programa izin verme seçeneği sunmaz. Wordurak için bu korumayı kapatmanı önermiyoruz.

İndirdiğin dosyanın bozulmadığını görmek için PowerShell'de `Get-FileHash Wordurak-win-x64.zip` yazıp sonucu sürümdeki `.sha256` dosyasıyla karşılaştırabilirsin.

## Gizlilik

Wordurak internete bağlanmaz, hesap istemez, başka programlarda yazdıklarını okumaz. Windows'tan yalnız şunları öğrenir: son tuş ya da fare hareketinden beri kaç saniye geçtiği, imlecin yeri, öndeki pencerenin tam ekran olup olmadığı ve köşede başka bir küçük pencere durup durmadığı.

İlerlemen yalnız kendi bilgisayarında, `%AppData%\Wordurak` klasöründedir.

## Kaldırma

Ayarlarda "Windows ile başlat" açıksa kapat, sonra menüden "Çıkış" de. `Wordurak.exe` dosyasını, `%AppData%\Wordurak` ve `%TEMP%\.net\Wordurak` klasörlerini sil.

## Geliştirme

.NET 10 SDK ve Windows yeterli.

```
dotnet test
dotnet publish src/Wordurak -c Release -o artifacts/publish
```

- `src/Wordurak/Core`: bütün kurallar. Pencere ve Windows çağrısı içermez, saatle birlikte sınanır.
- `src/Wordurak/Win32`: masaüstünün durumunu okur, karar vermez.
- `src/Wordurak/Ui`: şerit, kart, ayarlar penceresi ve tepsi menüsü.

Gerçek ilerlemene dokunmadan denemek için `WORDURAK_DATA_DIR` ortam değişkenine başka bir klasör ver. Görünümleri PNG olarak görmek için testleri `WORDURAK_RENDER_DIR` ile var olan bir klasör vererek çalıştır.

## Lisans

Kod [MIT](LICENSE), kelime verisi [CC BY-SA 4.0](data/LICENSE.md) lisanslıdır.

---

## English

Wordurak is a small, free Windows program that keeps one English word in the corner of your screen for Turkish speakers. Hover over it to answer a short question; the program checks the answer, shows the correct one and brings the word back at growing intervals. It never sends notifications, takes focus only when you click its answer box, hides during full-screen games and films, and makes no network connections. The interface is in Turkish.

The executable is not code-signed: SmartScreen may warn on first launch, and Smart App Control, if enabled, may block it.

Code is MIT licensed. Word data is CC BY-SA 4.0 and based on the New General Service List 1.2.
