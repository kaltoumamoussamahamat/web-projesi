using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetClinicApp.Data;
using VetClinicApp.Models.Entities;

namespace VetClinicApp.Controllers;

public class ServicesController : Controller
{
    private readonly ApplicationDbContext _context;

    public ServicesController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(int? clinicId)
    {
        var query = _context.Services
            .AsNoTracking()
            .Include(s => s.Clinic)
            .AsQueryable();

        if (clinicId.HasValue)
            query = query.Where(s => s.ClinicId == clinicId.Value);

        ViewBag.Clinics = new SelectList(await _context.Clinics.AsNoTracking().OrderBy(c => c.Name).ToListAsync(), "Id", "Name", clinicId);
        ViewBag.SelectedClinicId = clinicId;

        var list = await query.OrderBy(s => s.Clinic!.Name).ThenBy(s => s.Name).ToListAsync();
        return View(list);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await PopulateClinicsAsync();
        return View(new Service());
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Service service)
    {
        if (!ModelState.IsValid)
        {
            await PopulateClinicsAsync(service.ClinicId);
            return View(service);
        }

        _context.Services.Add(service);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"'{service.Name}' hizmeti eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var service = await _context.Services.FindAsync(id);
        if (service == null)
            return NotFound();

        await PopulateClinicsAsync(service.ClinicId);
        return View(service);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Service service)
    {
        if (id != service.Id)
            return BadRequest();

        if (!ModelState.IsValid)
        {
            await PopulateClinicsAsync(service.ClinicId);
            return View(service);
        }

        _context.Update(service);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"'{service.Name}' hizmeti güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var service = await _context.Services
            .AsNoTracking()
            .Include(s => s.Clinic)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (service == null)
            return NotFound();

        return View(service);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var service = await _context.Services
            .Include(s => s.Appointments)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (service == null)
            return NotFound();

        if (service.Appointments.Count > 0)
        {
            TempData["Error"] = "Bu hizmete ait randevu kayıtları bulunduğu için silinemez. Pasif duruma alabilirsiniz.";
            return RedirectToAction(nameof(Index));
        }

        _context.Services.Remove(service);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"'{service.Name}' hizmeti silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateClinicsAsync(int? selectedId = null)
    {
        var clinics = await _context.Clinics.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
        ViewBag.Clinics = new SelectList(clinics, "Id", "Name", selectedId);
    }
}
