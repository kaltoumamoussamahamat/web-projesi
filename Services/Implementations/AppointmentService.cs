using Microsoft.EntityFrameworkCore;
using VetClinicApp.Data;
using VetClinicApp.Models.DTOs;
using VetClinicApp.Models.Entities;
using VetClinicApp.Models.Enums;
using VetClinicApp.Services.Interfaces;

namespace VetClinicApp.Services.Implementations;

public class AppointmentService : IAppointmentService
{
    private readonly ApplicationDbContext _context;

    public AppointmentService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ServiceResult<AppointmentDto>> CreateAppointmentAsync(
        string currentUserId,
        bool isAdmin,
        CreateAppointmentRequestDto request)
    {
        var pet = await _context.Pets
            .Include(p => p.Owner)
            .FirstOrDefaultAsync(p => p.Id == request.PetId);

        if (pet == null)
            return ServiceResult<AppointmentDto>.Fail("Evcil hayvan bulunamadı.", 404);

        if (!isAdmin && pet.OwnerId != currentUserId)
            return ServiceResult<AppointmentDto>.Fail("Başka bir üyeye ait evcil hayvan için randevu oluşturamazsınız.", 403);

        var service = await _context.Services
            .Include(s => s.Clinic)
            .FirstOrDefaultAsync(s => s.Id == request.ServiceId && s.IsActive);

        if (service == null || service.Clinic == null || !service.Clinic.IsActive)
            return ServiceResult<AppointmentDto>.Fail("Seçilen hizmet bulunamadı veya aktif değil.", 404);

        var vet = await _context.Veterinarians
            .Include(v => v.Availabilities)
            .Include(v => v.VeterinarianServices)
            .FirstOrDefaultAsync(v => v.Id == request.VeterinarianId && v.IsActive);

        if (vet == null)
            return ServiceResult<AppointmentDto>.Fail("Seçilen veteriner hekim bulunamadı veya aktif değil.", 404);

        if (vet.ClinicId != service.ClinicId)
            return ServiceResult<AppointmentDto>.Fail("Seçilen veteriner hekim bu hizmeti sunan klinikte görev yapmamaktadır.", 400);

        if (!vet.VeterinarianServices.Any(vs => vs.ServiceId == service.Id))
            return ServiceResult<AppointmentDto>.Fail($"{vet.FullName}, '{service.Name}' hizmetini vermemektedir.", 400);

        var endTime = request.StartTime.AddMinutes(service.DurationMinutes);

        var error = await CheckTimeAsync(
            service.Clinic, vet, pet.Id, request.AppointmentDate, request.StartTime, service.DurationMinutes);
        if (error != null)
            return error;

        var appointment = new Appointment
        {
            ClinicId = service.ClinicId,
            PetId = pet.Id,
            VeterinarianId = vet.Id,
            ServiceId = service.Id,
            AppointmentDate = request.AppointmentDate,
            StartTime = request.StartTime,
            EndTime = endTime,
            DurationMinutes = service.DurationMinutes,
            Price = service.Price,
            Status = AppointmentStatus.Bekliyor,
            OwnerNotes = request.OwnerNotes?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();

        var dto = MapToDto(appointment, service.Clinic.Name, pet.Name, pet.Owner?.FullName ?? string.Empty, vet.FullName, service.Name);
        return ServiceResult<AppointmentDto>.Ok(dto, 201);
    }

    public async Task<ServiceResult<AppointmentDto>> UpdateAppointmentAsync(
        int appointmentId,
        DateOnly date,
        TimeOnly startTime,
        string? ownerNotes,
        string currentUserId,
        bool isAdmin)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Clinic)
            .Include(a => a.Pet)!.ThenInclude(p => p!.Owner)
            .Include(a => a.Service)
            .Include(a => a.Veterinarian)!.ThenInclude(v => v!.Availabilities)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment == null)
            return ServiceResult<AppointmentDto>.Fail("Randevu bulunamadı.", 404);

        if (!isAdmin && appointment.Pet!.OwnerId != currentUserId)
            return ServiceResult<AppointmentDto>.Fail("Bu randevuyu düzenleme yetkiniz yok.", 403);

        if (appointment.Status != AppointmentStatus.Bekliyor)
            return ServiceResult<AppointmentDto>.Fail("Yalnızca 'Bekliyor' durumundaki randevular düzenlenebilir.", 400);

        if (ownerNotes?.Length > 500)
            return ServiceResult<AppointmentDto>.Fail("Not en fazla 500 karakter olabilir.", 400);

        var error = await CheckTimeAsync(
            appointment.Clinic!, appointment.Veterinarian!, appointment.PetId,
            date, startTime, appointment.DurationMinutes, appointment.Id);
        if (error != null)
            return error;

        appointment.AppointmentDate = date;
        appointment.StartTime = startTime;
        appointment.EndTime = startTime.AddMinutes(appointment.DurationMinutes);
        appointment.OwnerNotes = ownerNotes?.Trim();
        await _context.SaveChangesAsync();

        return ServiceResult<AppointmentDto>.Ok(MapToDto(
            appointment,
            appointment.Clinic!.Name,
            appointment.Pet!.Name,
            appointment.Pet.Owner?.FullName ?? string.Empty,
            appointment.Veterinarian!.FullName,
            appointment.Service!.Name));
    }

    // Randevu saati kuralları. Hem yeni randevu hem düzenleme bu metodu kullanır.
    // Saat uygunsa null, değilse nedenini anlatan hatayı döndürür.
    // appointmentId: düzenlemede randevunun kendisiyle çakışmış sayılmaması için.
    private async Task<ServiceResult<AppointmentDto>?> CheckTimeAsync(
        Clinic clinic,
        Veterinarian vet,
        int petId,
        DateOnly date,
        TimeOnly startTime,
        int durationMinutes,
        int appointmentId = 0)
    {
        // 1. Geçmiş bir zaman olamaz
        if (date.ToDateTime(startTime) <= DateTime.Now)
            return ServiceResult<AppointmentDto>.Fail("Geçmiş bir tarih veya saat için randevu alınamaz.", 400);

        // 2. Klinik açık olmalı (bitiş < başlangıç ise randevu gece yarısını aşıyor demektir)
        var endTime = startTime.AddMinutes(durationMinutes);
        if (endTime < startTime || startTime < clinic.OpeningTime || endTime > clinic.ClosingTime)
            return ServiceResult<AppointmentDto>.Fail(
                $"Seçilen saat, kliniğin çalışma saatleri ({clinic.OpeningTime:HH:mm} - {clinic.ClosingTime:HH:mm}) dışındadır.", 400);

        // 3. Hekim o gün ve saatte müsait olmalı
        var isAvailable = vet.IsActive && vet.Availabilities.Any(a =>
            a.DayOfWeek == date.DayOfWeek &&
            a.StartTime <= startTime &&
            a.EndTime >= endTime);

        if (!isAvailable)
            return ServiceResult<AppointmentDto>.Fail(
                $"{vet.FullName}, {date.DayOfWeek.ToTurkishDayName()} günü {startTime:HH:mm} - {endTime:HH:mm} aralığında müsait değildir.", 409);

        // 4. Hekimin veya hayvanın aynı saatte başka randevusu olmamalı
        // İki aralık çakışır: birinin başlangıcı diğerinin bitişinden önceyse (iki yönde de)
        var conflict = await _context.Appointments.FirstOrDefaultAsync(a =>
            a.Id != appointmentId &&
            (a.VeterinarianId == vet.Id || a.PetId == petId) &&
            a.AppointmentDate == date &&
            a.Status != AppointmentStatus.Reddedildi &&
            a.Status != AppointmentStatus.IptalEdildi &&
            a.StartTime < endTime &&
            startTime < a.EndTime);

        if (conflict != null)
        {
            var who = conflict.VeterinarianId == vet.Id ? vet.FullName : "Evcil hayvanınız";
            return ServiceResult<AppointmentDto>.Fail(
                $"Saat çakışması: {who} için {conflict.StartTime:HH:mm} - {conflict.EndTime:HH:mm} arasında başka bir randevu bulunmaktadır. Seçilen hizmet {durationMinutes} dakika sürmektedir.", 409);
        }

        return null;
    }

    public async Task<ServiceResult<AppointmentDto>> CreateAppointmentByPetNameAsync(
        string currentUserId,
        bool isAdmin,
        string petName,
        int serviceId,
        int veterinarianId,
        DateOnly date,
        TimeOnly startTime,
        string? ownerNotes = null)
    {
        if (string.IsNullOrWhiteSpace(petName))
            return ServiceResult<AppointmentDto>.Fail("Evcil hayvan adı boş olamaz.", 400);

        var normalized = petName.Trim().ToLower();
        var query = _context.Pets.AsNoTracking().Where(p => p.Name.ToLower() == normalized);

        if (!isAdmin)
        {
            query = query.Where(p => p.OwnerId == currentUserId);
        }

        var pet = await query.FirstOrDefaultAsync();
        if (pet == null)
        {
            return ServiceResult<AppointmentDto>.Fail(
                $"Hesabınıza kayıtlı '{petName}' isimli bir evcil hayvan bulunamadı.",
                404);
        }

        return await CreateAppointmentAsync(currentUserId, isAdmin, new CreateAppointmentRequestDto
        {
            PetId = pet.Id,
            ServiceId = serviceId,
            VeterinarianId = veterinarianId,
            AppointmentDate = date,
            StartTime = startTime,
            OwnerNotes = ownerNotes
        });
    }

    public async Task<List<AppointmentDto>> GetAppointmentsForUserAsync(
        string currentUserId,
        bool isAdmin,
        bool isVet,
        AppointmentStatus? statusFilter = null)
    {
        var query = _context.Appointments
            .AsNoTracking()
            .Include(a => a.Clinic)
            .Include(a => a.Pet)!.ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.Service)
            .Include(a => a.ExaminationNote)
            .AsQueryable();

        if (!isAdmin)
        {
            if (isVet)
            {
                query = query.Where(a => a.Veterinarian!.UserId == currentUserId || a.Pet!.OwnerId == currentUserId);
            }
            else
            {
                query = query.Where(a => a.Pet!.OwnerId == currentUserId);
            }
        }

        if (statusFilter.HasValue)
        {
            query = query.Where(a => a.Status == statusFilter.Value);
        }

        var list = await query
            .OrderByDescending(a => a.AppointmentDate)
            .ThenByDescending(a => a.StartTime)
            .ToListAsync();

        return list.Select(a => MapToDto(
            a,
            a.Clinic?.Name ?? string.Empty,
            a.Pet?.Name ?? string.Empty,
            a.Pet?.Owner?.FullName ?? string.Empty,
            a.Veterinarian?.FullName ?? string.Empty,
            a.Service?.Name ?? string.Empty)).ToList();
    }

    public async Task<ServiceResult<AppointmentDto>> UpdateStatusAsync(
        int appointmentId,
        AppointmentStatus newStatus,
        string currentUserId,
        bool isAdmin,
        bool isVet,
        string? reason = null)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Clinic)
            .Include(a => a.Pet)!.ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.Service)
            .Include(a => a.ExaminationNote)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment == null)
            return ServiceResult<AppointmentDto>.Fail("Randevu bulunamadı.", 404);

        var isOwner = appointment.Pet?.OwnerId == currentUserId;
        var isAssignedVet = isVet && appointment.Veterinarian?.UserId == currentUserId;

        if (newStatus == AppointmentStatus.IptalEdildi)
        {
            if (!isAdmin && !isOwner && !isAssignedVet)
                return ServiceResult<AppointmentDto>.Fail("Bu randevuyu iptal etme yetkiniz yok.", 403);
        }
        else
        {
            if (!isAdmin && !isAssignedVet)
                return ServiceResult<AppointmentDto>.Fail("Randevu onaylama, reddetme veya tamamlama yetkisi yalnızca Admin ve ilgili Veteriner hekime aittir.", 403);
        }

        // Onaylama ve reddetme yalnızca bekleyen randevuda, iptal ise bekleyen veya onaylanmış randevuda yapılır.
        var isPending = appointment.Status == AppointmentStatus.Bekliyor;
        var canCancel = isPending || appointment.Status == AppointmentStatus.Onaylandi;
        var isAllowed = newStatus == AppointmentStatus.IptalEdildi ? canCancel : isPending;

        if (!isAllowed)
            return ServiceResult<AppointmentDto>.Fail(
                $"'{appointment.Status.ToTurkishLabel()}' durumundaki randevu için bu işlem yapılamaz.", 400);

        appointment.Status = newStatus;
        if (!string.IsNullOrWhiteSpace(reason))
        {
            appointment.RejectionReason = reason.Trim();
        }

        await _context.SaveChangesAsync();

        return ServiceResult<AppointmentDto>.Ok(MapToDto(
            appointment,
            appointment.Clinic?.Name ?? string.Empty,
            appointment.Pet?.Name ?? string.Empty,
            appointment.Pet?.Owner?.FullName ?? string.Empty,
            appointment.Veterinarian?.FullName ?? string.Empty,
            appointment.Service?.Name ?? string.Empty));
    }

    public async Task<ServiceResult<AppointmentDto>> SaveExaminationNoteAsync(
        int appointmentId,
        string diagnosis,
        string? treatment,
        string notes,
        string currentUserId,
        bool isAdmin,
        bool isVet)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Clinic)
            .Include(a => a.Pet)!.ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.Service)
            .Include(a => a.ExaminationNote)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment == null)
            return ServiceResult<AppointmentDto>.Fail("Randevu bulunamadı.", 404);

        var isAssignedVet = isVet && appointment.Veterinarian?.UserId == currentUserId;
        if (!isAdmin && !isAssignedVet)
            return ServiceResult<AppointmentDto>.Fail("Bu randevuya muayene notu girme yetkiniz yok.", 403);

        if (appointment.Status == AppointmentStatus.Reddedildi || appointment.Status == AppointmentStatus.IptalEdildi)
            return ServiceResult<AppointmentDto>.Fail("Reddedilmiş veya iptal edilmiş randevulara muayene notu girilemez.", 400);

        if (appointment.ExaminationNote == null)
        {
            appointment.ExaminationNote = new ExaminationNote
            {
                AppointmentId = appointment.Id,
                Diagnosis = diagnosis.Trim(),
                Treatment = treatment?.Trim(),
                Notes = notes.Trim(),
                CreatedAt = DateTime.UtcNow
            };
        }
        else
        {
            appointment.ExaminationNote.Diagnosis = diagnosis.Trim();
            appointment.ExaminationNote.Treatment = treatment?.Trim();
            appointment.ExaminationNote.Notes = notes.Trim();
            appointment.ExaminationNote.UpdatedAt = DateTime.UtcNow;
        }

        appointment.Status = AppointmentStatus.Tamamlandi;
        await _context.SaveChangesAsync();

        return ServiceResult<AppointmentDto>.Ok(MapToDto(
            appointment,
            appointment.Clinic?.Name ?? string.Empty,
            appointment.Pet?.Name ?? string.Empty,
            appointment.Pet?.Owner?.FullName ?? string.Empty,
            appointment.Veterinarian?.FullName ?? string.Empty,
            appointment.Service?.Name ?? string.Empty));
    }

    private static AppointmentDto MapToDto(
        Appointment a,
        string clinicName,
        string petName,
        string ownerName,
        string vetName,
        string serviceName) => new()
    {
        Id = a.Id,
        ClinicId = a.ClinicId,
        ClinicName = clinicName,
        PetId = a.PetId,
        PetName = petName,
        OwnerName = ownerName,
        VeterinarianId = a.VeterinarianId,
        VeterinarianName = vetName,
        ServiceId = a.ServiceId,
        ServiceName = serviceName,
        AppointmentDate = a.AppointmentDate.ToString("yyyy-MM-dd"),
        StartTime = a.StartTime.ToString("HH:mm"),
        EndTime = a.EndTime.ToString("HH:mm"),
        DurationMinutes = a.DurationMinutes,
        Price = a.Price,
        Status = a.Status,
        StatusLabel = a.Status.ToTurkishLabel(),
        OwnerNotes = a.OwnerNotes,
        RejectionReason = a.RejectionReason,
        ExaminationDiagnosis = a.ExaminationNote?.Diagnosis,
        ExaminationTreatment = a.ExaminationNote?.Treatment,
        ExaminationNotes = a.ExaminationNote?.Notes
    };
}
