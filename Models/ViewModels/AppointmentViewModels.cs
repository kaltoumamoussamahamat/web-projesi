using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetClinicApp.Models.DTOs;

namespace VetClinicApp.Models.ViewModels;

public class BookAppointmentViewModel
{
    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    [Display(Name = "Evcil Hayvan")]
    public int PetId { get; set; }

    [Display(Name = "Klinik Filtresi")]
    public int? ClinicId { get; set; }

    [Required(ErrorMessage = "Hizmet seçimi zorunludur.")]
    [Display(Name = "Hizmet")]
    public int ServiceId { get; set; }

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")]
    [Display(Name = "Veteriner Hekim")]
    public int VeterinarianId { get; set; }

    [Required(ErrorMessage = "Randevu tarihi zorunludur.")]
    [DataType(DataType.Date)]
    [Display(Name = "Randevu Tarihi")]
    public DateOnly AppointmentDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(1));

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    [Display(Name = "Başlangıç Saati")]
    public TimeOnly StartTime { get; set; } = new(10, 0);

    [StringLength(500)]
    [Display(Name = "Notunuz (Opsiyonel)")]
    public string? OwnerNotes { get; set; }

    public List<SelectListItem> Pets { get; set; } = new();
    public List<SelectListItem> Clinics { get; set; } = new();
    public List<SelectListItem> Services { get; set; } = new();
    public List<SelectListItem> Veterinarians { get; set; } = new();
}

public class ExaminationNoteViewModel
{
    public int AppointmentId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string ServiceName { get; set; } = string.Empty;
    public string AppointmentDateText { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tanı bilgisi zorunludur.")]
    [StringLength(200)]
    [Display(Name = "Tanı")]
    public string Diagnosis { get; set; } = string.Empty;

    [StringLength(500)]
    [Display(Name = "Uygulanan Tedavi / Reçete")]
    public string? Treatment { get; set; }

    [Required(ErrorMessage = "Muayene notu zorunludur.")]
    [StringLength(1500)]
    [Display(Name = "Muayene Notu")]
    public string Notes { get; set; } = string.Empty;
}

public class AdminDashboardViewModel
{
    public int TotalClinics { get; set; }
    public int TotalServices { get; set; }
    public int TotalVeterinarians { get; set; }
    public int TotalMembers { get; set; }
    public int TotalPets { get; set; }
    public int TotalAppointments { get; set; }
    public int PendingAppointments { get; set; }
    public ReportSummaryDto InitialReport { get; set; } = new();
    public List<SelectListItem> Clinics { get; set; } = new();
}
