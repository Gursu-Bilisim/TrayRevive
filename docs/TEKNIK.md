# TrayRevive teknik belgesi

Bu belge programın nasıl çalıştığını ayrıntılı anlatır. Kullanım ve kurulum için depo kökündeki
[README.tr.md](../README.tr.md) dosyasına bakın. Program 0.5.0'dan önce "Tepsi Koruyucu" adını
taşıyordu; geçiş "Eski addan geçiş" bölümünde.

Tepsi simgelerinin anlık görüntüsünü alır. Explorer yeniden başladığında ya da bir simge
kaybolduğunda bu görüntüyle karşılaştırır ve eksik simgeleri önce uygulamayı kapatmadan,
gerekirse onay alarak yeniden başlatıp geri getirmeye çalışır.

## Çalışma biçimi

Program tepside sürekli açık kalır. Pencereyi kapatmak programı kapatmaz; çıkış tepsi
menüsündedir. Normal yetkiyle çalışır (manifest `asInvoker`), çünkü yeniden başlattığı
uygulamalar programın yetkisini devralır. Yönetici yetkisi gereken işler için kendisinin
yönetici yetkili bir kopyasını açar (bkz. "Yönetici yetkisi gereken uygulamalar").

1. **Anlık görüntü.** İlk çalıştırmada görüntü yoksa, bilgisayar açıldıktan 180 saniye sonra
   kendiliğinden alınır. Sonrasında tepsi menüsünden ya da pencereden elle alınır. Her simge
   için süreç adı, simge kimliği, simge penceresi, exe yolu, tam komut satırı ve (Mağaza
   uygulamalarında) paket bilgisi saklanır.
   - Elle alınınca kaydetmeden önce bir ara ekran açılır. Şu an tepside olanlar ve önceki
     görüntüde olup şu an tepside olmayanlar (çalışıyor ya da çalışmıyor diye) iki grupta
     listelenir; hepsi işaretli gelir. İşaretli olanlar kaydedilir, işareti kaldırılanlar
     görüntüden çıkar. "Tümünü işaretle", "Hiçbirini işaretleme" ve "Tepside olmayanları
     kaldır" düğmeleri var. Çıkarılanlar günlüğe yazılır. İptal edilirse görüntü değişmez.
     Sütun başlığına tıklamak listeyi o sütuna göre A'dan Z'ye, aynı başlığa yeniden tıklamak
     Z'den A'ya sıralar (Türkçe alfabe, büyük-küçük harf ayrımı yok); satırlar gruplarında kalır.
   - Yok sayılan uygulamalar ara ekranda gösterilmez; önceki görüntüdeki kayıtları korunur.
2. **İzleme.** Görev çubuğu 30 saniyede bir yoklanır. 5 saniyede yanıt vermezse donma
   başlangıcı ve bitişi günlüğe yazılır, donma sürerken yoklama 5 saniyeye iner. Simge
   eklenmeleri ve kaybolmaları günlüğe yazılır.
   - **Diğer ekranlardaki görev çubukları:** DisplayFusion'ın her ekrana koyduğu görev çubukları
     ve Windows'un kendi ikincil görev çubukları (`Shell_SecondaryTrayWnd`) da aynı turda
     yoklanır; donmaları "DONMA BAŞLADI: DisplayFusion görev çubuğu (DISPLAY2 1920x1080)" gibi
     ayrı satırlarla yazılır. Bunlardaki tepsi simgeleri Explorer'ın tepsisinin kopyasıdır;
     simgeler her zaman ana görev çubuğundan okunur.
   - DisplayFusion süreci adının başından tanınır: DisplayFusion 12'de görev çubukları
     `DisplayFusion.ui.exe` sürecinde, eski sürümlerde `DisplayFusion.exe`. Aynı oturumda adı
     "DisplayFusion" ile başlayan bütün süreçler taranır (`DisplayFusionService` oturum 0'da
     olduğu için girmez, `HookApp` süreçlerinin görev çubuğu biçiminde penceresi yoktur).
   - DisplayFusion çubukları sınıf adıyla değil konumla bulunur: DisplayFusion sürecinin bir
     ekranın kenarına yapışık, o ekran boyunca uzanan ve ekranın dörtte birinden ince görünür
     pencereleri. Bulunan her çubuk sınıf adıyla birlikte günlüğe bir kez yazılır. Arama sonucu
     değişince "Ek görev çubukları: ..." satırı yazılır; DisplayFusion çalıştığı hâlde çubuk
     bulunamazsa incelenen pencerelerin sınıf adı ve konumu ile ekranların konumu da yazılır.
     Tanı dosyasında ekranlar, Windows görev çubukları ve DisplayFusion'ın bütün görünür
     pencereleri ölçüte uyup uymadıklarıyla birlikte listelenir.
   - Yük: pencereler 5 dakikada bir, bir pencere kapanınca ya da Explorer yeniden başlayınca
     aranır. Her turda aynı iş parçacığındaki çubuklardan yalnızca biri yoklanır; ana görev
     çubuğuyla aynı iş parçacığında olanlar ayrıca yoklanmaz.
   - Ayarlar > Süreler'deki onay kutusuyla kapatılabilir (`EkGorevCubuklariniIzle`).
3. **Explorer yeniden başlayınca.** Programın gizli penceresi TaskbarCreated iletisini alır;
   ayrıca görev çubuğu sürecinin değişmesi de yakalanır. Program en az 20 saniye ve simge
   sayısı iki okuma arasında değişmeyene kadar bekler (en fazla 120 saniye). Sonra:
   - Uygulama olay günlüğünden nedeni çıkarır: Explorer çökmesi (Application Error 1000),
     donma (Application Hang 1002), kurulum kaynaklı Restart Manager oturumu, Winlogon kaydı.
   - Çalıştığı hâlde simgesi eksik uygulamalara TaskbarCreated iletisini doğrudan gönderir.
     Explorer bu iletiyi yalnızca üst düzey pencerelere yayınlar; program ise görüntüdeki simge
     penceresine (yalnızca ileti alan bir pencere de olabilir) ve sürecin tüm pencerelerine
     gönderir. Uygulama kapatılmadığı için korumalı uygulamalara da uygulanır.
   - 10 saniye sonra yeniden okur; hâlâ eksik olanları balon bildirimiyle haber verir.
4. **Pencere.** Karşılaştırma listesi: çalıştığı hâlde simgesi olmayanlar (pembe),
   çalışmayanlar (gri), görüntüde olmayan yeni simgeler (sarı), tepside olanlar.
   - **Görev çubuğu** ve **Ekran** sütunları: tepsideki simgenin okunduğu yer (Windows görev
     çubuğunun görünür alanı ya da gizli simgeler) ve ekranlar, kısa adla: önce simgenin asıl
     yeri olan ana görev çubuğunun ekranı, sonra DisplayFusion çubuğu bulunan ekranlar, örneğin
     "DISPLAY2 (birincil), DISPLAY1". DisplayFusion çubuğu bulunduysa Görev çubuğu sütununun
     sonuna "+ DisplayFusion" eklenir. Simgeler her zaman Windows'un ana görev çubuğundan
     okunur; DisplayFusion çubuklarındaki kopyalar okunamaz, çünkü onları DisplayFusion kendisi
     çizer. DisplayFusion'da tepsi alanı çubuk başına kapatılabilir; bu ayar okunmaz.
     Çözünürlükler yalnızca bilgi satırında yazar.
   - Donma tespiti simgelere bağlı değildir: bir çubuk donunca onu çizen iş parçacığı yanıt
     vermez, program da çubuğun penceresine `WM_NULL` gönderip 5 saniye bekler.
   - Listenin üstündeki bilgi satırında bulunan görev çubukları ekranlarıyla birlikte yazar:
     "Görev çubukları: Windows ana DISPLAY1 900x1600 (birincil); DisplayFusion: DISPLAY2 ...".
   - **Üst menü:** Dosya (anlık görüntü, günlük, veri klasörü), İşlemler (Yenile F5, simge
     iletisi, yeniden başlat, başlat, çalışmayanları başlat), Ayarlar. Altındaki düğmeler:
     Yenile, Anlık görüntü al, Simge iletisi gönder, Çalışmayanları başlat.
   - **Çalışmayanları başlat:** anlık görüntüde olup çalışmayan bütün uygulamaları (korumalılar
     hariç) onay aldıktan sonra sırayla başlatır, hepsini bir anda değil. Her uygulamadan önce
     toplam işlemci kullanımı (GetSystemTimes, saniyede bir) üst üste 3 saniye eşiğin altında
     kalana kadar beklenir. İki başlatma arasında en az 5, en çok 60 saniye geçer; işlemci
     inmezse 60 saniyede sıradaki yine başlatılır ve bu günlüğe yazılır. Varsayılan eşik %50.
     Aynı exe'den birden çok simge kayıtlıysa uygulama bir kez başlatılır. Sırası gelmeden
     kendiliğinden açılan uygulama atlanır. Yönetici yetkisiyle başlatılacak olarak işaretli
     uygulamalar yönetici izniyle başlatılır. Sürerken düğme "Durdur" olur; durdurulunca o an
     başlatılan uygulama bitirilir, kalanlar başlatılmaz ve sonuçta listelenir.
   - **Sağ tık menüsü:** Yeniden başlat, Başlat, Simge iletisi gönder, Korumalı, Yok say.
     Birden çok satır seçilebilir; öğeler yalnızca seçimde uygun satır varsa etkindir ve
     metinde uygun satır sayısı yazar. Seçili olmayan satıra sağ tıklamak yalnızca onu seçer.
   - **Simge iletisi gönder:** uygulamayı kapatmadan TaskbarCreated iletisini simge penceresine
     ve sürecin tüm pencerelerine gönderir (bkz. 3. madde). Uygulama iletiyi işliyorsa simgesini
     yeniden ekler; işlemiyorsa bir şey değişmez. Yönetici yetkisiyle çalışan uygulamaya normal
     yetkili program ileti gönderemez (erişim reddedildi, hata 5).
   - **Korumalı:** uygulama kapatılıp açılmaz, çalışmıyorsa başlatılmaz. Yalnızca simge
     iletisi gönderilebilir. Omada Controller gibi ikinci kopyası çalıştırılamayan ya da zorla
     kapatılınca veri kaybedebilecek uygulamalar için. Listede sütun olarak ve sağ tıkta.
   - **Yönetici yetkisiyle başlat:** Başlat ve Yeniden başlat bu uygulamayı yönetici yetkisiyle
     açar. Listede Başlatma sütununda "yönetici" yazar.
   - **Yok say:** uygulama hiç izlenmez ve listeden kalkar. Geri almak için Ayarlar > Yok sayılanlar.
   - **Yeniden başlat:** önce sürecin pencerelerine WM_CLOSE gönderilir, 10 saniyede kapanmazsa
     zorla sonlandırılır, sonra görüntüdeki komut satırıyla başlatılır. Kapatılamayan uygulama
     başlatılmaz.
   - **Başlat:** çalışmayan uygulamaları görüntüdeki komut satırıyla başlatır.
5. **Ayarlar penceresi** (üst menüde Ayarlar, tepsi menüsünde "Ayarlar..."). Beş sekme:
   - **Yok sayılanlar**, **Korumalılar** ve **Yönetici yetkisiyle:** liste; seçilenleri çıkarma (Delete tuşu da olur) ve
     süreç adıyla ekleme. Ad `.exe` olmadan saklanır; yazılan yol ya da uzantı temizlenir.
     Yok sayılanlardan çıkarılan uygulama anlık görüntüde kayıtlıysa yeniden izlenir. Yok
     sayılırken görüntü alındıysa kaydı yoktur; tepsideyse sarı satır olarak görünür, korunması
     için yeni görüntü alınmalı.
   - **Süreler:** `ayarlar.json` içindeki süreler, sıralı başlatmanın işlemci eşiği ve otomatik
     ileti seçeneği.
   - **Görünüm:** açık ve koyu görev çubuğu için tepsi simgesinin renk takımı, gerçek boyutlarda
     önizlemeyle, ve programın teması (bkz. "Simge ve tema").
6. **Hakkında** (üst menünün sonunda, tek tıkla açılır): sürüm (exe'nin sürümünden, git ile
   derlendiyse kısa derleme kimliğiyle), telif, GitHub deposu, sürümler, sorun bildirme ve Gürsu
   Bilişim bağlantıları, .NET ve Windows sürümü. "Sürüm bilgisini kopyala" bunları sorun bildirmek
   için panoya alır. `Simge\GursuBilisim.png` derlemede varsa logo olarak gösterilir; yoksa
   program simgesi gösterilir.
   - Değişiklikler Tamam ile `ayarlar.json`'a yazılır ve günlüğe kaydedilir.

## Yönetici yetkisi gereken uygulamalar

Normal yetkili bir program üç şeyi yapamaz: yönetici yetkisi isteyen bir exe'yi başlatmak
(`CreateProcess` 740 hatası verir), yönetici yetkisiyle çalışan bir sürecin pencerelerine ileti
göndermek (UIPI, erişim reddedildi) ve böyle bir süreci sonlandırmak. Program bu işler için
kendi exe'sini `runas` ile, `/yonetici` parametresiyle bir kez daha açar. Windows yönetici izni
(UAC) ister. UAC "hiçbir zaman bildirme" ayarındaysa izin sorulmadan verilir. Yardımcı kopya
tek işi yapar, sonucu çıkış koduyla bildirir, günlüğe "Yönetici yardımcısı:" diye yazar ve kapanır.
Tek kopya kilidine takılmaz. Ana program normal yetkide kalır.

- **Başlat:** uygulama "Yönetici yetkisiyle başlat" olarak işaretliyse yardımcı başlatır.
  İşaretli değilse normal başlatılır; 740 hatası gelirse program uygulamayı listeye eklemeyi
  ve yönetici izniyle başlatmayı önerir.
- **Yeniden başlat:** uygulama işaretliyse ya da çalışan süreci yükseltilmişse kapatma ve
  başlatmanın ikisini de yardımcı yapar.
- **Simge iletisi gönder:** ileti yetki nedeniyle reddedilirse yönetici izniyle göndermeyi önerir.
  Explorer yeniden başlayınca otomatik gönderilen iletide izin sorulmaz.
- Yardımcıya iş dosyayla değil, komut satırıyla geçer (gereken alanlar, JSON, Base64). Böylece
  yardımcının okuyacağı bilgi araya giren başka bir normal yetkili süreç tarafından değiştirilemez.
- Yalnızca diskte duran exe'lere uygulanır. Mağaza uygulamaları paket kimliğiyle açıldığı için
  yardımcıyla başlatılmaz.

## Mağaza (MSIX) uygulamaları

Paket manifestine bakılarak üç yoldan biri seçilir:
- Uygulama girdisi: `explorer.exe shell:AppsFolder\PFN!Id`.
- startupTask ya da fullTrustProcess bileşeni (IGCCTray, kdeconnect-indicator gibi):
  `Invoke-CommandInDesktopPackage` ile paket kimliğiyle. Paket kimliği olmadan başlatılırsa
  bu bileşenler ana uygulamayla bağlantı kuramayabilir.
- Paketten gelmeyen her şey: exe yolu ve kayıtlı komut satırı.

## Windows sürümleri

- **Windows 10:** Görev çubuğunun görünür ve taşma alanı araç çubukları Explorer'ın
  belleğinden okunur.
- **Windows 11 22H2 ve sonrası (deneysel):** Tepsi XAML ile çizildiği ve simgeler için
  desteklenen bir nesne modeli olmadığı için `HKCU\Control Panel\NotifyIconSettings`
  kayıtlarıyla `Shell_NotifyIconGetRect` yoklaması birleştirilir. Bu yöntem dizüstünde
  doğrulanmadı. Tepsi menüsündeki **Tanı dosyası oluştur** iki okuyucunun bu bilgisayardaki
  sonucunu ve NotifyIconSettings içeriğini bir metin dosyasına yazar. Windows 10'da bu dosya
  ayrıca `Shell_NotifyIconGetRect`'in taşma alanındaki simgeler için ne döndürdüğünü gösterir.

## Veriler

`%LOCALAPPDATA%\TrayRevive` klasöründe (tepsi menüsünde "Veri klasörünü aç"):
- `anlik_goruntu.json`: son anlık görüntü.
- `ayarlar.json`: korumalı, yok sayılan ve yönetici yetkisiyle başlatılan uygulamalar, süreler.
- `gunluk.txt`: olay günlüğü; 5 MB'ı geçince `gunluk.1.txt` olur.
- `tani_*.txt`: tanı dosyaları.

Exe'nin yanına yazılmaz; program açılışta harici sürücüler hazır olmadan başlayabilir.

Ayarlar dosyasındaki süreler: `YoklamaAraligiSn` (30), `DonmaYoklamaAraligiSn` (5),
`SakinlikBeklemesiSn` (20), `IlkGoruntuBeklemesiSn` (180), `KapanmaBeklemesiSn` (10),
`SiraliBaslatmaCpuEsigi` (50, yüzde), `SiraliBaslatmaEnAzSn` (5), `SiraliBaslatmaEnCokSn` (60),
`OtomatikIleti` (true).

## Eski addan geçiş

0.5.0'da exe, veri klasörü, açılış kaydı ve tek kopya kilidi `TepsiKoruyucu` adından `TrayRevive`
adına geçti (`Cekirdek\Gecis.cs`). İlk açılışta:

- `Local\TepsiKoruyucu` kilidi açıksa eski sürüm çalışıyor demektir; program uyarır ve açılmaz.
  İkisi birlikte çalışırsa aynı uygulamaları birlikte yeniden başlatmaya kalkabilir.
- `%LOCALAPPDATA%\TrayRevive` içinde `ayarlar.json` ya da `anlik_goruntu.json` yoksa
  `%LOCALAPPDATA%\TepsiKoruyucu` içindeki dosyalar oraya kopyalanır. Eski klasör silinmez; içine
  taşındığını anlatan `TASINDI.txt` yazılır. Kopyalama günlüğün ilk satırından önce yapılır.
- Yok sayılanlar listesinde eski adın kendisini yok sayan girdisi varsa `TrayRevive` eklenir.
- `HKCU\...\Run` altında `TepsiKoruyucu` değeri varsa silinir ve yerine `TrayRevive` değeri
  yazılır. Eski kayıt Görev Yöneticisi'nde devre dışı bırakılmışsa (`StartupApproved\Run`)
  yenisi eklenmez.

## Derleme

Windows'ta, .NET 10 SDK kurulu: `DERLE.bat` dosyasını çift tıklayın ya da
`dotnet build -c Release`. Çıktı: `bin\Release\net10.0-windows\TrayRevive.exe`.
Ek NuGet paketi yok.

Windows ile başlatmak için tepsi menüsündeki "Windows ile başlat" seçeneği
`HKCU\...\Run` altına `"...\TrayRevive.exe" /arka` (değer adı `TrayRevive`) yazar; `/arka` pencereyi açmadan başlatır.

## Klasör yapısı

- `Cekirdek/`: Windows API, modeller, okuyucular, süreç ve paket işleri, yönetici yardımcısı, eski addan geçiş, depo ve günlük, tanı.
- `Izleme/`: arka plan izleyicisi, Explorer yeniden başlama nedeni, diğer görev çubukları.
- `Arayuz/`: tepsi uygulaması, ana pencere, ayarlar penceresi, anlık görüntü ara ekranı, simge yükleme, tema.
- `Simge/`: program simgesi, renk takımları ve onları üreten betik.
- `Diller/`: çeviriler (`tr.po`), şablon (`TrayRevive.pot`) ve şablonu üreten betik.

## Simge ve tema

Simge kalkan içinde saat yönünde dönen bir oktur: kalkan izlemeyi, ok kaybolan simgeyi geri
getirmeyi anlatır. `Simge\simge_uret.py` her boyutu ayrı çizer; 64 piksele kadar kalkanın kenarı
tam piksellere oturtulur, tek bir büyük resmi küçültmek tepside bulanık bir simge verirdi.

- `Simge\TrayRevive.ico`: 16, 20, 24, 32, 40, 48, 64, 128 ve 256 piksel, camgöbeği. Exe'nin ve
  pencerelerin simgesi.
- `Simge\Renkler\<takım>.ico`: tepsi simgesinin renk takımları, 16-48 piksel: `camgobegi`,
  `mavi`, `kehribar`, `koyugri` (açık görev çubuğu için sade), `acikgri` (koyu görev çubuğu için
  sade). Hepsi exe'ye `Renk.<takım>.ico` adıyla gömülür.
- `Simge\TrayRevive_256.png`: README için.

Tepsi simgesi sistemin küçük simge boyutunda yüklenir (100% ölçekte 16, 125%'te 20, 150%'de 24
piksel). Hangi takımın kullanılacağı görev çubuğunun temasına bağlıdır
(`HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize`, `SystemUsesLightTheme`);
açık ve koyu tema için takım Ayarlar > Görünüm'de ayrı seçilir (`TepsiSimgesiAcikTema`,
`TepsiSimgesiKoyuTema`, varsayılan ikisi de `camgobegi`). Windows'ta tema değişince
(`SystemEvents.UserPreferenceChanged`) simge yeniden yüklenir.

Programın teması (`Tema`: `otomatik`, `acik`, `koyu`; Ayarlar > Görünüm > Program teması)
pencereleri, listeyi, menüleri ve başlık çubuğunu birlikte belirler.

- **Pencereler:** WinForms'un koyu kipiyle (`Application.SetColorMode`) boyanır. Bu kip .NET 10'da
  deneyseldir (WFO5001) ve yalnızca program açılırken, ilk pencereden önce ayarlanabilir; tema
  değişince program kendini yeniden başlatmayı önerir (`/yeniden`: yeni kopya eskisinin tek kopya
  kilidini bırakmasını 15 saniyeye kadar bekler). WinForms'un Windows temasını izleyen kipi yalnızca
  Windows 11'de çalıştığı için `otomatik` seçimde uygulama teması (`AppsUseLightTheme`) kayıt
  defterinden okunur. Koyu kipin boyamadığı yerler ayrıca boyanır: başlık çubuğu
  (`DwmSetWindowAttribute`, `DWMWA_USE_IMMERSIVE_DARK_MODE`), listenin hücreleri ve başlıkları, durum
  satırlarının zemin renkleri. Hakkında penceresinde beyaz zeminli logo koyu temada beyaz bir kartın
  içinde gösterilir.
- **Menüler:** kendi çizicimizle boyanır (`ToolStripManager.Renderer`). Pencerelerdeki menüler
  pencerelerle aynı temadadır. Tepsi menüsü, Windows'un kendi tepsi menüleri gibi, `otomatik`
  seçimde görev çubuğu temasını (Windows kipi, `SystemUsesLightTheme`) izler ve tema değişince
  hemen güncellenir.
- Windows 10'un varsayılanında Windows kipi koyu, uygulama kipi açıktır; `otomatik` seçimde tepsi
  menüsü koyu, pencereler açık olur.
- Yüksek karşıtlık kipinde sistemin renkleri ve çizicisi kullanılır.

Simgeleri yeniden üretmek için: `pip install cairocffi`, sonra `python Simge\simge_uret.py`.

## Dil

Koddaki bütün arayüz ve günlük metinleri İngilizcedir ve `Dil.M("...")` ile yazılır
(`Cekirdek\Dil.cs`). İngilizce metin gettext'teki `msgid`'dir; diğer diller `Diller\<kod>.po`
dosyalarından gelir ve exe'ye `Dil.<kod>.po` adıyla gömülür (csproj'da `Diller\*.po`). Değer
içeren metinler `string.Format` biçimindedir: `Dil.M("{0} icons saved.", sayi)`; çeviri aynı
`{0}` yer tutucularını farklı sırayla kullanabilir.

- Dil ayarı `Ayarlar.Dil`: `otomatik` (Windows'un görüntü dili, çevirisi yoksa İngilizce), `en`
  ya da bir `.po` dosyasının kodu. Seçenekler Ayarlar > Görünüm'de; listeye exe'ye gömülü her
  `.po` dosyası kendiliğinden girer.
- Dil yalnızca program açılırken seçilir (`Program.Main` en başta `Dil.Ayarla`). Pencereler,
  menüler ve bazı sabit listeler (tema ve renk takımı adları) açılışta bir kez kurulduğu için
  dil değişince program kendini yeniden başlatmayı önerir, tema değişikliğiyle aynı yoldan.
- `fuzzy` işaretli ve çoğul biçimli kayıtlar okunmaz; boş çeviri İngilizce görünür.
- Ayarlardaki kodlar (`otomatik`, `acik`, `koyu`, renk takımı kodları) ve anlık görüntüdeki alan
  değerleri (`görünür`, `taşma`, `tepsi`) dil değişse de aynı kalır; yalnızca gösterilirken
  çevrilir.
- `Diller\sablon_uret.py`, koddaki `Dil.M("...")` metinlerinden `TrayRevive.pot` şablonunu üretir
  ve her `.po` dosyası için eksik ve artık metinleri listeler. Yeni metinleri bir `.po` dosyasına
  gettext'in `msgmerge` aracı ekler.
