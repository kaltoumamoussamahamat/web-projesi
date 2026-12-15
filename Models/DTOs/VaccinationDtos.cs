namespace VetClinicApp.Models.DTOs;

public class VaccinationItemDto
{
    public int Id { get; set; }
    public string VaccineName { get; set; } = string.Empty;
    public string DateAdministered { get; set; } = string.Empty;
    public string? NextDueDate { get; set; }
    public string? VeterinarianName { get; set; }
    public string? Notes { get; set; }
    public bool IsUpcoming { get; set; }
    public int? DaysUntilNextDose { get; set; }
}

public class PetVaccinationScheduleDto
{
    public int PetId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public string Breed { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public List<VaccinationItemDto> PastVaccinations { get; set; } = new();
    public List<VaccinationItemDto> UpcomingVaccinations { get; set; } = new();
}
