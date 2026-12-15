using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetClinicApp.Data;
using VetClinicApp.Models.Entities;

namespace VetClinicApp.Controllers;

public class ClinicsController : Controller
{
    private readonly ApplicationDbContext _context;

    public ClinicsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var clinics = await _context.Clinics
            .AsNoTracking()
            .Include(c => c.Services)
            .Include(c => c.Veterinarians)
            .OrderBy(c => c.Name)
            .ToListAsync();
        return View(clinics);
    }

    public async Task<IActionResult> Details(int id)
    {
        var clinic = await _context.Clinics
            .AsNoTracking()
            .Include(c => c.Services)
            .Include(c => c.Veterinarians)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (clinic == null)
            return NotFound();

        return View(clinic);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public IActionResult Create()
    {
        return View(new Clinic());
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Clinic clinic)
    {
        if (clinic.ClosingTime <= clinic.OpeningTime)
            ModelState.AddModelError(nameof(clinic.ClosingTime), "Kapanış saati açılış saatinden sonra olmalıdır.");

        if (!ModelState.IsValid)
            return View(clinic);

        _context.Clinics.Add(clinic);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"'{clinic.Name}' kliniği eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var clinic = await _context.Clinics.FindAsync(id);
        if (clinic == null)
            return NotFound();

        return View(clinic);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Clinic clinic)
    {
        if (id != clinic.Id)
            return BadRequest();

        if (clinic.ClosingTime <= clinic.OpeningTime)
            ModelState.AddModelError(nameof(clinic.ClosingTime), "Kapanış saati açılış saatinden sonra olmalıdır.");

        if (!ModelState.IsValid)
            return View(clinic);

        _context.Update(clinic);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"'{clinic.Name}' kliniği güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var clinic = await _context.Clinics
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id);
        if (clinic == null)
            return NotFound();

        return View(clinic);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var clinic = await _context.Clinics
            .Include(c => c.Appointments)
            .Include(c => c.Veterinarians)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (clinic == null)
            return NotFound();

        if (clinic.Appointments.Count > 0 || clinic.Veterinarians.Count > 0)
        {
            TempData["Error"] = "Bu kliniğe bağlı veteriner veya randevu kayıtları bulunduğu için silinemez. Bunun yerine pasif duruma alabilirsiniz.";
            return RedirectToAction(nameof(Index));
        }

        _context.Clinics.Remove(clinic);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"'{clinic.Name}' kliniği silindi.";
        return RedirectToAction(nameof(Index));
    }
}
