using System.ComponentModel.DataAnnotations;

namespace VetClinicApp.Models.Entities;

public class Clinic
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik adı zorunludur.")]
    [StringLength(120, ErrorMessage = "Klinik adı en fazla 120 karakter olabilir.")]
    [Display(Name = "Klinik Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Adres zorunludur.")]
    [StringLength(300, ErrorMessage = "Adres en fazla 300 karakter olabilir.")]
    [Display(Name = "Adres")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Telefon zorunludur.")]
    [StringLength(30)]
    [Display(Name = "Telefon")]
    public string Phone { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [StringLength(120)]
    [Display(Name = "E-Posta")]
    public string? Email { get; set; }

    [Required]
    [Display(Name = "Açılış Saati")]
    public TimeOnly OpeningTime { get; set; } = new(9, 0);

    [Required]
    [Display(Name = "Kapanış Saati")]
    public TimeOnly ClosingTime { get; set; } = new(18, 0);

    [Required(ErrorMessage = "Çalışma günleri zorunludur.")]
    [StringLength(100)]
    [Display(Name = "Çalışma Günleri")]
    public string WorkingDays { get; set; } = "Pazartesi - Cumartesi";

    [Display(Name = "Aktif mi?")]
    public bool IsActive { get; set; } = true;

    public ICollection<Service> Services { get; set; } = new List<Service>();
    public ICollection<Veterinarian> Veterinarians { get; set; } = new List<Veterinarian>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
