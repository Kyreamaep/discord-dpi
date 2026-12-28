# Discord DPI

Türkiye'deki Discord engelini **sadece Discord için** aşan küçük bir Windows başlatıcısı. Hem klasik Discord'la hem Rust ile yazılan yeni sürümle (Phoenix) çalışır, hangisini kullandığını kendisi algılar.

## Kurulum

1. **[Discord-DPI.zip'i indir](https://github.com/Kyreamaep/discord-dpi/releases/latest/download/Discord-DPI.zip)** ve bir klasöre çıkar.
2. `KUR` dosyasına çift tıkla. "Windows bilgisayarınızı korudu" derse: **Ek bilgi > Yine de çalıştır**.
3. "Kuruldu" yazısını görünce pencereyi kapat.

Discord kurulu değilse resmi kurulum dosyasını (yaklaşık 160 MB) Discord'un kendi sunucusundan indirir, Discord Inc. imzasını doğrular ve kurar. Kuruluysa ona dokunmaz. Kurduğu sürüm klasik Discord'dur.

Yönetici izni gerekmez.

## Kullanım

- **Açmak:** Discord'u her zaman masaüstündeki **Discord DPI** kısayolundan aç. Normal Discord simgesiyle açarsan engel yine çıkar.
- **İlk açılış:** Discord kendini güncelleyebilir ve bir kez kapanıp açılabilir, bekle.
- **Discord zaten açıksa:** Yine Discord DPI'ye tıkla. Engelli açılmış Discord'u kapatıp doğru şekilde yeniden açar.
- **Kapatmak:** Sağ alttaki Discord simgesine sağ tıklayıp çık. Program yaklaşık 1 dakika içinde kendiliğinden kapanır.
- **İnternet değişirse** (ev, yurt, telefon): Discord'u tamamen kapatıp Discord DPI ile yeniden aç, uygun yöntemi baştan seçer.
- **Güncellemek:** Yeni zip'i indirip `KUR`'u tekrar çalıştır. Discord DPI o sırada kapanır, sonra yeniden aç.
- **Kaldırmak:** `KALDIR` dosyasına çift tıkla. Discord'un kendisi silinmez.

## Rust sürümü (Phoenix)

- Varsayılan her zaman klasik Discord'dur. Rust sürümü şimdilik Discord'un izin verdiği hesaplarda (Nitro erken erişim) açılıyor.
- İznin varsa Discord'un kendi ayarlarından Rust sürümüne geç. Discord DPI bunu birkaç saniyede fark eder, sonraki açılışlarda da o sürümü açar. Klasiğe dönersen ona da uyar.
- **"No Access"** yazarsa hesabında izin yoktur, engelle ilgisi yok. "Çıkış Yap"a basma; Discord'u kapat, `KUR`'u tekrar çalıştır, klasik açılır.
- Rust sürümü proxy'yi sadece Windows ayarından okuyor. Bu yüzden **yalnızca o açıkken** Windows'a "Discord adresleri bu programdan geçsin, gerisi doğrudan gitsin" kuralı eklenir, Discord kapanınca eski ayar geri gelir. Bilgisayar aniden kapanırsa sonraki Windows açılışında geri alınır.
- Bu kural açıkken tarayıcıdaki discord.com da bu programdan geçer. Bilgisayarda zaten başka bir proxy ayarı varsa ona dokunulmaz, o durumda Rust sürümü bağlanamayabilir.

## Nasıl çalışır

- Bilgisayarında, sadece `127.0.0.1`'i dinleyen küçük bir proxy açar ve Discord'u bu proxy ile başlatır.
- Bağlantının ilk paketini (TLS ClientHello) sunucu adının ortasından böler, DNS'i şifreli sorar.
- Her açılışta 9 bölme yöntemini dener, o internette çalışanı seçer.
- Discord tamamen kapanınca kendisi de kapanır.

Sürücü, Windows hizmeti veya DLL kullanmaz. Klasik Discord'da hiçbir Windows ayarını değiştirmez.

## Güvenlik

- Hazır `.exe` yoktur. Program, [DiscordDPI.cs](DiscordDPI.cs) kodundan Windows'un kendi derleyicisiyle senin bilgisayarında derlenir.
- Şifreli trafiği açmaz; şifreni ve mesajlarını göremez. Sertifikayı Discord kendisi doğrular.
- Bağlanılan sunucu adları bilgisayarındaki `son-oturum.log` dosyasına yazılır, hiçbir yere gönderilmez.
- DNS sorguları Cloudflare'e, olmazsa Google veya Quad9'a gider.
- VPN değildir, IP adresini gizlemez.
- Kullanım verisi toplamaz, geliştiriciye hiçbir şey göndermez.

## Sıkça sorulan sorular

**Discord'u kapatınca bu da kapanıyor mu?**
Evet, Discord tamamen kapanınca yaklaşık 1 dakika içinde. Çarpıya basmak Discord'u kapatmaz, sağ alta indirir; tamamen kapatmak için oradaki simgeye sağ tıklayıp çık.

**Her seferinde Discord DPI'den mi açmam lazım?**
Evet. Normal simgeden açarsan Discord engelli açılır. Discord, Windows'la birlikte kendiliğinden açılıyorsa Discord'un ayarlarından otomatik başlatmayı kapat.

**Normal simgeden açtım, bağlanmıyor. Ne yapayım?**
Discord DPI'ye tıkla, Discord'u kapatıp doğru şekilde yeniden açar.

**Oyunlarımı ya da internet hızımı etkiler mi?**
Hayır. Oyunlar ve diğer siteler bu programdan geçmez, doğrudan bağlanır.

**Sesli sohbet çalışıyor mu?**
Klasik Discord'da denendi, çalışıyor. Ses verisi programdan geçmez, doğrudan gider.

**VPN mi bu? IP adresimi gizler mi?**
Hayır, VPN değil ve IP adresini gizlemez.

**Şifremi veya mesajlarımı görebilir mi?**
Hayır. Trafik şifreli geçer, program şifreyi açmaz. Kodun tamamı [burada](DiscordDPI.cs), okuyabilirsin.

**Windows neden uyarı veriyor?**
Dosyalar internetten indiği ve imzalı olmadığı için. "Ek bilgi > Yine de çalıştır" ile devam edebilirsin; emin değilsen önce dosyaları Not Defteri'yle açıp oku.

**Discord'um yok, engelliyken nasıl kuracağım?**
`KUR` hallediyor. Resmi kurulumu kendi üzerinden indirip kurar.

**GoodbyeDPI bende çalışmıyordu, bu çalışır mı?**
Çalışabilir, garantisi yok. Her açılışta 9 yöntem deneyip o internette çalışanı seçer. GoodbyeDPI açıksa önce kapat.

**"No Access" yazıyor, neden?**
Hesabında Rust sürümünün izni yok, engelle ilgisi yok. Ne yapacağın [Rust sürümü](#rust-sürümü-phoenix) bölümünde.

**Telefonda, Mac'te veya Linux'ta çalışır mı?**
Hayır, sadece Windows.

## Çalışmazsa

- GoodbyeDPI, Zapret, SplitWire veya VPN açıksa kapatıp tekrar dene.
- Olmazsa [sorun bildir](https://github.com/Kyreamaep/discord-dpi/issues): hangi interneti kullandığını yaz, `%USERPROFILE%\DiscordDPI\son-oturum.log` dosyasını ekle. Dosyada IP adresin yazmaz ama bağlandığın sunucu adları yazar; burası herkese açık, göndermeden önce göz at.

## Bilinen sınırlar

- Şimdiye kadar tek bir internet bağlantısında denendi (yazışma, güncelleme ve ses çalışıyor). Her sağlayıcıda çalışacağının garantisi yok.
- Discord'u sıfırdan kurma adımında indirme ve imza kontrolü denendi, temiz bir bilgisayarda baştan sona henüz denenmedi.
- Rust sürümünde bağlantı, geçiş ve kapanış denendi; izinli bir hesapla yazışma ve ses henüz denenmedi.
- Akıllı Uygulama Denetimi açık olan Windows 11 bilgisayarlarda engellenebilir.

Yöntemler için [ByeDPI](https://github.com/hufrea/byedpi), [zapret](https://github.com/bol-van/zapret) ve [SplitWire-Turkey](https://github.com/cagritaskn/SplitWire-Turkey) projelerinin belgelerinden yararlanıldı. Discord Inc. ile bir bağlantısı yoktur.

---

**made by Kyream**
