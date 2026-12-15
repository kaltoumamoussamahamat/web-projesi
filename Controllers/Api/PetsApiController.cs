using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinicApp.Data;
using VetClinicApp.Models.DTOs;
using VetClinicApp.Security;
using VetClinicApp.Services.Interfaces;

namespace VetClinicApp.Controllers.Api;

[ApiController]
[Route("api/pets")]
[Authorize(Policy = McpApiKeyHelper.PolicyName)]
public class PetsApiController : ControllerBase
{
    private readonly IVaccinationService _vaccinationService;

    public PetsApiController(IVaccinationService vaccinationService)
    {
        _vaccinationService = vaccinationService;
    }

    /// <summary>
    /// Belirli bir evcil hayvanın geçmiş ve yaklaşan aşı kayıtlarını DTO olarak döndürür (yetki ve IDOR kontrollü).
    /// </summary>
    [HttpGet("{petId:int}/vaccinations")]
    [ProducesResponseType(typeof(PetVaccinationScheduleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetVaccinationsByPetId(int petId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var isAdmin = User.IsInRole(RoleNames.Admin);
        var isVet = User.IsInRole(RoleNames.Veteriner);

        var result = await _vaccinationService.GetScheduleByPetIdAsync(petId, userId, isAdmin, isVet);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { error = result.ErrorMessage });

        return Ok(result.Data);
    }

    /// <summary>
    /// Evcil hayvan adına göre aşı geçmişini ve yaklaşan aşılarını döndürür.
    /// </summary>
    [HttpGet("vaccinations")]
    [ProducesResponseType(typeof(PetVaccinationScheduleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetVaccinationsByPetName([FromQuery] string petName)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var isAdmin = User.IsInRole(RoleNames.Admin);
        var isVet = User.IsInRole(RoleNames.Veteriner);

        var result = await _vaccinationService.GetScheduleByPetNameAsync(petName, userId, isAdmin, isVet);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { error = result.ErrorMessage });

        return Ok(result.Data);
    }
}
