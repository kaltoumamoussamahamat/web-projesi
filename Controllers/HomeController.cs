using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetClinicApp.Data;
using VetClinicApp.Models;

namespace VetClinicApp.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _context;

    public HomeController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.ClinicCount = await _context.Clinics.CountAsync(c => c.IsActive);
        ViewBag.VetCount = await _context.Veterinarians.CountAsync(v => v.IsActive);
        ViewBag.ServiceCount = await _context.Services.CountAsync(s => s.IsActive);

        var clinics = await _context.Clinics
            .AsNoTracking()
            .Include(c => c.Services.Where(s => s.IsActive))
            .Include(c => c.Veterinarians.Where(v => v.IsActive))
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync();

        return View(clinics);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
