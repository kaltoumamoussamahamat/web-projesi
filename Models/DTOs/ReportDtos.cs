namespace VetClinicApp.Models.DTOs;

public class ServiceReportItemDto
{
    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public string ClinicName { get; set; } = string.Empty;
    public int TotalAppointments { get; set; }
    public int ApprovedOrCompletedCount { get; set; }
    public int PendingCount { get; set; }
    public int RejectedOrCancelledCount { get; set; }
    public decimal RealizedRevenue { get; set; }
    public decimal ProjectedRevenue { get; set; }
}

public class ReportSummaryDto
{
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public int TotalAppointments { get; set; }
    public decimal TotalRealizedRevenue { get; set; }
    public decimal TotalProjectedRevenue { get; set; }
    public List<ServiceReportItemDto> Items { get; set; } = new();
}
