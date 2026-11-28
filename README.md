<p align="center">
  <img src="src/Padless/Assets/padless.png" width="120" alt="Padless" />
</p>

<h1 align="center">Padless</h1>
<p align="center"><b>PS5 oyunlarını klavye ve mouse ile oyna — görüntü kaybı olmadan.</b></p>

<p align="center">
  <a href="https://github.com/kuzeybabaa/padless/releases/latest"><b>⬇ Padless'ı indir (Setup.exe)</b></a>
</p>

![Ana sayfa](docs/screenshots/ana-sayfa.png)

## Nasıl çalışır?

```
PS5 ──HDMI──▶ Monitör (2K + HDR, kayıpsız)  ◀── sen buraya bakarsın
 ▲
 └── ağ ── PC: chiaki-ng (gizli, Padless yönetir) ◀── Padless (sanal PS4 kontrolcüsü)
                                                           ▲
                                                     Klavye + Mouse
```

Görüntü PS5'ten monitöre **direkt** gelir; Remote Play'in sıkıştırılmış görüntüsü kullanılmaz.
Padless klavye ve mouse'u sanal bir DualShock 4'e çevirir, Remote Play de bu kontrolcünün tuşlarını PS5'e iletir.

- **Düşük gecikme:** Tuşlar basıldığı an gönderilir. Sanal kontrolcü ~0,1 ms içinde güncellenir. Giriş ayrı, yüksek öncelikli bir thread'de yakalanır.
- **Mouse → sağ analog:** Yenileme hızına uyumlu yumuşatma, ayrı X/Y hassasiyet, hazır ayarlar ve canlı tepki grafiği.
- **GTA 6 düzeni hazır:** Sol tık yumruk (□), sağ tıkla nişan alırken sol tık ateş (R2). Koşullu atamayla her tuş kendi düzenine uyarlanabilir.
- **Otomatik araç algılama:** Araca binip inince yaya ve araç profilleri arasında kendisi geçer. Elle değiştirmek için **F9**.
- **Tek tuşla oyna:** chiaki-ng'yi açar, PS5'e bağlanır, geri sayar. chiaki-ng kapanırsa kendiliğinden durur.
- **Görsel tuş atama:** Mekanik klavye ve mouse çizimi üzerinde tıklayarak ya da gerçek klavyende basarak atarsın; tuş yazıları kendi klavye düzeninden gelir.
- **Profiller:** Kapak görselli oyun profilleri; GTA 6 için hazır yaya ve araç düzenleri.
- **Sesli bildirim:** Monitör PS5'teyken açıldı/kapandı bilgisini bip sesiyle verir.
- **Otomatik güncelleme:** Yeni sürüm çıkınca uygulama içinden tek tıkla kurulur.

## Kurulum

1. [Releases](https://github.com/kuzeybabaa/padless/releases/latest) sayfasından **Padless-Setup-x.y.z.exe**'yi indir ve çalıştır.
   Kurulum, gerekiyorsa sanal kontrolcü sürücüsünü (ViGEmBus) de kurar.
2. PS5'te: **Ayarlar → Sistem → Uzaktan Oynatma → Etkinleştir**. Mümkünse PS5'i kabloyla bağla.
3. [chiaki-ng](https://github.com/streetpea/chiaki-ng/releases/latest)'yi kur, PSN ile giriş yapıp PS5'i kaydet.
   Ayarlarından çözünürlüğü en düşüğe çek.

## Kullanım

1. Padless'ı aç, **OYNA**'ya bas. Padless chiaki-ng'yi kendisi açar, PS5'e bağlanır ve 3 saniye geri sayar.
2. Geri sayım biterken monitörün girişini PS5'e (HDMI) çevir ve oyna.
3. Araca binip inince (F) Padless araç ve yaya profilleri arasında **kendisi** geçer.
4. PC'ye dönmek için **F8**'e bas. Acil durumda **Esc tuşunu 2 saniye basılı tut**.

Padless açıkken PC ekranının üstünde bir durum şeridi görünür:

![Durum şeridi](docs/screenshots/overlay.png)

| Tuş Atama | Profiller |
|---|---|
| ![Tuş Atama](docs/screenshots/tuslar.png) | ![Profiller](docs/screenshots/profiller.png) |
| **Mouse** | **Ayarlar** |
| ![Mouse](docs/screenshots/mouse.png) | ![Ayarlar](docs/screenshots/ayarlar.png) |

## Geliştirme

```powershell
dotnet test tests/Padless.Tests
dotnet run --project src/Padless
```

Yeni sürüm yayınlamak için `release-notes/vX.Y.Z.md` dosyasını yaz, etiketi gönder:

```powershell
git tag v1.0.1; git push origin v1.0.1
```

GitHub Actions testleri çalıştırır, `Padless-Setup-X.Y.Z.exe`'yi derler ve Release'e yükler.
Kurulu uygulamalar bu güncellemeyi kendileri bulur.

## Uyarı

Padless; Sony, PlayStation veya Rockstar Games ile bağlantılı değildir.
Çevrimiçi modlarda üçüncü parti giriş araçları oyunun kurallarına aykırı sayılabilir; risk kullanıcıya aittir.
Lisans: MIT. Üçüncü parti bileşenler için bkz. [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
