namespace VetClinicApp.Models.Enums;

public enum AppointmentStatus
{
    Bekliyor = 0,
    Onaylandi = 1,
    Reddedildi = 2,
    Tamamlandi = 3,
    IptalEdildi = 4
}

public static class AppointmentStatusExtensions
{
    public static string ToTurkishLabel(this AppointmentStatus status) => status switch
    {
        AppointmentStatus.Bekliyor => "Bekliyor",
        AppointmentStatus.Onaylandi => "Onaylandı",
        AppointmentStatus.Reddedildi => "Reddedildi",
        AppointmentStatus.Tamamlandi => "Tamamlandı",
        AppointmentStatus.IptalEdildi => "İptal Edildi",
        _ => status.ToString()
    };

    public static string ToBadgeClass(this AppointmentStatus status) => status switch
    {
        AppointmentStatus.Bekliyor => "bg-warning text-dark",
        AppointmentStatus.Onaylandi => "bg-success",
        AppointmentStatus.Reddedildi => "bg-danger",
        AppointmentStatus.Tamamlandi => "bg-primary",
        AppointmentStatus.IptalEdildi => "bg-secondary",
        _ => "bg-secondary"
    };

    public static string ToTurkishDayName(this DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Pazartesi",
        DayOfWeek.Tuesday => "Salı",
        DayOfWeek.Wednesday => "Çarşamba",
        DayOfWeek.Thursday => "Perşembe",
        DayOfWeek.Friday => "Cuma",
        DayOfWeek.Saturday => "Cumartesi",
        DayOfWeek.Sunday => "Pazar",
        _ => day.ToString()
    };
}
