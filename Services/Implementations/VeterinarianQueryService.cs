using Microsoft.EntityFrameworkCore;
using VetClinicApp.Data;
using VetClinicApp.Models.DTOs;
using VetClinicApp.Models.Enums;
using VetClinicApp.Services.Interfaces;

namespace VetClinicApp.Services.Implementations;

public class VeterinarianQueryService : IVeterinarianQueryService
{
    private readonly ApplicationDbContext _context;

    public VeterinarianQueryService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<VeterinarianDto>> GetAllVeterinariansAsync(int? clinicId = null, string? specialization = null)
    {
        var query = _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.Service)
            .Include(v => v.Availabilities)
            .Where(v => v.IsActive);

        if (clinicId.HasValue)
        {
            query = query.Where(v => v.ClinicId == clinicId.Value);
        }

        if (!string.IsNullOrWhiteSpace(specialization))
        {
            var term = specialization.Trim().ToLower();
            query = query.Where(v => v.Specialization.ToLower().Contains(term));
        }

        var vets = await query
            .OrderBy(v => v.Clinic!.Name)
            .ThenBy(v => v.FullName)
            .ToListAsync();

        return vets.Select(v => new VeterinarianDto
        {
            Id = v.Id,
            FullName = v.FullName,
            Specialization = v.Specialization,
            ClinicId = v.ClinicId,
            ClinicName = v.Clinic?.Name ?? string.Empty,
            Phone = v.Phone,
            Bio = v.Bio,
            Services = v.VeterinarianServices
                .Where(vs => vs.Service != null && vs.Service.IsActive)
                .Select(vs => vs.Service!.Name)
                .OrderBy(n => n)
                .ToList(),
            Availabilities = v.Availabilities
                .OrderBy(a => a.DayOfWeek)
                .ThenBy(a => a.StartTime)
                .Select(a => new VeterinarianAvailabilityDto
                {
                    DayOfWeek = (int)a.DayOfWeek,
                    DayName = a.DayOfWeek.ToTurkishDayName(),
                    StartTime = a.StartTime.ToString("HH:mm"),
                    EndTime = a.EndTime.ToString("HH:mm")
                })
                .ToList()
        }).ToList();
    }

    public async Task<ServiceResult<List<AvailableVetSlotsDto>>> GetAvailableSlotsAsync(int serviceId, DateOnly date, int? clinicId = null)
    {
        var service = await _context.Services
            .AsNoTracking()
            .Include(s => s.Clinic)
            .FirstOrDefaultAsync(s => s.Id == serviceId && s.IsActive);

        if (service == null || service.Clinic == null || !service.Clinic.IsActive)
        {
            return ServiceResult<List<AvailableVetSlotsDto>>.Fail("Seçilen hizmet bulunamadı veya aktif değil.", 404);
        }

        if (clinicId.HasValue && service.ClinicId != clinicId.Value)
        {
            return ServiceResult<List<AvailableVetSlotsDto>>.Fail("Seçilen hizmet belirtilen kliniğe ait değil.", 400);
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        if (date < today)
        {
            return ServiceResult<List<AvailableVetSlotsDto>>.Fail("Geçmiş bir tarih için uygun saat sorgulanamaz.", 400);
        }

        var dayOfWeek = date.DayOfWeek;
        var nowTime = TimeOnly.FromDateTime(DateTime.Now);

        var vets = await _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.Availabilities)
            .Where(v => v.IsActive
                        && v.ClinicId == service.ClinicId
                        && v.VeterinarianServices.Any(vs => vs.ServiceId == service.Id))
            .OrderBy(v => v.FullName)
            .ToListAsync();

        var vetIds = vets.Select(v => v.Id).ToList();

        var existingAppointments = await _context.Appointments
            .AsNoTracking()
            .Where(a => vetIds.Contains(a.VeterinarianId)
                        && a.AppointmentDate == date
                        && a.Status != AppointmentStatus.Reddedildi
                        && a.Status != AppointmentStatus.IptalEdildi)
            .Select(a => new { a.VeterinarianId, a.StartTime, a.EndTime })
            .ToListAsync();

        var results = new List<AvailableVetSlotsDto>();
        const int stepMinutes = 30;

        foreach (var vet in vets)
        {
            var dayAvailabilities = vet.Availabilities
                .Where(a => a.DayOfWeek == dayOfWeek)
                .OrderBy(a => a.StartTime)
                .ToList();

            if (dayAvailabilities.Count == 0)
                continue;

            var vetBooked = existingAppointments
                .Where(a => a.VeterinarianId == vet.Id)
                .ToList();

            var freeSlots = new List<string>();

            foreach (var avail in dayAvailabilities)
            {
                var windowStart = avail.StartTime > service.Clinic.OpeningTime ? avail.StartTime : service.Clinic.OpeningTime;
                var windowEnd = avail.EndTime < service.Clinic.ClosingTime ? avail.EndTime : service.Clinic.ClosingTime;

                var cursor = windowStart;
                while (true)
                {
                    var endTimeSpan = cursor.ToTimeSpan().Add(TimeSpan.FromMinutes(service.DurationMinutes));
                    if (endTimeSpan > windowEnd.ToTimeSpan())
                        break;

                    var slotEnd = TimeOnly.FromTimeSpan(endTimeSpan);

                    var isPastToday = date == today && cursor <= nowTime;
                    var hasConflict = vetBooked.Any(b => b.StartTime < slotEnd && cursor < b.EndTime);

                    if (!isPastToday && !hasConflict)
                    {
                        freeSlots.Add(cursor.ToString("HH:mm"));
                    }

                    var nextCursorSpan = cursor.ToTimeSpan().Add(TimeSpan.FromMinutes(stepMinutes));
                    if (nextCursorSpan >= TimeSpan.FromHours(24))
                        break;

                    cursor = TimeOnly.FromTimeSpan(nextCursorSpan);
                }
            }

            if (freeSlots.Count > 0)
            {
                results.Add(new AvailableVetSlotsDto
                {
                    VeterinarianId = vet.Id,
                    VeterinarianName = vet.FullName,
                    Specialization = vet.Specialization,
                    ClinicId = service.ClinicId,
                    ClinicName = service.Clinic.Name,
                    ServiceId = service.Id,
                    ServiceName = service.Name,
                    DurationMinutes = service.DurationMinutes,
                    Price = service.Price,
                    Date = date.ToString("yyyy-MM-dd"),
                    AvailableSlots = freeSlots
                });
            }
        }

        return ServiceResult<List<AvailableVetSlotsDto>>.Ok(results);
    }
}
