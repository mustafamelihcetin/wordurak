<p align="center"><img src="docs/kapak-tr.png" alt="Wordurak: Windows ekranının köşesinde duran İngilizce kelime öğrenme programı" width="100%"></p>

<p align="center"><a href="https://github.com/mustafamelihcetin/wordurak/actions/workflows/test.yml"><img src="https://github.com/mustafamelihcetin/wordurak/actions/workflows/test.yml/badge.svg" alt="Test durumu"></a></p>

<p align="center"><b>Türkçe</b> · <a href="README.en.md">English</a></p>

# Wordurak: Windows için ücretsiz İngilizce kelime öğrenme programı

Wordurak, bilgisayarda çalışırken İngilizce kelime öğrenmek isteyenler için küçük, ücretsiz ve açık kaynak bir Windows programıdır. Ekranın köşesinde tek bir kelime durur. Merak edince üstüne gelirsin, kısa bir soru açılır, yanıtlarsın. Hiç bakmazsan hiçbir şey olmaz.

Adı *word* ile *durak*tan gelir: kelimenin durağı.

<p align="center"><img src="docs/tanitim-tr.gif" alt="Köşedeki kelimenin üstüne gelince soru açılıyor, yanlış yanıtın nedeni gösteriliyor ve doğrusu öğretiliyor" width="880"></p>

- **Darlamaz.** Bildirim, seri, puan, "bugün çalışmadın" yok. Oyunda ve filmde gizlenir.
- **Kendini kandırtmaz.** "Bildim" düğmesi yok; yanıtı program denetler.
- **Yanlışı öğretir.** Hangi harfte ya da biçimde yanıldığını gösterir, sonra doğrusunu ve Türkçe konuşanların sık düştüğü hatayı anlatır.
- **Senin bilgisayarında kalır.** Hesap istemez, veri toplamaz, reklam göstermez.

## Seni rahatsız etmez

- Bildirim, kendiliğinden ses, animasyon, seri, puan ya da "bugün çalışmadın" yok.
- Kelime en erken 10 dakikada bir ve yalnız sen kısa bir ara verdiğinde değişir. Yazarken değişmez.
- Yazdığın yerden odağı almaz. Tek istisna, karttaki yazı kutusuna ya da harflere kendin tıklamandır; kart kapanınca kaldığın yere dönersin.
- Oyun, film ya da sunum tam ekrandayken gizlenir; bitince geri gelir.
- Günde en çok 3 yeni kelime gelir (1, 2, 3 ya da 5 seçebilirsin). O gün daha fazlasını istersen "Bir kelime daha" diyebilirsin, en çok 5 kez. Yanıtlaman gereken 5 kelime varsa yenisi kendiliğinden gelmez. Birkaç gün ara verirsen birikenler günlere yayılır.

## Bir kelimeyi nasıl öğretir

<p align="center"><img src="docs/adimlar-tr.png" alt="Altı adım: anlamı tahmin et, harflerinden kur, yaz, cümlede doğru biçimini bul, eşiyle kullan, haftalar sonra hatırla" width="880"></p>

"Bildim" düğmesi yoktur: yanıtı program denetler. Her kelime yedi kez, gittikçe açılan aralarla karşına çıkar:

| | Ne zaman | Ne yaparsın |
|---|---|---|
| 1 | ilk gün | cümlede görür, anlamını üç seçenekten tahmin edersin |
| 2 | aynı gün; "Devam" demezsen en az 1 saat sonra | karışık harflerden kelimeyi kurarsın; tıklayarak ya da klavyeyle |
| 3 | 1 gün sonra | Türkçesinden yazarsın |
| 4 | 3 gün sonra | cümledeki boşluğa doğru biçimiyle yazarsın |
| 5 | 7 gün sonra | kelimeyi yanında gelenle birlikte yazarsın (**apply for**); yoksa başka bir cümledeki boşluğa |
| 6 | 14 gün sonra | Türkçesinden yazarsın; doğruysa "Öğrendim" listesine geçer |
| 7 | 90 gün sonra | son bir kez yoklanır |

Yanıtladıktan sonra "Yeter" dersen ya da imleci çekersen kart kapanır. "Devam" dersen sıradaki soru gelir; ilk gün üç yeni kelimeyi tanıyıp harflerinden kurabilirsin. Sorulacak bir şey kalmayınca köşede yalnız küçük bir nokta durur. 3. adımdan sonraki günler "Devam" ile öne çekilemez.

Anlamı tutan başka bir kelime yazarsan (suppose yerine guess) hakkın yanmaz; aradığı kelimenin kaç harfli olduğunu söyler, yeniden denersin.

Aradığından başka harfle başlayan bir yanıtta da hakkın bir kez yanmaz. Kelime doğru, biçimi yanlışsa (discussed yerine discuss) nedenini söyler.

Yanlış yazarsan nerede yanıldığını gösterir ve bir kez daha denersin. Yine olmazsa doğrusunu cümlesi ve kısa bir notla görürsün; kelime ertesi gün yeniden gelir. İlk adımdaki tahmin yalnız tanıtımdır; ondan sonra hiçbir kelime yanlış yanıtla ilerlemez.

Yazarak hatırlamanın, yanlıştan sonra doğruyu görmenin ve tekrarı günlere yaymanın işe yaradığını gösteren araştırmalar var. Bu yedi adımın sırası ve gün sayıları ise bizim seçimimiz; programın kendisi bir öğrenme deneyiyle sınanmadı.

Şimdilik 478 kelime var, yenileri ekleniyor. Güçlüklerine göre Kolay, Orta ve İleri olarak ayrılırlar; bunlar resmî dil düzeyi değildir. Program temel İngilizcesi olanlar içindir, sıfırdan başlatmaz. Nereden başlayacağını kendin seçer ya da 20 soruluk kısa testle bulursun.

## Kurulum

**[Wordurak'ı indir](https://github.com/mustafamelihcetin/wordurak/releases/latest/download/Wordurak-win-Setup.exe)** (yaklaşık 76 MB)

1. İndirdiğin dosyayı çalıştır. Soru sormaz, yönetici izni istemez; birkaç saniyede kurulur ve açılır.
2. Simge saatin yanındadır. Tıklayınca ayarlar açılır; "Soruyu aç", "Bugün gizle" ve "Çıkış" sağ tık menüsündedir. Simgeyi bulamazsan Başlat menüsünden Wordurak'ı yeniden aç; ayarlar öne gelir.

Temel İngilizcesi olanlar içindir; sıfırdan başlatmaz. İlk açılışta seviyeni sorar. "Windows ile başlat" açık gelir; istemezsen o ekranda ya da sonra Ayarlar'dan kapatırsın.

Kurmadan denemek istersen [Sürümler](https://github.com/mustafamelihcetin/wordurak/releases) sayfasındaki `Wordurak-win-Portable.zip` dosyasını bir klasöre açıp içindeki `Wordurak.exe` dosyasını çalıştır. Bu kopya da kendini günceller; kaldırmak için "Windows ile başlat"ı kapatıp klasörü silmen yeter.

**Klavyeyle:** Sağ tık menüsündeki "Soruyu aç" kartı klavye odağıyla açar. Tab ile gezer, Enter ya da Boşluk ile seçersin. Esc kartı kapatır ve seni çalıştığın pencereye döndürür.

64 bit Windows 10 ya da 11 gerekir. Sesli okunuş için Windows'ta ABD İngilizcesi sesi kurulu olmalıdır; yoksa ses düğmesi görünmez, Ayarlar'da nereden yükleneceğini gösteren bir satır çıkar.

<p align="center"><img src="docs/ayarlar.png" alt="Ayarlar penceresi: seviye, günde yeni kelime, köşe, görünüm; koyu ve açık" width="880"></p>

### Windows uyarı gösterecek

Program ücretli bir kod imzalama sertifikasıyla imzalanmadı. Bu yüzden:

- **SmartScreen** ilk açılışta "Windows kişisel bilgisayarınızı korudu" diyebilir. Dosyayı bu sayfadan indirdiysen "Ek bilgi", sonra "Yine de çalıştır" ile açabilirsin.
- **Akıllı Uygulama Denetimi** açıksa Windows programı tamamen engelleyebilir ve tek bir programa izin verme seçeneği sunmaz. Wordurak için bu korumayı kapatmanı önermiyoruz.

Dosyanın bu depodaki koddan derlendiğini [GitHub CLI](https://cli.github.com) ile denetleyebilirsin: `gh attestation verify Wordurak-win-Setup.exe --repo mustafamelihcetin/wordurak`.

### Güncelleme

Wordurak kendini günceller. Açılınca ve günde bir kez GitHub'da yeni sürüm var mı diye bakar, varsa arka planda indirir. Sen bilgisayar başında değilken ya da program yeniden açılırken kurar; bildirim göstermez. İlerlemen ayrı klasörde olduğu için yerinde durur.

İnen dosya, sürümle birlikte yayımlanan SHA-256 özetiyle denetlenir. Program imzasız olduğu için güvence GitHub'daki bu deponun kendisidir.

Ayarlar'daki "Kendiliğinden güncelle" anahtarıyla kapatabilir, "Denetle" ile istediğin an bakabilirsin.

### İlerlemeyi başka bilgisayara taşıma

İki bilgisayarda da menüden "Çıkış" de. Eski bilgisayardaki `%AppData%\Wordurak\progress.json` dosyasını yenisinde aynı klasöre koy; orada varsa üstüne yaz. Sonra programı aç.

### Sorun olursa

Program beklenmedik biçimde kapanırsa bir sonraki açılışta Ayarlar'da tek satır görünür. "Bildir", hata dosyasını klasöründe gösterir ve [hata bildirme sayfasını](https://github.com/mustafamelihcetin/wordurak/issues) tarayıcında açar. Hiçbir şey kendiliğinden gönderilmez: dosyayı okuyup ekleyip eklememeye sen karar verirsin.

Dosya `%AppData%\Wordurak\last-error.txt` konumundadır; satırı kapatınca adı `last-error.seen.txt` olur. İçinde hatanın ayrıntısı, program ve Windows sürümü vardır; kullanıcı klasörünün adı yazılmaz.

## Gizlilik

Wordurak hesap istemez, başka programlarda yazdıklarını okumaz, senin hakkında hiçbir bilgi göndermez.

İnternete tek bir iş için bağlanır: yeni sürüm var mı diye GitHub'a bakmak ve varsa indirmek. Kelimelerin, ilerlemen ya da ayarların bu istekte yer almaz; GitHub, açtığın her sayfa gibi IP adresini görür. Ayarlar'dan kapatırsan yalnız sen "Denetle" dediğinde bağlanır.

Ne zaman susacağını bilmek için Windows'tan şunlara bakar: son tuş ya da fare hareketinden beri kaç saniye geçtiği, imlecin yeri, ekranların boyutu, öndeki pencerenin ve köşede duran küçük pencerelerin yeri, boyutu ve program adı, bir de açık ya da koyu tema seçimi. Bunları kaydetmez, hiçbir yere göndermez. Bir bağlantıya tıklarsan sayfayı program değil tarayıcın açar.

İlerlemen yalnız kendi bilgisayarında, `%AppData%\Wordurak` klasöründedir. Ayrıntısı: [gizlilik politikası](docs/gizlilik.md).

## Kaldırma

Windows Ayarlar > Uygulamalar > Wordurak > Kaldır. "Windows ile başlat" kaydı da silinir. Yeniden kurarsan kaldığın yerden sürebilmen için ilerlemen durur; onu da silmek istersen `%AppData%\Wordurak` klasörünü sil.

## Geliştirme

.NET 10 SDK ve Windows yeterli.

```
dotnet test
dotnet run --project src/Wordurak
```

Kurulum dosyasını `packaging/pack.ps1 -Version 0.1.0` üretir ([Velopack](https://velopack.io)).

- `src/Wordurak/Core`: bütün kurallar. Pencere ve Windows çağrısı içermez, saatle birlikte sınanır.
- `src/Wordurak/Win32`: masaüstünün durumunu okur, karar vermez.
- `src/Wordurak/Ui`: şerit, kart, ayarlar penceresi ve tepsi menüsü.

Gerçek ilerlemene dokunmadan denemek için `WORDURAK_DATA_DIR` ortam değişkenine başka bir klasör ver. Görünümleri PNG olarak görmek için testleri `WORDURAK_RENDER_DIR` ile var olan bir klasör vererek çalıştır.

## Lisans

Kod [MIT](LICENSE), kelime verisi [CC BY-SA 4.0](data/LICENSE.md) lisanslıdır.
