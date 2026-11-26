# Frontend öncesi doğrulama ve GitHub otomasyonu

## Tek komutla kontrol

.NET 10 SDK, Node.js 22+ ve PostgreSQL 18 gerekir. Test sunucusundaki rolün
veritabanı oluşturma izni olmalıdır. Bağlantı bilgisini ortam değişkeniyle verin;
şifreyi kaynak koda yazmayın. Yerel API/debugger çalışıyorsa derlemeden önce durdurun.

```powershell
$env:STUDYTRACKER_TEST_CONNECTION = 'Host=localhost;Port=5433;Database=postgres;Username=<test-role>;Password=<local-password>'
./scripts/verify.ps1
```

Script `Release` yapılandırmasında bütün çözümü derler. `-Configuration Debug`
seçeneği de vardır. Aynı script hem Windows'ta yerel olarak hem GitHub'ın Linux
çalıştırıcısında kullanılır. İlk başarısız komutta durur ve CI başarısız olur.

Sırasıyla yerel EF aracını ve bağımlılıkları yükler, girintileri/namespace stilini/
kullanılmayan using ifadelerini kontrol eder, uyarıları hata sayarak derler,
migration–model uyumunu kontrol eder, Swagger JavaScript kontrolünü ve
`dotnet test` ile xUnit testlerini çalıştırır.

Yalnızca testleri çalıştırmak için:

```powershell
dotnet test --solution StudyTracker.API.slnx
dotnet test --project tests/StudyTracker.API.Tests --filter-class "*AuthEndpointTests"
```

## Testlerin kapsamı

Testler `tests/StudyTracker.API.Tests` projesindedir.

| Klasör | Kontrol edilen davranış |
| --- | --- |
| `Api` | `WebApplicationFactory` ile bellekte çalışan API: kayıt → giriş → yenileme → çıkış, CSRF/cookie/CORS, giriş hız sınırı; kategori, kurs, oturum ve eski Study uçları; arşiv → geri yükleme; kullanıcı ayrımı; birlikte filtreleme/sıralama/sayfalama; istatistik ve saat dilimi; ProblemDetails ve Swagger sözleşmeleri |
| `Services` | Parola doğrulama, e-posta normalizasyonu, benzersizlik yarışı, paralel başarısız girişler, geçici kilit, RememberMe, refresh süresi; paralel refresh yarışı; arşiv kısıtları ve geçmiş istatistikler; eşzamanlı kategori silme/yazma yarışları; UTC, kullanıcı takvimi, gece yarısı/hafta/yıl sınırları, yaz saati, boş veri ve hedef oranı |
| `Data` | Migration–model uyumu, arşiv, e-posta ve refresh token hash migration'larında verinin korunması, eski süre verisinde güvenli migration, geri alma/yeniden uygulama |
| `Errors` | ProblemDetails, durum kodları, log seviyeleri, iptal ve başlamış cevap davranışları; veritabanı gerektirmez |

Veritabanı kullanan testler `studytracker_test_<GUID>` adlı **kendi veritabanlarını**
oluşturur ve test bitince yalnızca onu siler. API testlerindeki test sunucusu da bu
veritabanına bağlanır; bağlandığı veritabanı farklıysa test başlamadan durur.
Mevcut uygulama veritabanına migration veya test verisi uygulanmaz.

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
Linux üzerinde .NET 10 ve geçici PostgreSQL 18 servisi kullanır. Veritabanı
parolası yalnızca o geçici servis içindir; geliştirici/üretim sırrı veya GitHub
repository secret gerektirmez.

Workflow depoya yalnızca okuma izni alır. Kullanılan Actions sürümleri commit
kimliğiyle sabitlenmiştir. Gönderim ve PR kontrolleri aynı doğrulama scriptini
çalıştırır. Yeni commit, aynı dalda sürmekte olan eski kontrolü iptal eder.

Workflow test eder; uygulama dağıtmaz ve gerçek veritabanına migration uygulamaz.
Bu kontrolün birleştirme için zorunlu olması ayrıca branch protection/ruleset
ayarı gerektirir; workflow dosyası tek başına bu kuralı oluşturmaz.

Başvuru: [GitHub .NET derleme/test rehberi](https://docs.github.com/en/actions/tutorials/build-and-test-code/net),
[ASP.NET Core entegrasyon testleri](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests).
