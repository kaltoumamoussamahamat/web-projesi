using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetClinicApp.Models.Entities;
using VetClinicApp.Models.Enums;

namespace VetClinicApp.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var config = services.GetRequiredService<IConfiguration>();

        await context.Database.MigrateAsync();

        // 1. Roller
        string[] roles = [RoleNames.Admin, RoleNames.Veteriner, RoleNames.Uye];
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // 2. Admin kullanıcısı
        var adminEmail = config["SeedSettings:AdminEmail"] ?? "ogrencinumarasi@sakarya.edu.tr";
        var adminPassword = config["SeedSettings:AdminPassword"] ?? "sau";
        await EnsureUserAsync(userManager, adminEmail, "Sistem Yöneticisi", adminPassword, RoleNames.Admin);

        // 3. Örnek Veteriner ve Üye kullanıcıları
        var vet1User = await EnsureUserAsync(userManager, "ayse.kaya@patidostu.vet", "Dr. Ayşe Kaya", "vet123", RoleNames.Veteriner);
        var vet2User = await EnsureUserAsync(userManager, "mehmet.demir@patidostu.vet", "Dr. Mehmet Demir", "vet123", RoleNames.Veteriner);
        var vet3User = await EnsureUserAsync(userManager, "zeynep.arslan@patidostu.vet", "Dr. Zeynep Arslan", "vet123", RoleNames.Veteriner);

        var member1 = await EnsureUserAsync(userManager, "ali@ornek.com", "Ali Yılmaz", "uye123", RoleNames.Uye);
        var member2 = await EnsureUserAsync(userManager, "elif@ornek.com", "Elif Özkan", "uye123", RoleNames.Uye);

        // 4. Klinikler ve temel veriler (sadece tablo boşsa ekle)
        if (await context.Clinics.AnyAsync())
            return;

        var clinic1 = new Clinic
        {
            Name = "PatiDostu Merkez Veteriner Kliniği",
            Address = "Arabacıalanı Mah. Çark Cad. No:42, Serdivan / Sakarya",
            Phone = "0264 211 10 20",
            Email = "merkez@patidostu.vet",
            OpeningTime = new TimeOnly(9, 0),
            ClosingTime = new TimeOnly(19, 0),
            WorkingDays = "Pazartesi - Cumartesi",
            IsActive = true
        };

        var clinic2 = new Clinic
        {
            Name = "Adapazarı Patiler Veteriner Kliniği",
            Address = "Cumhuriyet Mah. Atatürk Bulv. No:18, Adapazarı / Sakarya",
            Phone = "0264 222 30 40",
            Email = "adapazari@patidostu.vet",
            OpeningTime = new TimeOnly(9, 0),
            ClosingTime = new TimeOnly(18, 0),
            WorkingDays = "Pazartesi - Cumartesi",
            IsActive = true
        };

        context.Clinics.AddRange(clinic1, clinic2);
        await context.SaveChangesAsync();

        // 5. Hizmetler
        var sMuayene = new Service { ClinicId = clinic1.Id, Name = "Genel Muayene", Description = "Detaylı fiziksel muayene ve genel sağlık kontrolü.", DurationMinutes = 30, Price = 600m };
        var sAsi = new Service { ClinicId = clinic1.Id, Name = "Aşı Uygulaması", Description = "Kuduz, karma, lösemi vb. koruyucu aşı uygulaması.", DurationMinutes = 20, Price = 500m };
        var sKisirlastirma = new Service { ClinicId = clinic1.Id, Name = "Kısırlaştırma Operasyonu", Description = "Genel anestezi altında güvenli kısırlaştırma cerrahisi.", DurationMinutes = 90, Price = 3500m };
        var sDis = new Service { ClinicId = clinic1.Id, Name = "Diş Temizliği", Description = "Ultrasonik cihaz ile diş taşı temizliği ve ağız bakımı.", DurationMinutes = 45, Price = 1500m };
        var sTiras = new Service { ClinicId = clinic1.Id, Name = "Tıraş ve Bakım", Description = "Hijyenik tüy kesimi, tırnak kesimi ve kulak bakımı.", DurationMinutes = 60, Price = 850m };
        var sEgzotik = new Service { ClinicId = clinic2.Id, Name = "Egzotik Hayvan Muayenesi", Description = "Kuş, tavşan, kaplumbağa ve hamster muayenesi.", DurationMinutes = 30, Price = 750m };
        var sDermatoloji = new Service { ClinicId = clinic2.Id, Name = "Dermatoloji Muayenesi", Description = "Cilt hastalıkları, alerji ve parazit tedavisi.", DurationMinutes = 30, Price = 700m };
        var sAsi2 = new Service { ClinicId = clinic2.Id, Name = "Aşı Uygulaması", Description = "Adapazarı şubesi koruyucu aşı hizmetleri.", DurationMinutes = 20, Price = 500m };

        context.Services.AddRange(sMuayene, sAsi, sKisirlastirma, sDis, sTiras, sEgzotik, sDermatoloji, sAsi2);
        await context.SaveChangesAsync();

        // 6. Veteriner Hekimler
        var vet1 = new Veterinarian
        {
            ClinicId = clinic1.Id,
            UserId = vet1User.Id,
            FullName = "Dr. Ayşe Kaya",
            Specialization = "Küçük Hayvan & İç Hastalıkları",
            Phone = "0532 100 20 01",
            Bio = "10 yıllık küçük hayvan iç hastalıkları ve koruyucu hekimlik deneyimi."
        };
        var vet2 = new Veterinarian
        {
            ClinicId = clinic1.Id,
            UserId = vet2User.Id,
            FullName = "Dr. Mehmet Demir",
            Specialization = "Cerrahi & Diş Sağlığı",
            Phone = "0532 100 20 02",
            Bio = "Yumuşak doku cerrahisi, ortopedi ve veteriner diş hekimliği uzmanı."
        };
        var vet3 = new Veterinarian
        {
            ClinicId = clinic2.Id,
            UserId = vet3User.Id,
            FullName = "Dr. Zeynep Arslan",
            Specialization = "Egzotik Hayvan & Dermatoloji",
            Phone = "0532 100 20 03",
            Bio = "Kuş, tavşan ve dermatolojik vakalarda uzman veteriner hekim."
        };

        context.Veterinarians.AddRange(vet1, vet2, vet3);
        await context.SaveChangesAsync();

        // 7. Hekim-Hizmet İlişkileri
        context.VeterinarianServices.AddRange(
            new VeterinarianService { VeterinarianId = vet1.Id, ServiceId = sMuayene.Id },
            new VeterinarianService { VeterinarianId = vet1.Id, ServiceId = sAsi.Id },
            new VeterinarianService { VeterinarianId = vet1.Id, ServiceId = sTiras.Id },
            new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = sMuayene.Id },
            new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = sKisirlastirma.Id },
            new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = sDis.Id },
            new VeterinarianService { VeterinarianId = vet3.Id, ServiceId = sEgzotik.Id },
            new VeterinarianService { VeterinarianId = vet3.Id, ServiceId = sDermatoloji.Id },
            new VeterinarianService { VeterinarianId = vet3.Id, ServiceId = sAsi2.Id }
        );

        // 8. Müsaitlik Saatleri (Pazartesi - Cumartesi)
        DayOfWeek[] workDays =
        [
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
            DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday
        ];

        foreach (var day in workDays)
        {
            context.VeterinarianAvailabilities.AddRange(
                new VeterinarianAvailability { VeterinarianId = vet1.Id, DayOfWeek = day, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0) },
                new VeterinarianAvailability { VeterinarianId = vet2.Id, DayOfWeek = day, StartTime = new TimeOnly(10, 0), EndTime = new TimeOnly(18, 0) },
                new VeterinarianAvailability { VeterinarianId = vet3.Id, DayOfWeek = day, StartTime = new TimeOnly(9, 30), EndTime = new TimeOnly(17, 30) }
            );
        }
        await context.SaveChangesAsync();

        // 9. Evcil Hayvanlar
        var pamuk = new Pet
        {
            OwnerId = member1.Id,
            Name = "Pamuk",
            Species = "Kedi",
            Breed = "British Shorthair",
            BirthDate = new DateOnly(2023, 5, 14),
            WeightKg = 4.2m
        };
        var karabas = new Pet
        {
            OwnerId = member1.Id,
            Name = "Karabaş",
            Species = "Köpek",
            Breed = "Golden Retriever",
            BirthDate = new DateOnly(2022, 3, 10),
            WeightKg = 28.5m
        };
        var boncuk = new Pet
        {
            OwnerId = member2.Id,
            Name = "Boncuk",
            Species = "Kedi",
            Breed = "Tekir",
            BirthDate = new DateOnly(2024, 1, 20),
            WeightKg = 3.4m
        };

        context.Pets.AddRange(pamuk, karabas, boncuk);
        await context.SaveChangesAsync();

        // 10. Aşı Kayıtları
        var today = DateOnly.FromDateTime(DateTime.Today);
        context.VaccinationRecords.AddRange(
            new VaccinationRecord
            {
                PetId = pamuk.Id,
                VeterinarianId = vet1.Id,
                VaccineName = "Kuduz Aşısı",
                DateAdministered = today.AddMonths(-11),
                NextDueDate = today.AddMonths(1),
                Notes = "Yan etki görülmedi."
            },
            new VaccinationRecord
            {
                PetId = pamuk.Id,
                VeterinarianId = vet1.Id,
                VaccineName = "Karma Aşı (FVRCP)",
                DateAdministered = today.AddMonths(-6),
                NextDueDate = today.AddMonths(6),
                Notes = "Yıllık tekrar dozu planlandı."
            },
            new VaccinationRecord
            {
                PetId = karabas.Id,
                VeterinarianId = vet1.Id,
                VaccineName = "Karma Aşı (DHPPi)",
                DateAdministered = today.AddMonths(-10),
                NextDueDate = today.AddMonths(2),
                Notes = "İç-dış parazit ile birlikte yapıldı."
            },
            new VaccinationRecord
            {
                PetId = boncuk.Id,
                VeterinarianId = vet3.Id,
                VaccineName = "Lösemi Aşısı (FeLV)",
                DateAdministered = today.AddMonths(-3),
                NextDueDate = today.AddMonths(9),
                Notes = "Normal seyir."
            }
        );

        // 11. Örnek Randevular & Muayene Notu
        var completedAppt = new Appointment
        {
            ClinicId = clinic1.Id,
            PetId = pamuk.Id,
            VeterinarianId = vet1.Id,
            ServiceId = sMuayene.Id,
            AppointmentDate = today.AddDays(-10),
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(10, 30),
            DurationMinutes = sMuayene.DurationMinutes,
            Price = sMuayene.Price,
            Status = AppointmentStatus.Tamamlandi,
            OwnerNotes = "Yıllık rutin kontrol."
        };

        var nextWorkDay = today.AddDays(1);
        if (nextWorkDay.DayOfWeek == DayOfWeek.Sunday) nextWorkDay = nextWorkDay.AddDays(1);

        var approvedAppt = new Appointment
        {
            ClinicId = clinic1.Id,
            PetId = karabas.Id,
            VeterinarianId = vet2.Id,
            ServiceId = sDis.Id,
            AppointmentDate = nextWorkDay,
            StartTime = new TimeOnly(11, 0),
            EndTime = new TimeOnly(11, 45),
            DurationMinutes = sDis.DurationMinutes,
            Price = sDis.Price,
            Status = AppointmentStatus.Onaylandi,
            OwnerNotes = "Diş taşı kontrolü."
        };

        var pendingAppt = new Appointment
        {
            ClinicId = clinic2.Id,
            PetId = boncuk.Id,
            VeterinarianId = vet3.Id,
            ServiceId = sDermatoloji.Id,
            AppointmentDate = nextWorkDay,
            StartTime = new TimeOnly(14, 0),
            EndTime = new TimeOnly(14, 30),
            DurationMinutes = sDermatoloji.DurationMinutes,
            Price = sDermatoloji.Price,
            Status = AppointmentStatus.Bekliyor,
            OwnerNotes = "Tüy dökülmesi şikayeti."
        };

        context.Appointments.AddRange(completedAppt, approvedAppt, pendingAppt);
        await context.SaveChangesAsync();

        context.ExaminationNotes.Add(new ExaminationNote
        {
            AppointmentId = completedAppt.Id,
            Diagnosis = "Sağlıklı — Rutin Kontrol",
            Treatment = "İç-dış parazit damlası uygulandı.",
            Notes = "Ateş 38.4°C, kalp ve solunum sesleri normal. 1 ay sonra kuduz aşısı hatırlatıldı."
        });

        await context.SaveChangesAsync();
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string fullName,
        string password,
        string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true
            };
            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Seed kullanıcısı oluşturulamadı ({email}): {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }
}
