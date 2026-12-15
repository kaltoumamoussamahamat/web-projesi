using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using VetClinicApp.Models.DTOs;
using VetClinicApp.Services.Interfaces;

namespace VetClinicApp.Controllers.Api;

[ApiController]
[Route("api/veterinarians")]
public class VeterinariansApiController : ControllerBase
{
    private readonly IVeterinarianQueryService _vetQueryService;

    public VeterinariansApiController(IVeterinarianQueryService vetQueryService)
    {
        _vetQueryService = vetQueryService;
    }

    /// <summary>
    /// Tüm aktif veteriner hekimleri klinik veya uzmanlık alanına göre LINQ ile filtreleyip DTO döndürür.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(List<VeterinarianDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<VeterinarianDto>>> GetAll([FromQuery] int? clinicId, [FromQuery] string? specialization)
    {
        var vets = await _vetQueryService.GetAllVeterinariansAsync(clinicId, specialization);
        return Ok(vets);
    }

    /// <summary>
    /// Belirli bir tarih ve hizmet için müsait veteriner hekimleri ve boş saat dilimlerini döndürür.
    /// </summary>
    [HttpGet("available")]
    [ProducesResponseType(typeof(List<AvailableVetSlotsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAvailable(
        [FromQuery] int serviceId,
        [FromQuery] string date,
        [FromQuery] int? clinicId)
    {
        if (serviceId <= 0)
            return BadRequest(new { error = "Geçerli bir serviceId parametresi zorunludur." });

        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            return BadRequest(new { error = "Tarih formatı YYYY-AA-GG olmalıdır (ör. 2026-12-15)." });

        var result = await _vetQueryService.GetAvailableSlotsAsync(serviceId, parsedDate, clinicId);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { error = result.ErrorMessage });

        return Ok(result.Data);
    }
}
