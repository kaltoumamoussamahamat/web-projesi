using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using VetClinicApp.Models.Enums;

namespace VetClinicApp.Models.Entities;

public class Appointment
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Klinik")]
    public int ClinicId { get; set; }
    public Clinic? Clinic { get; set; }

    [Required]
    [Display(Name = "Evcil Hayvan")]
    public int PetId { get; set; }
    public Pet? Pet { get; set; }

    [Required]
    [Display(Name = "Veteriner Hekim")]
    public int VeterinarianId { get; set; }
    public Veterinarian? Veterinarian { get; set; }

    [Required]
    [Display(Name = "Hizmet")]
    public int ServiceId { get; set; }
    public Service? Service { get; set; }

    [Required]
    [Display(Name = "Randevu Tarihi")]
    public DateOnly AppointmentDate { get; set; }

    [Required]
    [Display(Name = "Başlangıç Saati")]
    public TimeOnly StartTime { get; set; }

    [Required]
    [Display(Name = "Bitiş Saati")]
    public TimeOnly EndTime { get; set; }

    [Display(Name = "Süre (Dakika)")]
    public int DurationMinutes { get; set; }

    [Column(TypeName = "numeric(10,2)")]
    [Display(Name = "Ücret (₺)")]
    public decimal Price { get; set; }

    [Display(Name = "Durum")]
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Bekliyor;

    [StringLength(500)]
    [Display(Name = "Hasta Sahibi Notu")]
    public string? OwnerNotes { get; set; }

    [StringLength(300)]
    [Display(Name = "Red / İptal Nedeni")]
    public string? RejectionReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ExaminationNote? ExaminationNote { get; set; }
}

public class ExaminationNote
{
    public int Id { get; set; }

    [Required]
    public int AppointmentId { get; set; }
    public Appointment? Appointment { get; set; }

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

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
