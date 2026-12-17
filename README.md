# PatiDostu — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci Numarası / Adı Soyadı:** `<OGRENCI_NUMARASI> — <AD_SOYAD>`
- **Ders Grubu:** `<DERS_GRUBU>` (2026–2027 Güz Dönemi — Web Programlama)
- **GitHub Deposu:** `<https://github.com/KULLANICI_ADINIZ/DEPO_ADINIZ>`

---

## 1. Proje Tanıtımı

**PatiDostu**, ASP.NET Core MVC (`.NET 10 LTS`) ve PostgreSQL kullanılarak geliştirilmiş bir **Veteriner Kliniği Randevu ve Hasta Takip Sistemi**dir. Uygulama; birden fazla veteriner kliniğinin çalışma saatlerini ve hizmetlerini, veteriner hekimlerin uzmanlık alanlarını ve müsaitlik takvimlerini, evcil hayvanların muayene ve aşı geçmişlerini, çakışma kontrollü randevu süreçlerini ve yapay zekâ asistanlarının bağlanabileceği bir **MCP (Model Context Protocol)** sunucusunu tek bir mimaride birleştirir.

### Öne Çıkan Özellikler
- **Çoklu Klinik ve Hizmet Yönetimi:** Her kliniğin çalışma saatleri, sunduğu hizmetler (muayene, aşı, kısırlaştırma, diş temizliği, tıraş/bakım vb.), hizmet süreleri ve ücretleri tam CRUD ile yönetilir.
- **Veteriner Hekim & Müsaitlik Yönetimi:** Hekimlerin uzmanlık alanları, verebildiği hizmetler ve haftalık müsaitlik aralıkları tanımlanır.
- **Evcil Hayvan, Aşı Takibi & Muayene Notları:** Üyeler birden fazla evcil hayvan (fotoğraf destekli) kaydedebilir; geçmiş ve yaklaşan aşılar ile tamamlanan randevulara ait hekim muayene notları saklanır. Aşı kayıtlarını yalnızca Admin ve Veteriner ekler, düzenler veya siler; üye sadece görür.
- **Çakışma Kontrollü Randevu & Onay Mekanizması:** Randevular `Bekliyor` durumunda oluşur; hizmet süresi, klinik çalışma saati, hekim müsaitliği ve mevcut randevularla zaman çakışması servis katmanında doğrulanır. Admin veya ilgili Veteriner randevuyu onaylar, reddeder veya muayene notu girerek tamamlar.
- **Rol Bazlı Yetkilendirme & IDOR Koruması:** `Admin`, `Veteriner` ve `Uye` rolleri bulunur. Üyeler adres çubuğunda `id` değiştirerek başka üyelerin hayvanlarına, aşılarına veya randevularına erişemez: sayfalarda "Erişim Yetkiniz Yok (403)" ekranı, API'de `403 Forbidden` döner.
- **Ortak Servis Katmanı:** MVC sayfaları, REST API uçları ve MCP araçlarının tamamı `Services/` katmanındaki aynı iş kurallarını kullanır. Örneğin randevu saatinin uygunluğu tek metotta, `AppointmentService.CheckTimeAsync` içinde kontrol edilir.
- **Doğrulama:** Formlar hem tarayıcıda (jQuery Validation) hem sunucuda (Data Annotations ve `ModelState`) doğrulanır. Ondalık sayılar Türkçe biçimde girilir (`4,2`).

---

## 2. Kullanılan Teknolojiler

| Katman | Teknoloji |
| --- | --- |
| Framework & Dil | ASP.NET Core MVC (`.NET 10 LTS`), C# |
| Veritabanı & ORM | PostgreSQL, Entity Framework Core 10 (Code First, Migrations, LINQ) |
| Kimlik Doğrulama | ASP.NET Core Identity + Rol Bazlı Yetkilendirme + Kişisel MCP API Anahtarı (SHA-256 hash) |
| Yapay Zekâ / MCP | `ModelContextProtocol.AspNetCore` (Resmî MCP C# SDK, Streamable HTTP `/mcp`) |
| Ön Yüz | Razor Views, Bootstrap 5, Bootstrap Icons, HTML5, CSS3, JavaScript, jQuery + Unobtrusive Validation |

---

## 3. Veritabanı Modeli (ER Diyagramı)

```mermaid
erDiagram
    ApplicationUser ||--o{ Pet : "sahiptir (Uye)"
    ApplicationUser ||--o| Veterinarian : "hesabi (Veteriner)"
    Clinic ||--o{ Service : "sunar"
    Clinic ||--o{ Veterinarian : "calistirir"
    Clinic ||--o{ Appointment : "ev sahipligi yapar"
    Veterinarian ||--o{ VeterinarianService : "verebilir"
    Service ||--o{ VeterinarianService : "kapsar"
    Veterinarian ||--o{ VeterinarianAvailability : "musaitlik"
    Pet ||--o{ VaccinationRecord : "asi gecmisi"
    Veterinarian ||--o{ VaccinationRecord : "uyguladi"
    Pet ||--o{ Appointment : "randevusu"
    Veterinarian ||--o{ Appointment : "hekim"
    Service ||--o{ Appointment : "hizmet"
    Appointment ||--o| ExaminationNote : "muayene notu"
```

### Roller ve Yetkiler

| İşlem | Üye | Veteriner | Admin |
| --- | --- | --- | --- |
| Klinik, hizmet ve hekim tanımlama | Hayır | Hayır | Evet |
| Evcil hayvan ekleme ve düzenleme | Kendi hayvanları | Kendi hayvanları | Tümü |
| Aşı kaydı ekleme, düzenleme, silme | Hayır (sadece görür) | Evet | Evet |
| Randevu alma | Kendi hayvanları için | Kendi hayvanları için | Tümü için |
| Randevu onaylama / reddetme | Hayır | Kendi randevuları | Tümü |
| Muayene notu girme | Hayır | Kendi randevuları | Tümü |
| Ciro raporu | Hayır | Yalnızca API | Evet |

### Temel Tablolar
- **`AspNetUsers` (`ApplicationUser`):** Kimlik bilgileri, `FullName`, `McpApiKeyHash` ve `McpApiKeyPrefix`.
- **`Clinics`:** Klinik adı, adresi, telefonu, çalışma günleri ve açılış/kapanış saatleri.
- **`Services`:** Kliniğe bağlı hizmetler, süre (`DurationMinutes`) ve ücret (`Price`).
- **`Veterinarians`, `VeterinarianServices`, `VeterinarianAvailabilities`:** Hekimler, uzmanlıklar, verebildikleri hizmetler (M:N) ve haftalık müsaitlik aralıkları.
- **`Pets` & `VaccinationRecords`:** Evcil hayvan bilgileri (tür, ırk, doğum tarihi, kilo, opsiyonel fotoğraf) ve aşı geçmişi / bir sonraki doz tarihleri.
- **`Appointments` & `ExaminationNotes`:** Randevu bilgileri (anlık süre ve ücret kopyasıyla birlikte), onay durumu (`AppointmentStatus`) ve 1:1 ilişkili hekim muayene notu.

---

## 4. Kurulum ve Çalıştırma

> **Güvenlik Notu:** Veritabanı parolaları ve gizli anahtarlar kesinlikle bu depoda saklanmaz; `dotnet user-secrets` ile yerel ortamda tanımlanır.

### 1. Gereksinimler
- [.NET 10 SDK / Runtime](https://dotnet.microsoft.com/)
- [PostgreSQL](https://www.postgresql.org/)

### 2. Bağlantı Dizesi ve Admin E-Postasını `user-secrets` ile Ayarlama
```powershell
cd VetClinicApp

# PostgreSQL bağlantı dizesi (parolanızı kendi yerel PostgreSQL parolanızla değiştirin)
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=VetClinicDb;Username=postgres;Password=SIFRENIZ"

# Admin hesabını kendi öğrenci numaranıza ayarlayın (şifre ödev gereği 'sau')
dotnet user-secrets set "SeedSettings:AdminEmail" "ogrencinumarasi@sakarya.edu.tr"
dotnet user-secrets set "SeedSettings:AdminPassword" "sau"
```

### 3. Veritabanı Migration ve Uygulamayı Çalıştırma
```powershell
dotnet tool restore
dotnet ef database update
dotnet run --launch-profile http
```
Uygulama `http://localhost:5041` adresinde açılır; ilk açılışta migration'ları ve başlangıç (seed) verilerini otomatik uygular:
- **Admin:** `<ogrencinumarasi>@sakarya.edu.tr` / `sau`
- **Örnek Veteriner:** `ayse.kaya@patidostu.vet` / `vet123`
- **Örnek Üye 1:** `ali@ornek.com` / `uye123` (*Pamuk* ve *Karabaş* kayıtlıdır)
- **Örnek Üye 2:** `elif@ornek.com` / `uye123` (*Boncuk* kayıtlıdır — IDOR testi için)

---

## 5. REST API Uçları ve Örnek İstek / Cevaplar

Tüm REST API uçları **Entity yerine DTO** döndürür, LINQ filtreleme kullanır ve uygun HTTP durum kodlarını (`200`, `201`, `400`, `401`, `403`, `404`, `409`) üretir.

| Metod | Uç Nokta | Açıklama | Yetki |
| --- | --- | --- | --- |
| `GET` | `/api/veterinarians?clinicId=&specialization=` | Veterinerleri klinik/uzmanlığa göre filtreler | Herkese açık |
| `GET` | `/api/veterinarians/available?serviceId=1&date=2027-01-15` | Belirli tarih ve hizmet için müsait hekim ve boş saatleri döner | Herkese açık |
| `GET` | `/api/pets/{petId}/vaccinations` | Hayvanın geçmiş ve yaklaşan aşılarını döner (IDOR korumalı) | Cookie / Bearer |
| `GET` | `/api/appointments?status=` | Kullanıcının yetkisi dahilindeki randevuları listeler | Cookie / Bearer |
| `POST` | `/api/appointments` | Yeni randevu oluşturur (çakışma varsa `409 Conflict` döner) | Cookie / Bearer |
| `GET` | `/api/reports/services?clinicId=&from=&to=` | Hizmet türüne göre randevu sayısı ve ciro raporu (`GroupBy`) | Admin / Veteriner |

### Örnek İstek — Müsait Hekim ve Saatleri Sorgulama
```http
GET /api/veterinarians/available?serviceId=1&date=2027-01-15 HTTP/1.1
Host: localhost:5041
```

### Örnek Cevap (`200 OK`)
```json
[
  {
    "veterinarianId": 1,
    "veterinarianName": "Dr. Ayşe Kaya",
    "specialization": "Küçük Hayvan & İç Hastalıkları",
    "clinicId": 1,
    "clinicName": "PatiDostu Merkez Veteriner Kliniği",
    "serviceId": 1,
    "serviceName": "Genel Muayene",
    "durationMinutes": 30,
    "price": 600,
    "date": "2027-01-15",
    "availableSlots": ["09:00", "09:30", "10:00", "10:30", "11:00", "11:30"]
  }
]
```
> Cevap kısaltılmıştır: gerçek cevapta günün tüm boş saatleri ve diğer uygun hekimler de yer alır.

### Örnek İstek — Çakışan Randevu Denemesi (`409 Conflict`)
```http
POST /api/appointments HTTP/1.1
Host: localhost:5041
Authorization: Bearer vet_...
Content-Type: application/json

{
  "petId": 1,
  "serviceId": 1,
  "veterinarianId": 1,
  "appointmentDate": "2027-01-15",
  "startTime": "10:00",
  "ownerNotes": "Genel kontrol"
}
```
```json
{
  "error": "Saat çakışması: Dr. Ayşe Kaya için 10:00 - 10:30 arasında başka bir randevu bulunmaktadır. Seçilen hizmet 30 dakika sürmektedir."
}
```

---

## 6. Yapay Zekâ Entegrasyonu — MCP Sunucusu

Uygulama `ModelContextProtocol.AspNetCore` paketi ile `/mcp` adresinde yetkilendirmeli bir **Streamable HTTP MCP Sunucusu** sunar.

### Yetkilendirme ve Veri İzolasyonu
1. Kullanıcı sisteme giriş yapıp **Profilim** (`/Account/Profile`) sayfasından kendine özel bir **MCP API Anahtarı** (`vet_...`) oluşturur.
2. Anahtar veritabanında yalnızca **SHA-256 hash** olarak saklanır.
3. MCP istemcisi (MCP Inspector, Claude Desktop veya VS Code) isteğe `Authorization: Bearer <API_ANAHTARI>` başlığını ekler.
4. Yetkisiz çağrılar `401 Unauthorized` ile reddedilir; yetkili çağrılarda araçlar yalnızca o kullanıcıya ait hayvan ve randevulara erişir.

### Sunulan MCP Araçları

| Araç Adı | Tür | Açıklama |
| --- | --- | --- |
| `hizmet_listesi(klinikId?)` | Okuma | Aktif kliniklerin hizmetlerini, sürelerini, ücretlerini ve ID'lerini listeler. |
| `uygun_saatler(hizmetId, tarih, klinikId?)` | Okuma | Seçilen tarih ve hizmet için müsait veterinerleri ve boş saatleri döner. |
| `asi_takvimi(hayvanAdi)` | Okuma | Giriş yapmış kullanıcının belirttiği evcil hayvanın geçmiş ve yaklaşan aşılarını döner. |
| `randevu_olustur(hayvanAdi, hizmetId, veterinerId, tarih, saat, notlar?)` | **Yazma** | `"Bekliyor"` durumunda yeni randevu oluşturur; çakışma/müsaitlik ihlali varsa sebebini açıklar. |
| `randevularim(durum?)` | Okuma | Giriş yapmış kullanıcının kendi randevularını listeler. |

### MCP Inspector ile Test Etme
```bash
npx -y @modelcontextprotocol/inspector --transport http --server-url http://localhost:5041/mcp --header "Authorization: Bearer <ANAHTAR>"
```
Uygulama **http** profiliyle çalışırken komut verilir. Açılan sayfada sunucuya bağlanılır, **Tools** sekmesinden bir araç seçilip **Execute Tool** ile çağrılır.

**Okuma aracı:** `asi_takvimi("Pamuk")` geçmiş ve yaklaşan aşıları döner.

![MCP Inspector ile asi_takvimi çağrısı](docs/screenshots/mcp-inspector.png)

**Yazma aracı:** `randevu_olustur` dolu bir saate çağrıldığında randevu oluşturmaz, çakışmanın nedenini açıklar.

![MCP Inspector ile randevu_olustur çakışma cevabı](docs/screenshots/mcp-conflict.png)

---

## 7. Ekran Görüntüleri

### Ana Sayfa
![Ana Sayfa](docs/screenshots/home.png)

### Klinik Hizmetleri
![Hizmetler](docs/screenshots/services.png)

### Randevu Alma
Hizmet ve tarih seçilince uygun hekimler ve boş saatler REST API'den gelir.

![Randevu Alma](docs/screenshots/appointment-booking.png)

### Randevu Onayı (Veteriner Girişi)
![Randevu Onayı](docs/screenshots/appointment-approval.png)

### Evcil Hayvan Detayı, Aşılar ve Muayene Geçmişi
![Evcil Hayvan Detayı](docs/screenshots/pet-details.png)

### Admin Paneli ve Ciro Raporu
![Admin Paneli](docs/screenshots/admin-dashboard.png)

MCP Inspector ekran görüntüleri [6. bölümdedir](#6-yapay-zekâ-entegrasyonu--mcp-sunucusu).

---

## 8. Kullanılan Hazır Kaynaklar

- `wwwroot/js/dogrulama-tr.js`: Türkçe ondalık sayı doğrulaması, ders örneğinden (Hafta 6) alınmıştır.
- Hayvan ikonları: [Phosphor Icons](https://phosphoricons.com) (MIT). Arayüz ikonları: [Bootstrap Icons](https://icons.getbootstrap.com) (MIT).
- Yazı tipleri: Manrope ve Figtree (SIL Open Font License).
