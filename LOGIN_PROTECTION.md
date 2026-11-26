# Login koruması

Kurallar `Security/LoginProtection.cs` dosyasında tanımlıdır:

- Bir hesapta art arda 5 yanlış parola: 5 dakika geçici kilit.
- Kilitliyken doğru parola da yeni oturum açamaz; mevcut oturumlar iptal edilmez.
- Kilit sırasında yeni istekler kilidin bitiş zamanını ileri taşımaz.
- Kilit süresi dolunca yeni deneme dizisi başlar; başarılı giriş sayacı sıfırlar.
- Kullanıcı bulunamaması, yanlış parola ve kilit için aynı genel 401 cevabı döner.
- `/api/auth/login` için bir IP'den dakikalık sabit pencerede 10 isteğe izin verilir.
  Başarılı/başarısız bütün login istekleri bu sınıra dahildir. Sonrakiler bekleme
  kuyruğuna alınmaz; 429 ve `Retry-After` cevabı alır.

Hesap sayacı PostgreSQL'de saklanır. Login kararı transaction içindeki `FOR UPDATE`
satır kilidiyle korunur; paralel istekler birbirlerinin sayaç güncellemesini ezemez.
Şifre doğrulama kısa transaction içindedir. Uygulama akışında yapay uyku yoktur;
aynı hesaba eşzamanlı gelen işlemler doğal olarak veritabanı kilidini bekleyebilir.

İstemcinin gönderdiği `X-Forwarded-For` başlığına güvenilmez. Reverse proxy kullanılırsa
yalnızca güvenilen proxy adresleriyle Forwarded Headers yapılandırılmalıdır.
IP sayacı bellektedir ve API yeniden başladığında sıfırlanır. Birden fazla API
örneğine geçilirse IP limiti ortak gateway/store katmanında uygulanmalıdır.
Hesap kilidi veritabanında kaldığı için uygulama yeniden başlasa da korunur.

Bu koruma çevrimiçi giriş denemelerini sınırlar; çalınan parola hashlerine yönelik
çevrimdışı tahmin saldırılarını engellemez. Paylaşılan IP'ler ve hesap kilitlemenin
kötüye kullanımı göz önünde tutularak sınırlar gerçek kullanımda izlenmelidir.

## Şema ve doğrulama

`AddLoginProtection` migration'ı `Users.FailedLoginAttempts` (varsayılan 0) ve
`Users.LockoutEndAt` (nullable UTC zaman) alanlarını ekler. Daha önce uygulanmışsa
yeniden migration oluşturmak gerekmez. Kontrol sorgusu:

```sql
SELECT "Id", "FailedLoginAttempts", "LockoutEndAt" FROM public."Users";
```

Yeni davranışı kullanmak için API'yi yeniden başlatın. Aynı hesaba 5 yanlış girişten
sonra doğru şifre 401 dönmeli; beş dakika sonra yeniden denenebilir. Aynı IP'nin
10 isteklik penceresi dolduğunda önce 429 görülebileceğini unutmayın.

Testler: `tests/StudyTracker.API.Tests/Services/AuthServiceTests.cs` ve `Api/AuthEndpointTests.cs`.
