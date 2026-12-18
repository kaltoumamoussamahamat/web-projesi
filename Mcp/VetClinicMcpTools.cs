using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VetClinicApp.Data;
using VetClinicApp.Models.Enums;
using VetClinicApp.Services.Interfaces;

namespace VetClinicApp.Mcp;

[McpServerToolType]
public class VetClinicMcpTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,   // Türkçe harfler \u0131 gibi değil, olduğu gibi yazılsın
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IHttpContextAccessor _httpContextAccessor;

    public VetClinicMcpTools(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private (string? UserId, bool IsAdmin, bool IsVet, IServiceProvider Services) GetCurrentContext()
    {
        var httpContext = _httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException("HTTP bağlamı bulunamadı.");

        var user = httpContext.User;
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var isAdmin = user.IsInRole(RoleNames.Admin);
        var isVet = user.IsInRole(RoleNames.Veteriner);

        return (userId, isAdmin, isVet, httpContext.RequestServices);
    }

    [McpServerTool(Name = "hizmet_listesi")]
    [Description("Kliniklerin sunduğu aktif veteriner hizmetlerini (hizmetId, klinik, süre, ücret) listeler.")]
    public async Task<string> HizmetListesiAsync(
        [Description("Opsiyonel klinik ID filtresi.")] int? klinikId = null)
    {
        var (userId, _, _, services) = GetCurrentContext();
        if (string.IsNullOrEmpty(userId))
            return JsonSerializer.Serialize(new { hata = "Yetkilendirme gereklidir." }, JsonOptions);

        var db = services.GetRequiredService<ApplicationDbContext>();
        var query = db.Services
            .AsNoTracking()
            .Include(s => s.Clinic)
            .Where(s => s.IsActive && s.Clinic != null && s.Clinic.IsActive);

        if (klinikId.HasValue)
            query = query.Where(s => s.ClinicId == klinikId.Value);

        var list = await query
            .OrderBy(s => s.Clinic!.Name)
            .ThenBy(s => s.Name)
            .Select(s => new
            {
                hizmetId = s.Id,
                hizmetAdi = s.Name,
                klinikId = s.ClinicId,
                klinikAdi = s.Clinic!.Name,
                sureDakika = s.DurationMinutes,
                ucretTL = s.Price
            })
            .ToListAsync();

        return JsonSerializer.Serialize(new { toplam = list.Count, hizmetler = list }, JsonOptions);
    }

    [McpServerTool(Name = "uygun_saatler")]
    [Description("Belirli bir tarih ve hizmet için boş olan veteriner hekimleri ve uygun randevu saatlerini listeler.")]
    public async Task<string> UygunSaatlerAsync(
        [Description("Hizmet ID değeri (ör. hizmet_listesi aracından alınabilir).")] int hizmetId,
        [Description("Randevu tarihi (YYYY-AA-GG formatında, ör. 2026-12-15).")] string tarih,
        [Description("Opsiyonel klinik ID değeri.")] int? klinikId = null)
    {
        var (userId, _, _, services) = GetCurrentContext();
        if (string.IsNullOrEmpty(userId))
            return JsonSerializer.Serialize(new { hata = "Yetkilendirme gereklidir." }, JsonOptions);

        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            return JsonSerializer.Serialize(new
            {
                hata = "Geçersiz tarih formatı. Lütfen YYYY-AA-GG formatında gönderin (ör. 2026-12-15)."
            }, JsonOptions);
        }

        var vetQueryService = services.GetRequiredService<IVeterinarianQueryService>();
        var result = await vetQueryService.GetAvailableSlotsAsync(hizmetId, parsedDate, klinikId);

        if (!result.Succeeded)
            return JsonSerializer.Serialize(new { hata = result.ErrorMessage }, JsonOptions);

        return JsonSerializer.Serialize(new
        {
            tarih,
            hizmetId,
            uygunHekimSayisi = result.Data!.Count,
            uygunHekimler = result.Data
        }, JsonOptions);
    }

    [McpServerTool(Name = "asi_takvimi")]
    [Description("Giriş yapmış kullanıcının belirtilen evcil hayvanının geçmiş ve yaklaşan aşı takvimini döner.")]
    public async Task<string> AsiTakvimiAsync(
        [Description("Evcil hayvanın adı (ör. Pamuk).")] string hayvanAdi)
    {
        var (userId, isAdmin, isVet, services) = GetCurrentContext();
        if (string.IsNullOrEmpty(userId))
            return JsonSerializer.Serialize(new { hata = "Yetkilendirme gereklidir." }, JsonOptions);

        var vaccinationService = services.GetRequiredService<IVaccinationService>();
        var result = await vaccinationService.GetScheduleByPetNameAsync(hayvanAdi, userId, isAdmin, isVet);

        if (!result.Succeeded)
            return JsonSerializer.Serialize(new { hata = result.ErrorMessage }, JsonOptions);

        return JsonSerializer.Serialize(result.Data, JsonOptions);
    }

    [McpServerTool(Name = "randevu_olustur")]
    [Description("Belirtilen evcil hayvan için 'Bekliyor' durumunda yeni randevu oluşturur; saat veya müsaitlik çakışması varsa nedenini açıklar.")]
    public async Task<string> RandevuOlusturAsync(
        [Description("Evcil hayvanın adı (ör. Pamuk).")] string hayvanAdi,
        [Description("Hizmet ID değeri.")] int hizmetId,
        [Description("Veteriner hekim ID değeri.")] int veterinerId,
        [Description("Randevu tarihi (YYYY-AA-GG formatında).")] string tarih,
        [Description("Başlangıç saati (SS:DD formatında, ör. 14:00).")] string saat,
        [Description("Opsiyonel hasta sahibi notu.")] string? notlar = null)
    {
        var (userId, isAdmin, _, services) = GetCurrentContext();
        if (string.IsNullOrEmpty(userId))
            return JsonSerializer.Serialize(new { hata = "Yetkilendirme gereklidir." }, JsonOptions);

        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            return JsonSerializer.Serialize(new { hata = "Geçersiz tarih formatı. YYYY-AA-GG kullanın." }, JsonOptions);

        if (!TimeOnly.TryParseExact(saat, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedTime))
            return JsonSerializer.Serialize(new { hata = "Geçersiz saat formatı. SS:DD (ör. 10:30) kullanın." }, JsonOptions);

        var appointmentService = services.GetRequiredService<IAppointmentService>();
        var result = await appointmentService.CreateAppointmentByPetNameAsync(
            userId, isAdmin, hayvanAdi, hizmetId, veterinerId, parsedDate, parsedTime, notlar);

        if (!result.Succeeded)
            return JsonSerializer.Serialize(new { basarili = false, hata = result.ErrorMessage }, JsonOptions);

        return JsonSerializer.Serialize(new
        {
            basarili = true,
            mesaj = "Randevunuz 'Bekliyor' durumunda oluşturuldu.",
            randevu = result.Data
        }, JsonOptions);
    }

    [McpServerTool(Name = "randevularim")]
    [Description("Giriş yapmış kullanıcının kendi randevularını listeler.")]
    public async Task<string> RandevularimAsync(
        [Description("Opsiyonel durum filtresi: Bekliyor, Onaylandi, Reddedildi, Tamamlandi, IptalEdildi.")] string? durum = null)
    {
        var (userId, isAdmin, isVet, services) = GetCurrentContext();
        if (string.IsNullOrEmpty(userId))
            return JsonSerializer.Serialize(new { hata = "Yetkilendirme gereklidir." }, JsonOptions);

        AppointmentStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(durum))
        {
            if (Enum.TryParse<AppointmentStatus>(durum.Trim(), ignoreCase: true, out var status))
            {
                parsedStatus = status;
            }
            else
            {
                return JsonSerializer.Serialize(new
                {
                    hata = "Geçersiz durum değeri. Kullanılabilir değerler: Bekliyor, Onaylandi, Reddedildi, Tamamlandi, IptalEdildi."
                }, JsonOptions);
            }
        }

        var appointmentService = services.GetRequiredService<IAppointmentService>();
        var list = await appointmentService.GetAppointmentsForUserAsync(userId, isAdmin, isVet, parsedStatus);

        return JsonSerializer.Serialize(new
        {
            toplam = list.Count,
            randevular = list
        }, JsonOptions);
    }
}
