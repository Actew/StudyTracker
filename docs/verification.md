# Frontend öncesi doğrulama ve GitHub otomasyonu

## Tek komutla kontrol

.NET 10 SDK, Node.js 22+ ve PostgreSQL 18 gerekir. Test sunucusundaki rolün
veritabanı oluşturma izni olmalıdır. Bağlantı bilgisini ortam değişkeniyle verin;
şifreyi kaynak koda yazmayın. Yerel API/debugger çalışıyorsa derlemeden önce durdurun.

```powershell
dotnet dev-certs https --trust
$env:STUDYTRACKER_TEST_CONNECTION = 'Host=localhost;Port=5433;Database=postgres;Username=<test-role>;Password=<local-password>'
./scripts/verify.ps1
```

Script `Release` yapılandırmasında bütün çözümü derler. `-Configuration Debug`
seçeneği de vardır. Aynı script hem Windows'ta yerel olarak hem GitHub'ın Linux
çalıştırıcısında kullanılır. İlk başarısız komutta durur ve CI başarısız olur.

Sırasıyla yerel EF aracını ve bağımlılıkları yükler, girintileri/namespace stilini/
kullanılmayan using ifadelerini kontrol eder, uyarıları hata sayarak derler,
migration–model uyumunu kontrol eder, HTTPS sertifikasının güvenilirliğini doğrular,
Swagger JavaScript kontrolünü ve yedi test paketini çalıştırır.

## Testlerin kapsamı

| Paket | Kontrol edilen davranış |
| --- | --- |
| ApiChecks | Gerçek HTTPS API ve PostgreSQL üzerinde kayıt → giriş → yenileme → çıkış; kategori → çalışma → oturum → arşiv → geri yükleme; kullanıcı ayrımı; birlikte filtreleme/sıralama/sayfalama; DTO, hata ve Swagger sözleşmeleri; CSRF/cookie/CORS |
| AuthChecks | Parola doğrulama, e-posta normalizasyonu, benzersizlik yarışı, paralel başarısız girişler, geçici kilit, RememberMe, refresh süresi ve HTTP giriş sınırı |
| ArchiveChecks | Migration sonrası veri korunması, arşivlenmiş çalışma kısıtları, geri yükleme ve geçmiş istatistikler |
| DurationChecks | Eski süre verisinde güvenli migration, başarısız geçişte verinin korunması, geri alma/yeniden uygulama |
| CategoryChecks | Eşzamanlı kategori silme/çalışma yazma ve ilişkisel kısıt yarışları |
| StatisticsChecks | UTC, kullanıcı takvimi, gece yarısı/hafta/yıl sınırları, yaz saati, boş veri, hedef oranı ve arşiv geçmişi |
| ErrorChecks | Gerçek HTTP üzerinden ProblemDetails, durum kodları, log seviyeleri, iptal ve başlamış cevap davranışları; veritabanı gerektirmez |

Veritabanı kullanan her paket `studytracker_*_test_<GUID>` adlı **kendi veritabanını**
oluşturur ve `finally` içinde yalnızca onu siler. API süreçleri de `finally` içinde
durdurulur. Mevcut uygulama veritabanına migration veya test verisi uygulanmaz.
AuthChecks ve ArchiveChecks için artık önceden veritabanı oluşturmak gerekmez;
bütün paketler aynı `STUDYTRACKER_TEST_CONNECTION` ayarını kullanır.

Bu paketler hata durumunda sıfırdan farklı çıkış kodu veren çalıştırılabilir
entegrasyon kontrolleridir. Standart test keşfi kullanan bir test çatısına henüz
taşınmamıştır; `dotnet test` yerine yukarıdaki script kullanılmalıdır.

Birleşik sorgu testleri büyük/küçük harf ve çevre boşlukları olan aramayı, kategori,
tamamlanma ve arşiv filtrelerini; artan/azalan sıralamayı; aynı başlıktaki kayıtlar
için ID ile kararlı sıralamayı; ilk/ikinci/boş sayfaları ve filtrelenmiş toplamları
birlikte doğrular. Başka kullanıcının benzer kayıtları bu sorgulara girmez.

## Kod düzeni

DTO ve servislerde eksik namespace'ler tamamlanmıştır. Controller namespace'i
`StudyTracker.API.Controllers` olarak birleştirilmiştir; HTTP yolları değişmez.
Dosya kapsamlı namespace, dört boşluk girinti, dosya sonunda yeni satır ve
kullanılmayan using temizliği `.editorconfig` ile korunur. Üretilmiş migration
dosyalarının biçimi değiştirilmez. `AppDbContext` mevcut `Models` namespace'ini
migration metadata'sıyla uyumluluk için korur.

Korumalı controller'larda sınıf düzeyindeki `[Authorize]` korunur; aynı sınıfın
metotlarındaki tekrarlı işaretler kaldırılır. Gerçek HTTP kullanıcı ayrımı ve
kimlik doğrulama testleri erişim korumasının sürdüğünü doğrular.

## GitHub Actions

`.github/workflows/backend.yml` her push, pull request ve elle başlatmada çalışır.
Linux üzerinde .NET 10 ve geçici PostgreSQL 18 servisi kullanır. HTTPS sertifikası
yalnızca geçici çalıştırıcıda oluşturulup güvenilir yapılır; testlerde TLS
doğrulaması kapatılmaz. Veritabanı parolası yalnızca o geçici servis içindir;
geliştirici/üretim sırrı veya GitHub repository secret gerektirmez.

Workflow depoya yalnızca okuma izni alır. Kullanılan Actions sürümleri commit
kimliğiyle sabitlenmiştir. Gönderim ve PR kontrolleri aynı doğrulama scriptini
çalıştırır. Yeni commit, aynı dalda sürmekte olan eski kontrolü iptal eder.

Workflow test eder; uygulama dağıtmaz ve gerçek veritabanına migration uygulamaz.
Bu kontrolün birleştirme için zorunlu olması ayrıca branch protection/ruleset
ayarı gerektirir; workflow dosyası tek başına bu kuralı oluşturmaz.

Başvuru: [GitHub .NET derleme/test rehberi](https://docs.github.com/en/actions/tutorials/build-and-test-code/net),
[.NET HTTPS sertifika aracı](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-dev-certs).
