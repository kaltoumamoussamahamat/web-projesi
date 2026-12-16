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

        var today = DateOnly.FromDateTime(DateTime.Today);
        var nowTime = TimeOnly.FromDateTime(DateTime.Now);

        if (request.AppointmentDate < today || (request.AppointmentDate == today && request.StartTime <= nowTime))
            return ServiceResult<AppointmentDto>.Fail("Geçmiş bir tarih veya saat için randevu oluşturulamaz.", 400);

        var endSpan = request.StartTime.ToTimeSpan().Add(TimeSpan.FromMinutes(service.DurationMinutes));
        if (endSpan >= TimeSpan.FromHours(24))
            return ServiceResult<AppointmentDto>.Fail("Randevu bitiş saati gün sınırını aşmaktadır.", 400);

        var endTime = TimeOnly.FromTimeSpan(endSpan);

        if (request.StartTime < service.Clinic.OpeningTime || endTime > service.Clinic.ClosingTime)
        {
            return ServiceResult<AppointmentDto>.Fail(
                $"Seçilen saat ({request.StartTime:HH:mm} - {endTime:HH:mm}), kliniğin çalışma saatleri ({service.Clinic.OpeningTime:HH:mm} - {service.Clinic.ClosingTime:HH:mm}) dışındadır.",
                400);
        }

        var dayOfWeek = request.AppointmentDate.DayOfWeek;
        var fitsAvailability = vet.Availabilities.Any(a =>
            a.DayOfWeek == dayOfWeek &&
            a.StartTime <= request.StartTime &&
            a.EndTime >= endTime);

        if (!fitsAvailability)
        {
            return ServiceResult<AppointmentDto>.Fail(
                $"{vet.FullName}, {dayOfWeek.ToTurkishDayName()} günü {request.StartTime:HH:mm} - {endTime:HH:mm} ({service.DurationMinutes} dk) aralığında müsait değildir.",
                409);
        }

        var vetConflict = await _context.Appointments
            .AsNoTracking()
            .FirstOrDefaultAsync(a =>
                a.VeterinarianId == vet.Id &&
                a.AppointmentDate == request.AppointmentDate &&
                a.Status != AppointmentStatus.Reddedildi &&
                a.Status != AppointmentStatus.IptalEdildi &&
                a.StartTime < endTime &&
                request.StartTime < a.EndTime);

        if (vetConflict != null)
        {
            return ServiceResult<AppointmentDto>.Fail(
                $"Saat çakışması: {vet.FullName} için {vetConflict.StartTime:HH:mm} - {vetConflict.EndTime:HH:mm} arasında başka bir randevu bulunmaktadır. '{service.Name}' hizmeti {service.DurationMinutes} dakika sürmektedir.",
                409);
        }

        var petConflict = await _context.Appointments
            .AsNoTracking()
            .FirstOrDefaultAsync(a =>
                a.PetId == pet.Id &&
                a.AppointmentDate == request.AppointmentDate &&
                a.Status != AppointmentStatus.Reddedildi &&
                a.Status != AppointmentStatus.IptalEdildi &&
                a.StartTime < endTime &&
                request.StartTime < a.EndTime);

        if (petConflict != null)
        {
            return ServiceResult<AppointmentDto>.Fail(
                $"{pet.Name} için {petConflict.StartTime:HH:mm} - {petConflict.EndTime:HH:mm} arasında zaten aktif bir randevu bulunmaktadır.",
                409);
        }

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
