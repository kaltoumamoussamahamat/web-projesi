using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetClinicApp.Data;
using VetClinicApp.Models.Entities;
using VetClinicApp.Models.ViewModels;

namespace VetClinicApp.Controllers;

[Authorize]
public class PetsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;

    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    public PetsController(ApplicationDbContext context, IWebHostEnvironment env)
    {
        _context = context;
        _env = env;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private bool IsAdmin => User.IsInRole(RoleNames.Admin);
    private bool IsVet => User.IsInRole(RoleNames.Veteriner);

    public async Task<IActionResult> Index()
    {
        var query = _context.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .Include(p => p.VaccinationRecords)
            .AsQueryable();

        if (!IsAdmin && !IsVet)
        {
            query = query.Where(p => p.OwnerId == CurrentUserId);
        }

        var pets = await query.OrderBy(p => p.Name).ToListAsync();
        return View(pets);
    }

    public async Task<IActionResult> Details(int id)
    {
        var pet = await _context.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .Include(p => p.VaccinationRecords).ThenInclude(vr => vr.Veterinarian)
            .Include(p => p.Appointments).ThenInclude(a => a.Veterinarian)
            .Include(p => p.Appointments).ThenInclude(a => a.Service)
            .Include(p => p.Appointments).ThenInclude(a => a.ExaminationNote)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (pet == null)
            return NotFound();

        // IDOR Koruması: Bir üye başka bir üyenin hayvanını göremez.
        if (!IsAdmin && !IsVet && pet.OwnerId != CurrentUserId)
            return Forbid();

        return View(pet);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new PetFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PetFormViewModel model)
    {
        if (model.BirthDate > DateOnly.FromDateTime(DateTime.Today))
            ModelState.AddModelError(nameof(model.BirthDate), "Doğum tarihi bugünden ileri bir tarih olamaz.");

        if (!ModelState.IsValid)
            return View(model);

        var photoPath = await SavePhotoAsync(model.PhotoFile);
        if (model.PhotoFile != null && photoPath == null)
            return View(model);

        var pet = new Pet
        {
            OwnerId = CurrentUserId,
            Name = model.Name.Trim(),
            Species = model.Species.Trim(),
            Breed = model.Breed.Trim(),
            BirthDate = model.BirthDate,
            WeightKg = model.WeightKg,
            PhotoPath = photoPath
        };

        _context.Pets.Add(pet);
        await _context.SaveChangesAsync();

        TempData["Success"] = $"'{pet.Name}' başarıyla kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var pet = await _context.Pets.FindAsync(id);
        if (pet == null)
            return NotFound();

        if (!IsAdmin && pet.OwnerId != CurrentUserId)
            return Forbid();

        var vm = new PetFormViewModel
        {
            Id = pet.Id,
            Name = pet.Name,
            Species = pet.Species,
            Breed = pet.Breed,
            BirthDate = pet.BirthDate,
            WeightKg = pet.WeightKg,
            ExistingPhotoPath = pet.PhotoPath
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PetFormViewModel model)
    {
        if (id != model.Id)
            return BadRequest();

        var pet = await _context.Pets.FindAsync(id);
        if (pet == null)
            return NotFound();

        if (!IsAdmin && pet.OwnerId != CurrentUserId)
            return Forbid();

        if (model.BirthDate > DateOnly.FromDateTime(DateTime.Today))
            ModelState.AddModelError(nameof(model.BirthDate), "Doğum tarihi bugünden ileri bir tarih olamaz.");

        if (!ModelState.IsValid)
        {
            model.ExistingPhotoPath = pet.PhotoPath;
            return View(model);
        }

        if (model.PhotoFile != null)
        {
            var newPath = await SavePhotoAsync(model.PhotoFile);
            if (newPath == null)
            {
                model.ExistingPhotoPath = pet.PhotoPath;
                return View(model);
            }
            pet.PhotoPath = newPath;
        }

        pet.Name = model.Name.Trim();
        pet.Species = model.Species.Trim();
        pet.Breed = model.Breed.Trim();
        pet.BirthDate = model.BirthDate;
        pet.WeightKg = model.WeightKg;

        await _context.SaveChangesAsync();
        TempData["Success"] = $"'{pet.Name}' bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id = pet.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var pet = await _context.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (pet == null)
            return NotFound();

        if (!IsAdmin && pet.OwnerId != CurrentUserId)
            return Forbid();

        return View(pet);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var pet = await _context.Pets
            .Include(p => p.Appointments)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (pet == null)
            return NotFound();

        if (!IsAdmin && pet.OwnerId != CurrentUserId)
            return Forbid();

        if (pet.Appointments.Count > 0)
        {
            TempData["Error"] = "Bu evcil hayvana ait randevu kayıtları bulunduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        _context.Pets.Remove(pet);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"'{pet.Name}' kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<string?> SavePhotoAsync(IFormFile? photoFile)
    {
        if (photoFile == null || photoFile.Length == 0)
            return null;

        if (photoFile.Length > 5 * 1024 * 1024)
        {
            ModelState.AddModelError(nameof(PetFormViewModel.PhotoFile), "Fotoğraf boyutu en fazla 5 MB olabilir.");
            return null;
        }

        var ext = Path.GetExtension(photoFile.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
        {
            ModelState.AddModelError(nameof(PetFormViewModel.PhotoFile), "Yalnızca .jpg, .jpeg, .png veya .webp dosyaları yüklenebilir.");
            return null;
        }

        var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "pets");
        Directory.CreateDirectory(uploadsDir);

        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(uploadsDir, fileName);

        await using var stream = new FileStream(fullPath, FileMode.Create);
        await photoFile.CopyToAsync(stream);

        return $"/uploads/pets/{fileName}";
    }
}
