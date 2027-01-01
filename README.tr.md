# Battery Me

[English](README.md) · **Türkçe**

Kablosuz kulaklık, mouse, klavye ve oyun kollarının pilini saatin yanında gösteren küçük bir Windows
uygulaması. Düz C# / WinForms ile tek bir exe: Electron yok, kurulum yok, ek bir şey gerekmiyor.
İnternetten aldığı tek şey, güncelleme önermek için bu sayfadaki son sürüm.

**[BatteryMe.exe dosyasını indir](https://github.com/Defineci/battery-me/releases/latest)**

![Pano](docs/dashboard-tr.png)

| Cihaz sayfası | Küçük panel |
|---|---|
| ![Geçmiş grafiği](docs/history-tr.png) | ![Küçük panel](docs/panel-tr.png) |

<sub>Görüntülerdeki veriler örnektir.</sub>

## Özellikler

- Saatin yanında en düşük yüzdeyi ya da her cihaza bir çubuk gösteren simge; tıklayınca küçük panel.
- Sıradaki şarj edilecek cihazı gösteren şerit, her cihaza bir kart, 24 saatlik ve 7 günlük geçmiş
  grafiği, tüketim hızı ve tahmini kalan süre olan pano. Renk doluluğa göre: yeşil, turuncu, kırmızı.
- Günde bir kez yeni sürüm olup olmadığına bakar ve tek tıkla kendini günceller: kurulacak bir şey yok,
  indirilen dosya exe'nin yerine geçmeden önce SHA-256 ile doğrulanır. Denetim kapatılabilir.
- Düşük pil bildirimi, her cihaza ayrı uyarı sınırı.
- Henüz desteklenmeyen cihazlar için ekleme sihirbazı.
- Türkçe ve İngilizce (Windows diline göre, diğer dillerde İngilizce), açık ve koyu tema.

## Desteklenen cihazlar

| Aile | Bağlantı | Gerçek donanımda denendi mi |
|---|---|---|
| MCHOSE X9 kulaklık | USB dongle | Evet, 2.5 sürümünde (aynı sorgu) |
| Delux M800 Pro mouse | USB alıcı | Evet, 2.5 sürümünde (aynı sorgu) |
| Windows'a pil bilgisi veren cihazlar | Bluetooth | 2.5 sürümünde kullanılıyordu |
| PlayStation DualSense, DualSense Edge, DualShock 4 | USB; açılırsa Bluetooth | **Hayır** |
| Xbox kolları (4 kaba kademe) | kablosuz | **Hayır** |
| Logitech HID++ 2.0 mouse ve klavyeler | Bolt, Unifying, Lightspeed, doğrudan | **Hayır** |
| Razer kablosuz mouse ve klavyeler | alıcı, kablo | **Hayır** |
| Pilini kendiliğinden bildiren diğer cihazlar | USB / alıcı | sihirbazla |

**Her cihaz okunamaz.** Windows, USB alıcılı cihazların çoğunun pil bilgisini vermez; her ailenin kendi
protokolü gerekir. Tabloda "Hayır" yazanlar belgelenmiş protokole göre yazıldı ve mantığı taklit cihazlarla
test edildi, ama henüz kimse o donanımda çalıştırmadı. Geri bildirim memnuniyetle karşılanır.

Sihirbaz sadece dinler, bu yüzden yalnızca sorulunca cevap veren cihazları ekleyemez.

## Kurulum

1. [Releases](https://github.com/Defineci/battery-me/releases/latest) sayfasından `BatteryMe.exe`
   dosyasını indir.
2. Eski Pil Göstergesi çalışıyorsa saatin yanındaki simgesinden Çıkış de.
3. Exe'yi kalıcı bir klasöre koy ve çalıştır. Sonra ayarlardan "Windows ile başlat"ı aç.

Exe dijital imzalı olmadığı için Windows SmartScreen ilk açılışta uyarabilir:
**Ek bilgi → Yine de çalıştır**.

Windows 10 veya 11 yeterli (.NET Framework 4 zaten yüklü).

Kendin derlemek istersen depoyu indirip `derle.bat` dosyasına çift tıkla: Windows'un kendi C#
derleyicisini kullanır.

## Kullanım

**Tepsi simgesi.** Saatin yanında durur ve en düşük pili gösterir. Görünmüyorsa `^` okunu açıp simgeyi görev
çubuğuna sürükle.

| İşlem | Sonuç |
|---|---|
| Sol tık | Cihazlarının olduğu hızlı panel |
| Çift tık | Pano |
| Sağ tık | Menü: **Panoyu aç**, **Şimdi yenile**, tepsi simgesi görünümü (en düşük yüzde ya da cihaz başına çubuk), **Cihazlar**, **Cihaz ekle**, **Windows ile başlat**, **Ayarlar**, **Çıkış** |

**Cihaz sayfası.** Bir cihaza tıklayınca 24 saatlik ya da 7 günlük geçmişi, kalan süreyi, saatlik tüketimi, son
şarjı ve son okumayı görürsün. Burada adını değiştirebilir, uyarı yüzdesini ayarlayabilir, cihazı gizleyebilir ya
da unutturabilirsin (geçmişi de silinir).

**Ayarlar.** Windows ile başlatma, düşük pil bildirimi ve varsayılan uyarı yüzdesi, okuma sıklığı, tepsi simgesi
görünümü, dil, tema, hangi cihaz ailelerinin okunacağı, güncelleme denetimi ve hata bildirimi için okuma kaydı ile
tanı bilgisini kopyalama.

**Desteklenmeyen bir cihazı ekleme**

1. **Cihaz ekle**'yi seç, cihazı ve türünü işaretle, biliyorsan şu anki pil yüzdesini yaz ve başlat.
2. Uygulama dinlerken cihazı kapatıp aç.
3. Gerçek pil seviyesine uyan değeri seçip kaydet.

Hiçbir şey bulunmazsa raporu kopyalayıp bir issue'ya ekle.

## Neyi kaydeder, neyi gönderir

- `%APPDATA%\BatteryMe\` içinde dosyalar: ayarlar, geçmiş (son 8 gün), tanınan cihazlar, okuma kaydı.
- Pili okumak için X9, Delux, Logitech ve Razer cihazlarına kısa sorgu paketleri gönderir. Her aile
  ayarlardan kapatılabilir.
- Bluetooth seviyeleri, Windows cihaz özelliklerini okuyan bir PowerShell sorgusundan gelir.
- Günde bir kez github.com'a son sürümün hangisi olduğunu sorar; yalnızca Güncelle'ye basınca indirir.
  Sana ya da cihazlarına ait hiçbir bilgi gönderilmez; ayarlardaki güncelleme denetimi kapatılabilir.

## Testler

Windows'ta `tests\run-tests.bat`, Mono ile `tests/run-tests.sh`. `tests\screens.bat` bütün pencereleri
örnek veriyle `build\screens` klasörüne çizer.

## Teşekkür ve lisans

MIT. [Battery Hub](https://github.com/battery-hub/battery-hub) örnek alındı ve kısmen ondan uyarlandı;
ayrıntı [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) dosyasında. Bu uygulamadakinden çok daha fazla
cihaz istiyorsan Battery Hub'ı kullan.
