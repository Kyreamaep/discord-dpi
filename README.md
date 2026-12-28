# Discord DPI

Türkiye'deki Discord engelini **sadece Discord için** aşan küçük bir Windows başlatıcısı. Oyunlara, tarayıcıya ve Windows ayarlarına dokunmaz.

## Kurulum

1. **[Discord-DPI.zip'i indir](https://github.com/Kyreamaep/discord-dpi/releases/latest/download/Discord-DPI.zip)** ve bir klasöre çıkar.
2. `KUR` dosyasına çift tıkla. "Windows bilgisayarınızı korudu" derse: **Ek bilgi > Yine de çalıştır**.
3. "Kuruldu" yazısını görünce pencereyi kapat.

Discord kurulu değilse resmi kurulum dosyasını (yaklaşık 160 MB) Discord'un kendi sunucusundan indirir, Discord Inc. imzasını doğrular ve kurar. Kuruluysa ona dokunmaz.

Yönetici izni gerekmez.

## Kullanım

- **Açmak:** Discord'u her zaman masaüstündeki **Discord DPI** kısayolundan aç. Normal Discord simgesiyle açarsan engel yine çıkar.
- **İlk açılış:** Discord kendini güncelleyebilir ve bir kez kapanıp açılabilir, bekle.
- **Discord zaten açıksa:** Yine Discord DPI'ye tıkla. Engelli açılmış Discord'u kapatıp doğru şekilde yeniden açar.
- **Kapatmak:** Sağ alttaki Discord simgesine sağ tıklayıp çık. Program yaklaşık 1 dakika içinde kendiliğinden kapanır.
- **İnternet değişirse** (ev, yurt, telefon): Discord'u tamamen kapatıp Discord DPI ile yeniden aç, uygun yöntemi baştan seçer.
- **Güncellemek:** Yeni zip'i indirip `KUR`'u tekrar çalıştır. Discord DPI o sırada kapanır, sonra yeniden aç.
- **Kaldırmak:** `KALDIR` dosyasına çift tıkla. Discord'un kendisi silinmez.

## Nasıl çalışır

- Bilgisayarında, sadece `127.0.0.1`'i dinleyen küçük bir proxy açar ve Discord'u bu proxy ile başlatır.
- Bağlantının ilk paketini (TLS ClientHello) sunucu adının ortasından böler, DNS'i şifreli sorar.
- Her açılışta 9 bölme yöntemini dener, o internette çalışanı seçer.
- Discord tamamen kapanınca kendisi de kapanır.

Sürücü, Windows hizmeti veya DLL kullanmaz.

## Güvenlik

- Hazır `.exe` yoktur. Program, [DiscordDPI.cs](DiscordDPI.cs) kodundan Windows'un kendi derleyicisiyle senin bilgisayarında derlenir.
- Şifreli trafiği açmaz; şifreni ve mesajlarını göremez. Sertifikayı Discord kendisi doğrular.
- Bağlanılan sunucu adları bilgisayarındaki `son-oturum.log` dosyasına yazılır, hiçbir yere gönderilmez.
- DNS sorguları Cloudflare'e, olmazsa Google veya Quad9'a gider.
- VPN değildir, IP adresini gizlemez.
- Kullanım verisi toplamaz, geliştiriciye hiçbir şey göndermez.

## Çalışmazsa

- GoodbyeDPI, Zapret, SplitWire veya VPN açıksa kapatıp tekrar dene.
- Olmazsa [sorun bildir](https://github.com/Kyreamaep/discord-dpi/issues): hangi interneti kullandığını yaz, `%USERPROFILE%\DiscordDPI\son-oturum.log` dosyasını ekle. Dosyada IP adresin yazmaz ama bağlandığın sunucu adları yazar; burası herkese açık, göndermeden önce göz at.

## Bilinen sınırlar

- Şimdiye kadar tek bir internet bağlantısında denendi (yazışma, güncelleme ve ses çalışıyor). Her sağlayıcıda çalışacağının garantisi yok.
- Discord'u sıfırdan kurma adımında indirme ve imza kontrolü denendi, temiz bir bilgisayarda baştan sona henüz denenmedi.
- Discord'un yeni "Phoenix" sürümü denenmedi.
- Akıllı Uygulama Denetimi açık olan Windows 11 bilgisayarlarda engellenebilir.

Yöntemler için [ByeDPI](https://github.com/hufrea/byedpi), [zapret](https://github.com/bol-van/zapret) ve [SplitWire-Turkey](https://github.com/cagritaskn/SplitWire-Turkey) projelerinin belgelerinden yararlanıldı. Discord Inc. ile bir bağlantısı yoktur.

---

**made by Kyream**
