# Çalışma arşivleme

Önce uygulamanın hedef veritabanına migration uygulanmalıdır:

```powershell
dotnet ef database update
```

`AddStudyArchiving`, mevcut çalışmaları `IsArchived = false` olarak bırakır ve
kategori → çalışma ilişkisinde cascade silmeyi kaldırır. Mevcut kayıtları silmez.

| İstek | Davranış |
|---|---|
| `DELETE /api/study/{id}` | Kullanıcıya ait çalışmayı arşivler; kaydı ve oturumlarını korur. Tekrarı da 204 döner. |
| `GET /api/study` | Varsayılan olarak aktif çalışmaları listeler. |
| `GET /api/study?isArchived=true` | Kullanıcıya ait arşivlenmiş çalışmaları sayfalı olarak listeler; arama/filtreleme desteklenir. |
| `POST /api/study/{id}/restore` | Kullanıcının çalışmasını geri yükler. Tekrarı da 204 döner. |

Başkasının kaydını arşivleme/geri yükleme isteği 404 döner. Arşivlenmiş çalışma
normal detay, kategori ve tamamlanma listelerinde görünmez; güncellenemez ve yeni
oturum alamaz. Önce geri yüklenmelidir. Geçmiş oturumlar görünür kalır.

İstatistikler tarihsel toplamları temsil eder; arşivlenmiş çalışmalar ve oturumları
genel, günlük, haftalık ve kategori istatistiklerine dahil olmaya devam eder.
`IsCompleted` ve `IsArchived` birbirinden bağımsızdır.

Aktif veya arşivlenmiş çalışması olan kategoriyi silmek 409 döner. Veritabanındaki
foreign key kısıtı da kategori üzerinden geçmişin yanlışlıkla silinmesini engeller.

Testler: `tests/StudyTracker.API.Tests/Services/ArchiveTests.cs` ve `Api/StudyEndpointTests.cs`.
