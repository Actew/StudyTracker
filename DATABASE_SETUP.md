# Yerel PostgreSQL bağlantısı

StudyTracker, Windows'taki PostgreSQL 18 örneğine bağlanır:

- Sunucu: `localhost`
- Port: `5433`
- Veritabanı: `study_tracker_db`
- Kullanıcı: `postgres`
- Parola: User Secrets içindeki `Database:Password`

Docker PostgreSQL'in `5432` portu bu uygulama için kullanılmaz.
Parolayı `appsettings.json` dosyasına eklemeyin.

## Sunucuyu başlatma

Bu örnek şu anda Windows servisi olarak kayıtlı değildir. Bilgisayar yeniden
başlatıldıktan sonra PowerShell ile başlatılabilir:

```powershell
& "$env:ProgramFiles\PostgreSQL\18\bin\pg_ctl.exe" start -D "$env:LOCALAPPDATA\PostgreSQL\18\data" -l "$env:LOCALAPPDATA\PostgreSQL\18\studytracker-server.log"
```

Durum kontrolü:

```powershell
& "$env:ProgramFiles\PostgreSQL\18\bin\pg_ctl.exe" status -D "$env:LOCALAPPDATA\PostgreSQL\18\data"
```

Port ve yerel erişim ayarları veri klasöründeki `postgresql.conf` içinde kalıcıdır.

## pgAdmin

Windows'taki eski `postgres` kullanıcılı sunucu kaydı için Connection sekmesinde
port `5433` olmalıdır. Docker/BIST sunucusunun kaydı `5432` olarak kalır.

## Migration

Önce EF Core'un doğru hedefi kullandığını kontrol edin:

```powershell
dotnet ef dbcontext info -- --environment Development
```

Hedef `study_tracker_db`, veri kaynağı `tcp://localhost:5433` olmalıdır.
Ardından yeni migration'lar uygulanabilir:

```powershell
dotnet ef database update -- --environment Development
```

7 Kasım 2026'da eski veri kümesinin tam dosya yedeği ve ayrıca `pg_dump` yedeği,
`$env:LOCALAPPDATA\PostgreSQL\18\backups` altında alındı. Dosya yedeğinin
SHA-256 değerleri kaynakla karşılaştırıldı. `AddStudyArchiving` migration'ı uygulandı.
Migration öncesi Users, Categories, Studies ve StudySessions tabloları boştu.

Bu yedekler Git deposunun dışındadır; veritabanı yedeklerini veya parolaları Git'e eklemeyin.
