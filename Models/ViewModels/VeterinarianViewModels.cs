using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetClinicApp.Models.ViewModels;

public class VeterinarianFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik seçimi zorunludur.")]
    [Display(Name = "Klinik")]
    public int ClinicId { get; set; }

    [Required(ErrorMessage = "Hekim adı soyadı zorunludur.")]
    [StringLength(120)]
    [Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Uzmanlık alanı zorunludur.")]
    [StringLength(150)]
    [Display(Name = "Uzmanlık Alanı")]
    public string Specialization { get; set; } = string.Empty;

    [StringLength(30)]
    [Display(Name = "Telefon")]
    public string? Phone { get; set; }

    [StringLength(1000)]
    [Display(Name = "Hakkında")]
    public string? Bio { get; set; }

    [Display(Name = "Aktif mi?")]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Bağlı Kullanıcı Hesabı (Veteriner Girişi İçin)")]
    public string? UserId { get; set; }

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta giriniz.")]
    [Display(Name = "Yeni Veteriner Hesabı E-Posta (Opsiyonel)")]
    public string? NewAccountEmail { get; set; }

    [StringLength(100, MinimumLength = 4, ErrorMessage = "Şifre en az 4 karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Yeni Veteriner Hesabı Şifre")]
    public string? NewAccountPassword { get; set; }

    [Display(Name = "Verebildiği Hizmetler")]
    public List<int> SelectedServiceIds { get; set; } = new();

    public List<SelectListItem> Clinics { get; set; } = new();
    public List<SelectListItem> AvailableServices { get; set; } = new();
    public List<SelectListItem> VetUsers { get; set; } = new();
}

public class AvailabilityFormViewModel
{
    public int VeterinarianId { get; set; }
    public string VeterinarianName { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Gün")]
    public DayOfWeek DayOfWeek { get; set; }

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    [Display(Name = "Başlangıç Saati")]
    public TimeOnly StartTime { get; set; } = new(9, 0);

    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    [Display(Name = "Bitiş Saati")]
    public TimeOnly EndTime { get; set; } = new(17, 0);
}
