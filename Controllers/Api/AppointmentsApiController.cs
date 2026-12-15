using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinicApp.Data;
using VetClinicApp.Models.DTOs;
using VetClinicApp.Models.Enums;
using VetClinicApp.Security;
using VetClinicApp.Services.Interfaces;

namespace VetClinicApp.Controllers.Api;

[ApiController]
[Route("api/appointments")]
[Authorize(Policy = McpApiKeyHelper.PolicyName)]
public class AppointmentsApiController : ControllerBase
{
    private readonly IAppointmentService _appointmentService;

    public AppointmentsApiController(IAppointmentService appointmentService)
    {
        _appointmentService = appointmentService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(List<AppointmentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<AppointmentDto>>> GetMine([FromQuery] AppointmentStatus? status)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var isAdmin = User.IsInRole(RoleNames.Admin);
        var isVet = User.IsInRole(RoleNames.Veteriner);

        var list = await _appointmentService.GetAppointmentsForUserAsync(userId, isAdmin, isVet, status);
        return Ok(list);
    }

    [HttpPost]
    [ProducesResponseType(typeof(AppointmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateAppointmentRequestDto request)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var isAdmin = User.IsInRole(RoleNames.Admin);

        var result = await _appointmentService.CreateAppointmentAsync(userId, isAdmin, request);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { error = result.ErrorMessage });

        return CreatedAtAction(nameof(GetMine), new { id = result.Data!.Id }, result.Data);
    }
}
