using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinicApp.Data;
using VetClinicApp.Models.DTOs;
using VetClinicApp.Security;
using VetClinicApp.Services.Interfaces;

namespace VetClinicApp.Controllers.Api;

[ApiController]
[Route("api/reports")]
[Authorize(Policy = McpApiKeyHelper.PolicyName, Roles = $"{RoleNames.Admin},{RoleNames.Veteriner}")]
public class ReportsApiController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsApiController(IReportService reportService)
    {
        _reportService = reportService;
    }

    /// <summary>
    /// Hizmet türüne göre randevu sayısı ve ciro raporunu LINQ GroupBy ile hesaplayıp DTO döndürür.
    /// </summary>
    [HttpGet("services")]
    [ProducesResponseType(typeof(ReportSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetServiceReport(
        [FromQuery] int? clinicId,
        [FromQuery] string? from,
        [FromQuery] string? to)
    {
        DateOnly? fromDate = null;
        DateOnly? toDate = null;

        if (!string.IsNullOrWhiteSpace(from))
        {
            if (!DateOnly.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                return BadRequest(new { error = "'from' parametresi YYYY-AA-GG formatında olmalıdır." });
            fromDate = parsed;
        }

        if (!string.IsNullOrWhiteSpace(to))
        {
            if (!DateOnly.TryParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                return BadRequest(new { error = "'to' parametresi YYYY-AA-GG formatında olmalıdır." });
            toDate = parsed;
        }

        if (fromDate.HasValue && toDate.HasValue && toDate < fromDate)
            return BadRequest(new { error = "Bitiş tarihi başlangıç tarihinden önce olamaz." });

        var report = await _reportService.GetServiceRevenueReportAsync(clinicId, fromDate, toDate);
        return Ok(report);
    }
}
