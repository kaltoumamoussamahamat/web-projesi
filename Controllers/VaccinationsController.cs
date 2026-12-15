using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetClinicApp.Data;
using VetClinicApp.Models.Entities;
using VetClinicApp.Models.ViewModels;

namespace VetClinicApp.Controllers;

[Authorize]
public class VaccinationsController : Controller
{
    private readonly ApplicationDbContext _context;

    public VaccinationsController(ApplicationDbContext context)
    {
        _context = context;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private bool IsAdmin => User.IsInRole(RoleNames.Admin);
    private bool IsVet => User.IsInRole(RoleNames.Veteriner);

    public async Task<IActionResult> Index(int? petId)
    {
        var query = _context.VaccinationRecords
            .AsNoTracking()
            .Include(v => v.Pet)!.ThenInclude(p => p!.Owner)
            .Include(v => v.Veterinarian)
            .AsQueryable();

        if (!IsAdmin && !IsVet)
        {
            query = query.Where(v => v.Pet!.OwnerId == CurrentUserId);
        }

        if (petId.HasValue)
        {
            var pet = await _context.Pets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == petId.Value);
            if (pet == null)
                return NotFound();

            if (!IsAdmin && !IsVet && pet.OwnerId != CurrentUserId)
                return Forbid();

            query = query.Where(v => v.PetId == petId.Value);
        }

        var list = await query
            .OrderByDescending(v => v.DateAdministered)
            .ToListAsync();

        ViewBag.SelectedPetId = petId;
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? petId)
    {
        var vm = new VaccinationFormViewModel();
        if (petId.HasValue)
            vm.PetId = petId.Value;

        await PopulateListsAsync(vm);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VaccinationFormViewModel model)
    {
        if (model.NextDueDate.HasValue && model.NextDueDate.Value <= model.DateAdministered)
            ModelState.AddModelError(nameof(model.NextDueDate), "Bir sonraki doz tarihi uygulama tarihinden sonra olmalıdır.");

        var pet = await _context.Pets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == model.PetId);
        if (pet == null)
            ModelState.AddModelError(nameof(model.PetId), "Evcil hayvan bulunamadı.");
        else if (!IsAdmin && !IsVet && pet.OwnerId != CurrentUserId)
            return Forbid();

        if (!ModelState.IsValid)
        {
            await PopulateListsAsync(model);
            return View(model);
        }

        var record = new VaccinationRecord
        {
            PetId = model.PetId,
            VeterinarianId = model.VeterinarianId,
            VaccineName = model.VaccineName.Trim(),
            DateAdministered = model.DateAdministered,
            NextDueDate = model.NextDueDate,
            Notes = model.Notes?.Trim()
        };

        _context.VaccinationRecords.Add(record);
        await _context.SaveChangesAsync();

        TempData["Success"] = $"'{record.VaccineName}' aşı kaydı eklendi.";
        return RedirectToAction(nameof(Index), new { petId = record.PetId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var record = await _context.VaccinationRecords
            .Include(v => v.Pet)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (record == null)
            return NotFound();

        if (!IsAdmin && !IsVet && record.Pet!.OwnerId != CurrentUserId)
            return Forbid();

        var vm = new VaccinationFormViewModel
        {
            Id = record.Id,
            PetId = record.PetId,
            VeterinarianId = record.VeterinarianId,
            VaccineName = record.VaccineName,
            DateAdministered = record.DateAdministered,
            NextDueDate = record.NextDueDate,
            Notes = record.Notes
        };

        await PopulateListsAsync(vm);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VaccinationFormViewModel model)
    {
        if (id != model.Id)
            return BadRequest();

        var record = await _context.VaccinationRecords
            .Include(v => v.Pet)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (record == null)
            return NotFound();

        if (!IsAdmin && !IsVet && record.Pet!.OwnerId != CurrentUserId)
            return Forbid();

        var targetPet = await _context.Pets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == model.PetId);
        if (targetPet == null)
            ModelState.AddModelError(nameof(model.PetId), "Evcil hayvan bulunamadı.");
        else if (!IsAdmin && !IsVet && targetPet.OwnerId != CurrentUserId)
            return Forbid();

        if (model.NextDueDate.HasValue && model.NextDueDate.Value <= model.DateAdministered)
            ModelState.AddModelError(nameof(model.NextDueDate), "Bir sonraki doz tarihi uygulama tarihinden sonra olmalıdır.");

        if (!ModelState.IsValid)
        {
            await PopulateListsAsync(model);
            return View(model);
        }

        record.PetId = model.PetId;
        record.VeterinarianId = model.VeterinarianId;
        record.VaccineName = model.VaccineName.Trim();
        record.DateAdministered = model.DateAdministered;
        record.NextDueDate = model.NextDueDate;
        record.Notes = model.Notes?.Trim();

        await _context.SaveChangesAsync();
        TempData["Success"] = "Aşı kaydı güncellendi.";
        return RedirectToAction(nameof(Index), new { petId = record.PetId });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var record = await _context.VaccinationRecords
            .AsNoTracking()
            .Include(v => v.Pet)
            .Include(v => v.Veterinarian)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (record == null)
            return NotFound();

        if (!IsAdmin && !IsVet && record.Pet!.OwnerId != CurrentUserId)
            return Forbid();

        return View(record);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var record = await _context.VaccinationRecords
            .Include(v => v.Pet)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (record == null)
            return NotFound();

        if (!IsAdmin && !IsVet && record.Pet!.OwnerId != CurrentUserId)
            return Forbid();

        _context.VaccinationRecords.Remove(record);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Aşı kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateListsAsync(VaccinationFormViewModel vm)
    {
        var petQuery = _context.Pets.AsNoTracking().Include(p => p.Owner).AsQueryable();
        if (!IsAdmin && !IsVet)
            petQuery = petQuery.Where(p => p.OwnerId == CurrentUserId);

        var pets = await petQuery.OrderBy(p => p.Name).ToListAsync();
        vm.Pets = pets.Select(p => new SelectListItem(
            IsAdmin || IsVet ? $"{p.Name} ({p.Species} — {p.Owner?.FullName})" : $"{p.Name} ({p.Species})",
            p.Id.ToString())).ToList();

        var vets = await _context.Veterinarians.AsNoTracking().Where(v => v.IsActive).OrderBy(v => v.FullName).ToListAsync();
        vm.Veterinarians = vets.Select(v => new SelectListItem(v.FullName, v.Id.ToString())).ToList();
    }
}
