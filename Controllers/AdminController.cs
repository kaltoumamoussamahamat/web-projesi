using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetClinicApp.Data;
using VetClinicApp.Models.Entities;
using VetClinicApp.Models.Enums;
using VetClinicApp.Models.ViewModels;
using VetClinicApp.Services.Interfaces;

namespace VetClinicApp.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IReportService _reportService;

    public AdminController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IReportService reportService)
    {
        _context = context;
        _userManager = userManager;
        _reportService = reportService;
    }

    public async Task<IActionResult> Index()
    {
        var members = await _userManager.GetUsersInRoleAsync(RoleNames.Uye);
        var clinics = await _context.Clinics
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync();

        var vm = new AdminDashboardViewModel
        {
            TotalClinics = clinics.Count,
            TotalServices = await _context.Services.CountAsync(),
            TotalVeterinarians = await _context.Veterinarians.CountAsync(),
            TotalMembers = members.Count,
            TotalPets = await _context.Pets.CountAsync(),
            TotalAppointments = await _context.Appointments.CountAsync(),
            PendingAppointments = await _context.Appointments.CountAsync(a => a.Status == AppointmentStatus.Bekliyor),
            InitialReport = await _reportService.GetServiceRevenueReportAsync(),
            Clinics = clinics.Select(c => new SelectListItem(c.Name, c.Id.ToString())).ToList()
        };

        return View(vm);
    }
}
