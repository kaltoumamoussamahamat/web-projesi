using Microsoft.EntityFrameworkCore;
using VetClinicApp.Data;
using VetClinicApp.Models.DTOs;
using VetClinicApp.Models.Entities;
using VetClinicApp.Services.Interfaces;

namespace VetClinicApp.Services.Implementations;

public class VaccinationService : IVaccinationService
{
    private readonly ApplicationDbContext _context;

    public VaccinationService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ServiceResult<PetVaccinationScheduleDto>> GetScheduleByPetIdAsync(
        int petId,
        string currentUserId,
        bool isAdmin,
        bool isVet)
    {
        var pet = await _context.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .Include(p => p.VaccinationRecords)
                .ThenInclude(vr => vr.Veterinarian)
            .FirstOrDefaultAsync(p => p.Id == petId);

        if (pet == null)
            return ServiceResult<PetVaccinationScheduleDto>.Fail("Evcil hayvan bulunamadı.", 404);

        if (!isAdmin && !isVet && pet.OwnerId != currentUserId)
            return ServiceResult<PetVaccinationScheduleDto>.Fail("Başka bir üyeye ait evcil hayvanın aşı kayıtlarına erişemezsiniz.", 403);

        return ServiceResult<PetVaccinationScheduleDto>.Ok(BuildScheduleDto(pet));
    }

    public async Task<ServiceResult<PetVaccinationScheduleDto>> GetScheduleByPetNameAsync(
        string petName,
        string currentUserId,
        bool isAdmin,
        bool isVet)
    {
        if (string.IsNullOrWhiteSpace(petName))
            return ServiceResult<PetVaccinationScheduleDto>.Fail("Evcil hayvan adı belirtilmelidir.", 400);

        var normalized = petName.Trim().ToLower();

        var query = _context.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .Include(p => p.VaccinationRecords)
                .ThenInclude(vr => vr.Veterinarian)
            .Where(p => p.Name.ToLower() == normalized);

        // MCP ve API güvenliği: Admin/Veteriner değilse sadece kendi hayvanı döner.
        if (!isAdmin && !isVet)
        {
            query = query.Where(p => p.OwnerId == currentUserId);
        }

        var pet = await query.FirstOrDefaultAsync();
        if (pet == null)
            return ServiceResult<PetVaccinationScheduleDto>.Fail($"Hesabınıza kayıtlı '{petName}' isimli evcil hayvan bulunamadı.", 404);

        return ServiceResult<PetVaccinationScheduleDto>.Ok(BuildScheduleDto(pet));
    }

    private static PetVaccinationScheduleDto BuildScheduleDto(Pet pet)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);

        var allItems = pet.VaccinationRecords
            .OrderByDescending(v => v.DateAdministered)
            .Select(v =>
            {
                int? daysUntil = v.NextDueDate.HasValue
                    ? v.NextDueDate.Value.DayNumber - today.DayNumber
                    : null;

                return new VaccinationItemDto
                {
                    Id = v.Id,
                    VaccineName = v.VaccineName,
                    DateAdministered = v.DateAdministered.ToString("yyyy-MM-dd"),
                    NextDueDate = v.NextDueDate?.ToString("yyyy-MM-dd"),
                    VeterinarianName = v.Veterinarian?.FullName,
                    Notes = v.Notes,
                    IsUpcoming = v.NextDueDate.HasValue && v.NextDueDate.Value >= today,
                    DaysUntilNextDose = daysUntil
                };
            })
            .ToList();

        return new PetVaccinationScheduleDto
        {
            PetId = pet.Id,
            PetName = pet.Name,
            Species = pet.Species,
            Breed = pet.Breed,
            OwnerName = pet.Owner?.FullName ?? string.Empty,
            PastVaccinations = allItems,
            UpcomingVaccinations = allItems
                .Where(i => i.IsUpcoming)
                .OrderBy(i => i.DaysUntilNextDose)
                .ToList()
        };
    }
}
