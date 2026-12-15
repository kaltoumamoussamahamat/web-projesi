using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetClinicApp.Data;
using VetClinicApp.Models.Entities;
using VetClinicApp.Models.ViewModels;

namespace VetClinicApp.Controllers;

public class VeterinariansController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public VeterinariansController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(int? clinicId, string? specialization)
    {
        var query = _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.VeterinarianServices).ThenInclude(vs => vs.Service)
            .Include(v => v.Availabilities)
            .AsQueryable();

        if (clinicId.HasValue)
            query = query.Where(v => v.ClinicId == clinicId.Value);

        if (!string.IsNullOrWhiteSpace(specialization))
        {
            var term = specialization.Trim().ToLower();
            query = query.Where(v => v.Specialization.ToLower().Contains(term));
        }

        ViewBag.Clinics = new SelectList(await _context.Clinics.AsNoTracking().OrderBy(c => c.Name).ToListAsync(), "Id", "Name", clinicId);
        ViewBag.Specialization = specialization;

        var vets = await query.OrderBy(v => v.Clinic!.Name).ThenBy(v => v.FullName).ToListAsync();
        return View(vets);
    }

    public async Task<IActionResult> Details(int id)
    {
        var vet = await _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.User)
            .Include(v => v.VeterinarianServices).ThenInclude(vs => vs.Service)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (vet == null)
            return NotFound();

        return View(vet);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vm = new VeterinarianFormViewModel();
        await PopulateFormListsAsync(vm);
        return View(vm);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VeterinarianFormViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.NewAccountEmail) && string.IsNullOrWhiteSpace(model.NewAccountPassword))
        {
            ModelState.AddModelError(nameof(model.NewAccountPassword), "Yeni veteriner hesabı için şifre girmelisiniz.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateFormListsAsync(model);
            return View(model);
        }

        string? linkedUserId = string.IsNullOrWhiteSpace(model.UserId) ? null : model.UserId;

        if (!string.IsNullOrWhiteSpace(model.NewAccountEmail))
        {
            var newUser = new ApplicationUser
            {
                UserName = model.NewAccountEmail.Trim(),
                Email = model.NewAccountEmail.Trim(),
                FullName = model.FullName.Trim(),
                PhoneNumber = model.Phone?.Trim(),
                EmailConfirmed = true
            };
            var userResult = await _userManager.CreateAsync(newUser, model.NewAccountPassword!);
            if (!userResult.Succeeded)
            {
                foreach (var err in userResult.Errors)
                    ModelState.AddModelError(string.Empty, err.Description);
                await PopulateFormListsAsync(model);
                return View(model);
            }
            await _userManager.AddToRoleAsync(newUser, RoleNames.Veteriner);
            linkedUserId = newUser.Id;
        }

        var vet = new Veterinarian
        {
            ClinicId = model.ClinicId,
            FullName = model.FullName.Trim(),
            Specialization = model.Specialization.Trim(),
            Phone = model.Phone?.Trim(),
            Bio = model.Bio?.Trim(),
            IsActive = model.IsActive,
            UserId = linkedUserId
        };

        var validServiceIds = await _context.Services
            .Where(s => s.ClinicId == model.ClinicId && model.SelectedServiceIds.Contains(s.Id))
            .Select(s => s.Id)
            .ToListAsync();

        foreach (var sid in validServiceIds)
        {
            vet.VeterinarianServices.Add(new VeterinarianService { ServiceId = sid });
        }

        _context.Veterinarians.Add(vet);
        await _context.SaveChangesAsync();

        TempData["Success"] = $"'{vet.FullName}' veteriner hekim olarak eklendi. Şimdi müsaitlik saatlerini tanımlayabilirsiniz.";
        return RedirectToAction(nameof(Details), new { id = vet.Id });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var vet = await _context.Veterinarians
            .Include(v => v.VeterinarianServices)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet == null)
            return NotFound();

        var vm = new VeterinarianFormViewModel
        {
            Id = vet.Id,
            ClinicId = vet.ClinicId,
            FullName = vet.FullName,
            Specialization = vet.Specialization,
            Phone = vet.Phone,
            Bio = vet.Bio,
            IsActive = vet.IsActive,
            UserId = vet.UserId,
            SelectedServiceIds = vet.VeterinarianServices.Select(vs => vs.ServiceId).ToList()
        };

        await PopulateFormListsAsync(vm, vet.UserId);
        return View(vm);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VeterinarianFormViewModel model)
    {
        if (id != model.Id)
            return BadRequest();

        if (!ModelState.IsValid)
        {
            await PopulateFormListsAsync(model, model.UserId);
            return View(model);
        }

        var vet = await _context.Veterinarians
            .Include(v => v.VeterinarianServices)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet == null)
            return NotFound();

        vet.ClinicId = model.ClinicId;
        vet.FullName = model.FullName.Trim();
        vet.Specialization = model.Specialization.Trim();
        vet.Phone = model.Phone?.Trim();
        vet.Bio = model.Bio?.Trim();
        vet.IsActive = model.IsActive;
        vet.UserId = string.IsNullOrWhiteSpace(model.UserId) ? null : model.UserId;

        vet.VeterinarianServices.Clear();
        var validServiceIds = await _context.Services
            .Where(s => s.ClinicId == model.ClinicId && model.SelectedServiceIds.Contains(s.Id))
            .Select(s => s.Id)
            .ToListAsync();

        foreach (var sid in validServiceIds)
        {
            vet.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet.Id, ServiceId = sid });
        }

        await _context.SaveChangesAsync();
        TempData["Success"] = $"'{vet.FullName}' bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id = vet.Id });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var vet = await _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet == null)
            return NotFound();

        return View(vet);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var vet = await _context.Veterinarians
            .Include(v => v.Appointments)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet == null)
            return NotFound();

        if (vet.Appointments.Count > 0)
        {
            TempData["Error"] = "Bu hekime ait randevu kayıtları bulunduğu için silinemez. Pasif duruma alabilirsiniz.";
            return RedirectToAction(nameof(Index));
        }

        _context.Veterinarians.Remove(vet);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"'{vet.FullName}' silindi.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAvailability(AvailabilityFormViewModel model)
    {
        if (model.EndTime <= model.StartTime)
        {
            TempData["Error"] = "Bitiş saati başlangıç saatinden sonra olmalıdır.";
            return RedirectToAction(nameof(Details), new { id = model.VeterinarianId });
        }

        var exists = await _context.VeterinarianAvailabilities.AnyAsync(a =>
            a.VeterinarianId == model.VeterinarianId &&
            a.DayOfWeek == model.DayOfWeek &&
            a.StartTime < model.EndTime &&
            model.StartTime < a.EndTime);

        if (exists)
        {
            TempData["Error"] = "Seçilen gün için bu saat aralığıyla çakışan bir müsaitlik zaten tanımlı.";
            return RedirectToAction(nameof(Details), new { id = model.VeterinarianId });
        }

        _context.VeterinarianAvailabilities.Add(new VeterinarianAvailability
        {
            VeterinarianId = model.VeterinarianId,
            DayOfWeek = model.DayOfWeek,
            StartTime = model.StartTime,
            EndTime = model.EndTime
        });
        await _context.SaveChangesAsync();

        TempData["Success"] = "Müsaitlik saati eklendi.";
        return RedirectToAction(nameof(Details), new { id = model.VeterinarianId });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAvailability(int id, int veterinarianId)
    {
        var avail = await _context.VeterinarianAvailabilities.FindAsync(id);
        if (avail != null)
        {
            _context.VeterinarianAvailabilities.Remove(avail);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Müsaitlik kaydı silindi.";
        }
        return RedirectToAction(nameof(Details), new { id = veterinarianId });
    }

    private async Task PopulateFormListsAsync(VeterinarianFormViewModel vm, string? currentUserId = null)
    {
        var clinics = await _context.Clinics.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
        vm.Clinics = clinics.Select(c => new SelectListItem(c.Name, c.Id.ToString())).ToList();

        var services = await _context.Services.AsNoTracking().Include(s => s.Clinic).OrderBy(s => s.Clinic!.Name).ThenBy(s => s.Name).ToListAsync();
        vm.AvailableServices = services.Select(s => new SelectListItem($"{s.Clinic!.Name} — {s.Name} ({s.DurationMinutes} dk)", s.Id.ToString())).ToList();

        var vetUsers = await _userManager.GetUsersInRoleAsync(RoleNames.Veteriner);
        var assignedUserIds = await _context.Veterinarians
            .Where(v => v.UserId != null && v.UserId != currentUserId)
            .Select(v => v.UserId!)
            .ToListAsync();

        vm.VetUsers = vetUsers
            .Where(u => !assignedUserIds.Contains(u.Id))
            .Select(u => new SelectListItem($"{u.FullName} ({u.Email})", u.Id))
            .ToList();
    }
}
