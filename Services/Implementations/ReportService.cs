using Microsoft.EntityFrameworkCore;
using VetClinicApp.Data;
using VetClinicApp.Models.DTOs;
using VetClinicApp.Models.Enums;
using VetClinicApp.Services.Interfaces;

namespace VetClinicApp.Services.Implementations;

public class ReportService : IReportService
{
    private readonly ApplicationDbContext _context;

    public ReportService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ReportSummaryDto> GetServiceRevenueReportAsync(int? clinicId = null, DateOnly? from = null, DateOnly? to = null)
    {
        var query = _context.Appointments
            .AsNoTracking()
            .Include(a => a.Service)
            .Include(a => a.Clinic)
            .AsQueryable();

        if (clinicId.HasValue)
            query = query.Where(a => a.ClinicId == clinicId.Value);

        if (from.HasValue)
            query = query.Where(a => a.AppointmentDate >= from.Value);

        if (to.HasValue)
            query = query.Where(a => a.AppointmentDate <= to.Value);

        var grouped = await query
            .GroupBy(a => new
            {
                a.ServiceId,
                ServiceName = a.Service!.Name,
                ClinicName = a.Clinic!.Name
            })
            .Select(g => new ServiceReportItemDto
            {
                ServiceId = g.Key.ServiceId,
                ServiceName = g.Key.ServiceName,
                ClinicName = g.Key.ClinicName,
                TotalAppointments = g.Count(),
                ApprovedOrCompletedCount = g.Count(a => a.Status == AppointmentStatus.Onaylandi || a.Status == AppointmentStatus.Tamamlandi),
                PendingCount = g.Count(a => a.Status == AppointmentStatus.Bekliyor),
                RejectedOrCancelledCount = g.Count(a => a.Status == AppointmentStatus.Reddedildi || a.Status == AppointmentStatus.IptalEdildi),
                RealizedRevenue = g
                    .Where(a => a.Status == AppointmentStatus.Tamamlandi)
                    .Sum(a => a.Price),
                ProjectedRevenue = g
                    .Where(a => a.Status == AppointmentStatus.Onaylandi || a.Status == AppointmentStatus.Tamamlandi)
                    .Sum(a => a.Price)
            })
            .OrderByDescending(x => x.ProjectedRevenue)
            .ThenByDescending(x => x.TotalAppointments)
            .ToListAsync();

        return new ReportSummaryDto
        {
            FromDate = from,
            ToDate = to,
            TotalAppointments = grouped.Sum(i => i.TotalAppointments),
            TotalRealizedRevenue = grouped.Sum(i => i.RealizedRevenue),
            TotalProjectedRevenue = grouped.Sum(i => i.ProjectedRevenue),
            Items = grouped
        };
    }
}
