<p align="center"><img src="Simge/TrayRevive_256.png" width="96" alt="TrayRevive simgesi"></p>

# TrayRevive

Windows'un bildirim alanından (tepsiden) kaybolan simgeleri, mümkünse uygulamayı yeniden başlatmadan geri getirir.

[English](README.md)

Explorer yeniden başladığında ya da çöktüğünde Windows bütün programlara `TaskbarCreated` iletisini yayınlar; programlar bu iletiyle simgelerini tepsiye yeniden ekler. İletiyi kaçıran ya da işlemeyen program, yeniden başlatılana kadar simgesini kaybeder. TrayRevive tepsinin anlık görüntüsünü tutar, kaybolan simgeyi fark eder ve onu iki adımda geri getirmeye çalışır: önce `TaskbarCreated` iletisini doğrudan programın kendi pencerelerine gönderir; bu işe yaramazsa ve siz onaylarsanız programı ilk başlatıldığı komut satırıyla yeniden başlatır.

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/images/main-dark.png">
    <img src="docs/images/main-light.png" alt="TrayRevive ana penceresi ve tepsi simgelerinin listesi">
  </picture>
</p>
<p align="center"><img src="docs/images/snapshot.png" alt="Anlık görüntüde kalacak simgelerin seçilmesi"></p>
<p align="center"><img src="docs/images/tray-menu.png" alt="TrayRevive tepsi menüsü"></p>

## Özellikler

- **Tepsinin anlık görüntüsü.** Her simge için süreç, simge kimliği, exe yolu, tam komut satırı ve Mağaza uygulamalarında paket kimliği. Görüntü kaydedilmeden önce açılan listede kalacak ve çıkarılacak simgeleri tek tek siz işaretlersiniz.
- **İzleme.** Görev çubuğu 30 saniyede bir yoklanır. Görev çubuğu donmaları, Explorer'ın yeniden başlaması ve nedeni (çökme, donma, bir kurulumun Restart Manager oturumu, Winlogon) ve simge eklenmeleri ile kaybolmaları günlüğe yazılır.
- **Yeniden başlatmadan geri getirme.** Explorer yeniden başlayınca simgesi eksik programlara `TaskbarCreated` iletisi doğrudan gönderilir; Explorer'ın yayınının hiç ulaşmadığı, yalnızca ileti alan pencereler de buna dahil.
- **Yeniden başlatma ve başlatma.** Bir programa sağ tıklayıp yeniden başlatabilir ya da başlatabilirsiniz. "Çalışmayanları başlat", anlık görüntüde olup çalışmayan bütün programları tek tek başlatır ve sıradakine geçmeden önce toplam işlemci kullanımının bir eşiğin altına inmesini bekler.
- **Korumalı ve yok sayılan listeleri.** Korumalı programlar hiçbir zaman kapatılmaz ya da başlatılmaz; onlara yalnızca simge iletisi gönderilir. Yok sayılan programlar izlenmez.
- **Yönetici yetkisi.** TrayRevive normal yetkiyle çalışır. Yönetici yetkisi isteyen bir program için, UAC onayından sonra, yalnızca o iş için kendisinin yönetici yetkili bir kopyasını açar.
- **Diğer görev çubukları.** DisplayFusion'ın her ekrana koyduğu görev çubukları ve Windows'un kendi ikincil görev çubukları da donmalara karşı yoklanır; günlükte hangi çubuğun yanıt vermediği ayrı görünür.
- **Mağaza uygulamaları.** MSIX uygulamaları ve onların başlangıç görevi ya da tam güvenli bileşenleri paket kimliğiyle başlatılır.
- **Açık ve koyu tema.** Tepsi simgesinin beş renk takımı var; açık ve koyu görev çubuğu için ayrı takım seçersiniz, simge Windows ayarını izler. Programın teması açık, koyu ya da "Windows'u izle" olarak seçilir: pencereler Windows'un uygulama temasını, tepsi menüsü Windows'un kendi tepsi menüleri gibi görev çubuğunun temasını izler. Windows 10'da da çalışır.
- **İngilizce ve Türkçe.** Dil Windows'u izler ya da Ayarlar > Görünüm'de seçilir. Çeviriler `Diller/` klasöründeki gettext `.po` dosyalarıdır.

## Gereksinimler

- Windows 10 ya da Windows 11, x64
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)

Windows 10'da tepsi, Explorer'ın araç çubuğu denetimlerinden okunur. Windows 11 22H2 ve sonrası tepsiyi XAML ile çizer ve simgeleri listelemek için desteklenen bir yol sunmaz; orada TrayRevive `HKCU\Control Panel\NotifyIconSettings` kayıt anahtarını `Shell_NotifyIconGetRect` ile birleştirir. Bu Windows 11 okuyucusu deneyseldir ve henüz doğrulanmadı.

## Kurulum

1. [Releases](../../releases) sayfasından `TrayRevive-vX.Y.Z-win-x64.zip` dosyasını indirin. Her zip'in yanında bir `.sha256` dosyası var; `Get-FileHash TrayRevive-vX.Y.Z-win-x64.zip` çıktısıyla karşılaştırın.
2. Zip'i bir klasöre açın. TrayRevive, bir program yönetici yetkisi istediğinde kendi exe'sini yönetici yetkisiyle açtığı için, yalnızca yöneticilerin yazabildiği bir klasör daha güvenli bir yerdir.
3. `TrayRevive.exe`'yi çalıştırın. Windows ile birlikte başlaması için tepsi menüsünde "Windows ile başlat" seçeneğini işaretleyin.

### Tepsi Koruyucu'dan geçiş

TrayRevive 0.5.0 sürümünden önce Tepsi Koruyucu adını taşıyordu. İlk açılışta TrayRevive ayarları, anlık görüntüyü ve günlüğü `%LOCALAPPDATA%\TepsiKoruyucu` klasöründen `%LOCALAPPDATA%\TrayRevive` klasörüne kopyalar ve açılış kaydını yeni ada taşır. Eski klasör, içine bir not yazılarak yerinde bırakılır. Tepsi Koruyucu hâlâ çalışıyorsa TrayRevive önce onu kapatmanızı ister.

## Veriler

Her şey `%LOCALAPPDATA%\TrayRevive` klasöründe tutulur, exe'nin yanına hiçbir şey yazılmaz:

| Dosya | İçerik |
|---|---|
| `anlik_goruntu.json` | son anlık görüntü |
| `ayarlar.json` | korumalı, yok sayılan ve yönetici yetkisiyle başlatılan programlar, süreler |
| `gunluk.txt` | olay günlüğü; 5 MB'ı geçince `gunluk.1.txt` olur |
| `tani_*.txt` | tepsi menüsünden oluşturulan tanı dosyaları |

## Derleme

[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) ile:

```
dotnet build -c Release
```

ya da `DERLE.bat` dosyasına çift tıklayın. Çıktı: `bin\Release\net10.0-windows\TrayRevive.exe`. NuGet paketi kullanılmaz. `v` ile başlayan her etiket GitHub Actions'ta derlenir ve Releases sayfasında yayımlanır.

TrayRevive'ın tepsiyi nasıl okuduğu, Explorer'ın yeniden başladığını nasıl anladığı ve programları nasıl başlattığı [docs/TEKNIK.md](docs/TEKNIK.md) belgesinde ayrıntılı anlatılıyor.

## Çeviriler

Koddaki metinler İngilizcedir. Diğer her dil `Diller/` klasöründe bir gettext dosyasıdır (`Diller/tr.po` gibi) ve exe'nin içine gömülür. Yeni bir dil eklemek için:

1. `python Diller/sablon_uret.py` ile `Diller/TrayRevive.pot` şablonunu güncelleyin.
2. Şablondan `Diller/<kod>.po` dosyasını (örnek: `de.po`) bir `.po` düzenleyicisiyle, örneğin [Poedit](https://poedit.net/) ile oluşturup çevirin.
3. Derleyin. Dil, Ayarlar > Görünüm'de kendi adıyla görünür.

`sablon_uret.py` her `.po` dosyasında henüz çevrilmemiş metinleri de listeler. Çevrilmemiş metinler İngilizce görünür.

## Lisans

[MIT](LICENSE), Copyright (c) 2026 Gürsu Bilişim
