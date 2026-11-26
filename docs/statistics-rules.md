# Tarih, saat dilimi ve istatistik kuralları

## UTC saklama, yerel takvimle raporlama

Oluşturulma ve oturum zamanları UTC üretilir. PostgreSQL `timestamp with time zone`
alanları bir anı saklar; kullanıcının saat dilimini saklamaz. Veritabanı/pgAdmin
gösterimi bağlantının saat dilimine göre değişebilir. API zamanları UTC (`Z`) döndürür.
Mevcut UTC kayıtları değiştirilmez; bu paket için migration gerekmez.

Günlük ve haftalık raporlara IANA saat dilimi gönderilir:

```http
GET /api/Study/stats/today?timeZoneId=Europe/Istanbul
GET /api/Study/stats/week?timeZoneId=Europe/Istanbul
```

`timeZoneId` gönderilmezse UTC kullanılır. Geçersiz/boş veya Windows'a özgü
bir ad (`Turkey Standard Time` gibi) 400 ve `errors.TimeZoneId` döndürür.
Kullanıcı profilinde kalıcı saat dilimi alanı henüz yoktur. Frontend,
`Intl.DateTimeFormat().resolvedOptions().timeZone` değerini bu parametreye gönderebilir.
Bu seçim kayıt anını değiştirmez; hangi yerel güne/haftaya ait olduğunu belirler.

## Gün ve hafta sınırları

- Bugün: kullanıcının yerel takviminde 00:00 ile ertesi gün 00:00 arası.
- Hafta: Pazartesi 00:00 ile sonraki Pazartesi 00:00 arası, tam takvim haftası.
  Önceki uygulama Pazartesi ile bugünün sonu arasını kullanıyordu.
- Sorgu aralığı UTC'ye çevrilir: `SessionDate >= başlangıç && SessionDate < bitiş`.
  Tam gece yarısındaki kayıt yalnızca başlayan güne/haftaya girer.
- Yerel sınırlar ayrı ayrı dönüştürülür; UTC başlangıcına 24 saat/7 gün eklenmez.
  Yaz saati değişiminde gün 23/25, hafta 167/169 saat olabilir.
- Gece yarısı atlanmışsa ilk geçerli yerel dakika; iki kez yaşanmışsa UTC'de
  daha erken olan an seçilir. Böylece tekrarlanan saat kaybolmaz.

Örnek: İstanbul'da 13 Kasım 2026 günü UTC'de 12 Kasım 21:00 dahil,
13 Kasım 21:00 hariç aralığıdır. Pazar gecesi 00:00 Pazartesiye geçtiğinde yeni hafta başlar.

`TimeZoneInfo` işletim sisteminin saat dilimi verisini kullanır. Sunucunun işletim
sistemi/saat dilimi güncellemeleri güncel tutulmalıdır. IANA kuralları siyasi
kararlarla değişebilir; [IANA veritabanı](https://www.iana.org/time-zones) ve
[.NET saat dilimi desteği](https://devblogs.microsoft.com/dotnet/date-time-and-time-zone-enhancements-in-net-6/)
bu bağımlılığı açıklar. Saatler sabit `+3` gibi kodlanmaz.

## Günlük/haftalık cevap

`DateRangeStatsDto` şu alanları döndürür:

| Alan | Anlamı |
| --- | --- |
| `totalSessions` | Aralıktaki oturum sayısı |
| `totalFocusedMinutes` | Bu oturumların dakika toplamı |
| `totalStudies` | Aralıkta en az bir oturumu olan farklı çalışma sayısı |
| `totalTargetMinutes` | Bu çalışmaların güncel hedeflerinin toplamı; her çalışma bir kez |
| `focusRate` | Dakika toplamı / hedef toplamı × 100 |
| `timeZoneId` | Hesaplamada kullanılan saat dilimi |
| `periodStartUtc` | Aralığın dahil başlangıcı |
| `periodEndUtcExclusive` | Aralığın hariç bitişi |

Hesaplama saati `TimeProvider` üzerinden bir kez alınır; testlerde sabitlenebilir.
Servisteki eski tarih aralığı yardımcısı yalnızca UTC tarihleri kabul eder ve son
takvim gününü dahil eder. HTTP bugün/hafta uçları yukarıdaki yerel sınırları kullanır.

## Odaklanma oranının hedefi

Günlük/haftalık oran mevcut davranışı korur: **yalnızca o aralıkta çalışılan
derslerin güncel hedef toplamına** göre hesaplanır. Aynı derse ait üç oturum
hedefi üç kez saydırmaz. Örneğin 60 ve 40 dakika hedefli iki derste toplam
50 dakika çalışmak %50'dir. O gün hiç çalışılmayan bir dersin hedefi eklenmez.
Bu oran günlük plan tamamlama ölçüsü değildir; ayrı günlük hedef modeli henüz yoktur.

Genel istatistikte hedef, kullanıcının bütün çalışmalarının güncel hedef toplamıdır;
hiç oturumu olmayan çalışmalar da dahildir. Kategori raporundaki hedef ve dakika
toplamları da aynı genel mantığın ilgili kategoriye uygulanmış halidir.

Hedef toplamı sıfırsa oran 0'dır. Sonuç iki ondalığa `Math.Round` varsayılan
`ToEven` kuralıyla yuvarlanır ve %100 ile sınırlandırılmaz; 10 dakikalık hedefe
25 dakika çalışma %250 olabilir. Hedef sonradan değiştirilirse geçmiş oran da
değişir; oturum dakikaları değişmez. Tarihsel hedef kopyası tutulmaz.

## Arşiv ve oturum zamanı

Arşivleme çalışmaların geçmişini silmez. Arşivlenmiş çalışmaların oturumları,
çalışma sayıları ve yukarıdaki kurala uyan hedefleri raporlara dahildir.
Aktif çalışma listeleri bunları varsayılan olarak gizlemeyi sürdürür.
Başka kullanıcının kayıtları rapora dahil edilmez.

Bir oturumda yalnızca `SessionDate` ve dakika bilgisi vardır; başlangıç/bitiş
aralığı yoktur. Bütün dakika, oturumun kaydedildiği anın yerel gününe atanır.
Gece yarısını aşan gerçek çalışma iki güne bölünmez. Böyle bir özellik için
ayrı başlangıç/bitiş modeli gerekir.

## Doğrulama

`StatisticsTests` ayrı, geçici PostgreSQL veritabanında çalışır ve sonunda yalnızca
kendi veritabanını siler; `ReportingCalendarTests` veritabanı gerektirmez.
`STUDYTRACKER_TEST_CONNECTION` için README'deki test sunucusu ayarını kullanın:

```powershell
dotnet test --project tests/StudyTracker.API.Tests --filter-class "*StatisticsTests" --filter-class "*ReportingCalendarTests"
```

Sabit saatle gece yarısının iki yanı, tam sınır anı, Pazartesi geçişi, yıl geçişi,
23/25 saatlik günler, 167/169 saatlik haftalar, atlanan/tekrarlanan gece yarısı,
boş veri, sıfır hedef, %100 üstü oran, hedef değişikliği, arşiv ve kullanıcı
ayrımı doğrulanır. API kontrolleri saat dilimi parametresini, geçersiz değerlerin
400 cevabını ve gerçek JSON/Swagger sözleşmesini de kontrol eder.
