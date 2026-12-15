using System.ComponentModel.DataAnnotations;
using VetClinicApp.Models.Enums;

namespace VetClinicApp.Models.DTOs;

public class CreateAppointmentRequestDto
{
    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    public int PetId { get; set; }

    [Required(ErrorMessage = "Hizmet seçimi zorunludur.")]
    public int ServiceId { get; set; }

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")]
    public int VeterinarianId { get; set; }

    [Required(ErrorMessage = "Tarih zorunludur.")]
    public DateOnly AppointmentDate { get; set; }

    [Required(ErrorMessage = "Saat zorunludur.")]
    public TimeOnly StartTime { get; set; }

    [StringLength(500)]
    public string? OwnerNotes { get; set; }
}

public class AppointmentDto
{
    public int Id { get; set; }
    public int ClinicId { get; set; }
    public string ClinicName { get; set; } = string.Empty;
    public int PetId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public int VeterinarianId { get; set; }
    public string VeterinarianName { get; set; } = string.Empty;
    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public string AppointmentDate { get; set; } = string.Empty;
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public AppointmentStatus Status { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public string? OwnerNotes { get; set; }
    public string? RejectionReason { get; set; }
    public string? ExaminationDiagnosis { get; set; }
    public string? ExaminationTreatment { get; set; }
    public string? ExaminationNotes { get; set; }
}
