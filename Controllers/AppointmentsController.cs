using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetClinicApp.Data;
using VetClinicApp.Models.DTOs;
using VetClinicApp.Models.Enums;
using VetClinicApp.Models.ViewModels;
using VetClinicApp.Services.Interfaces;

namespace VetClinicApp.Controllers;

[Authorize]
public class AppointmentsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IAppointmentService _appointmentService;

    public AppointmentsController(ApplicationDbContext context, IAppointmentService appointmentService)
    {
        _context = context;
        _appointmentService = appointmentService;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private bool IsAdmin => User.IsInRole(RoleNames.Admin);
    private bool IsVet => User.IsInRole(RoleNames.Veteriner);

    public async Task<IActionResult> Index(AppointmentStatus? status)
    {
        var appointments = await _appointmentService.GetAppointmentsForUserAsync(CurrentUserId, IsAdmin, IsVet, status);
        ViewBag.SelectedStatus = status;
        return View(appointments);
    }

    public async Task<IActionResult> Details(int id)
    {
        var appointment = await _context.Appointments
            .AsNoTracking()
            .Include(a => a.Clinic)
            .Include(a => a.Pet)!.ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.Service)
            .Include(a => a.ExaminationNote)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment == null)
            return NotFound();

        // IDOR Koruması
        var isOwner = appointment.Pet?.OwnerId == CurrentUserId;
        var isAssignedVet = IsVet && appointment.Veterinarian?.UserId == CurrentUserId;
        if (!IsAdmin && !isOwner && !isAssignedVet)
            return Forbid();

        return View(appointment);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? petId, int? serviceId)
    {
        var vm = new BookAppointmentViewModel();
        if (petId.HasValue) vm.PetId = petId.Value;
        if (serviceId.HasValue) vm.ServiceId = serviceId.Value;

        await PopulateBookingListsAsync(vm);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BookAppointmentViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateBookingListsAsync(model);
            return View(model);
        }

        var result = await _appointmentService.CreateAppointmentAsync(CurrentUserId, IsAdmin, new CreateAppointmentRequestDto
        {
            PetId = model.PetId,
            ServiceId = model.ServiceId,
            VeterinarianId = model.VeterinarianId,
            AppointmentDate = model.AppointmentDate,
            StartTime = model.StartTime,
            OwnerNotes = model.OwnerNotes
        });

        if (!result.Succeeded)
        {
            if (result.StatusCode == 403)
                return Forbid();

            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Randevu oluşturulamadı.");
            await PopulateBookingListsAsync(model);
            return View(model);
        }

        TempData["Success"] = "Randevunuz 'Bekliyor' durumunda oluşturuldu. Veteriner veya yönetici onayından sonra kesinleşecektir.";
        return RedirectToAction(nameof(Details), new { id = result.Data!.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var appointment = await _context.Appointments
            .AsNoTracking()
            .Include(a => a.Pet)
            .Include(a => a.Service)
            .Include(a => a.Veterinarian)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment == null)
            return NotFound();

        if (!IsAdmin && appointment.Pet?.OwnerId != CurrentUserId)
            return Forbid();

        if (!IsAdmin && appointment.Status != AppointmentStatus.Bekliyor)
        {
            TempData["Error"] = "Yalnızca 'Bekliyor' durumundaki randevular düzenlenebilir.";
            return RedirectToAction(nameof(Details), new { id });
        }

        return View(appointment);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, DateOnly appointmentDate, TimeOnly startTime, string? ownerNotes)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Clinic)
            .Include(a => a.Pet)
            .Include(a => a.Service)
            .Include(a => a.Veterinarian)!.ThenInclude(v => v!.Availabilities)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment == null)
            return NotFound();

        if (!IsAdmin && appointment.Pet?.OwnerId != CurrentUserId)
            return Forbid();

        if (!IsAdmin && appointment.Status != AppointmentStatus.Bekliyor)
        {
            TempData["Error"] = "Yalnızca 'Bekliyor' durumundaki randevular düzenlenebilir.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var nowTime = TimeOnly.FromDateTime(DateTime.Now);
        var endSpan = startTime.ToTimeSpan().Add(TimeSpan.FromMinutes(appointment.DurationMinutes));

        if (appointmentDate < today || (appointmentDate == today && startTime <= nowTime))
        {
            ModelState.AddModelError(string.Empty, "Geçmiş bir tarih veya saat seçilemez.");
            return View(appointment);
        }

        if (endSpan >= TimeSpan.FromHours(24))
        {
            ModelState.AddModelError(string.Empty, "Randevu bitiş saati gün sınırını aşmaktadır.");
            return View(appointment);
        }

        var endTime = TimeOnly.FromTimeSpan(endSpan);

        if (appointment.Clinic != null && (startTime < appointment.Clinic.OpeningTime || endTime > appointment.Clinic.ClosingTime))
        {
            ModelState.AddModelError(string.Empty, $"Seçilen saat kliniğin çalışma saatleri ({appointment.Clinic.OpeningTime:HH:mm} - {appointment.Clinic.ClosingTime:HH:mm}) dışındadır.");
            return View(appointment);
        }

        var fitsAvail = appointment.Veterinarian!.Availabilities.Any(a =>
            a.DayOfWeek == appointmentDate.DayOfWeek &&
            a.StartTime <= startTime &&
            a.EndTime >= endTime);

        if (!fitsAvail)
        {
            ModelState.AddModelError(string.Empty, $"{appointment.Veterinarian.FullName} seçilen gün ve saat aralığında müsait değildir.");
            return View(appointment);
        }

        var conflict = await _context.Appointments.AnyAsync(a =>
            a.Id != appointment.Id &&
            a.VeterinarianId == appointment.VeterinarianId &&
            a.AppointmentDate == appointmentDate &&
            a.Status != AppointmentStatus.Reddedildi &&
            a.Status != AppointmentStatus.IptalEdildi &&
            a.StartTime < endTime &&
            startTime < a.EndTime);

        if (conflict)
        {
            ModelState.AddModelError(string.Empty, "Seçilen yeni saat aralığı başka bir randevu ile çakışmaktadır.");
            return View(appointment);
        }

        appointment.AppointmentDate = appointmentDate;
        appointment.StartTime = startTime;
        appointment.EndTime = endTime;
        appointment.OwnerNotes = ownerNotes?.Trim();

        await _context.SaveChangesAsync();
        TempData["Success"] = "Randevu bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id = appointment.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var result = await _appointmentService.UpdateStatusAsync(id, AppointmentStatus.Onaylandi, CurrentUserId, IsAdmin, IsVet);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "Randevu onaylandı.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string? reason)
    {
        var result = await _appointmentService.UpdateStatusAsync(id, AppointmentStatus.Reddedildi, CurrentUserId, IsAdmin, IsVet, reason);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "Randevu reddedildi.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? reason)
    {
        var result = await _appointmentService.UpdateStatusAsync(id, AppointmentStatus.IptalEdildi, CurrentUserId, IsAdmin, IsVet, reason);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "Randevu iptal edildi.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ExaminationNote(int id)
    {
        var appointment = await _context.Appointments
            .AsNoTracking()
            .Include(a => a.Pet)!.ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.Service)
            .Include(a => a.ExaminationNote)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment == null)
            return NotFound();

        var isAssignedVet = IsVet && appointment.Veterinarian?.UserId == CurrentUserId;
        if (!IsAdmin && !isAssignedVet)
            return Forbid();

        var vm = new ExaminationNoteViewModel
        {
            AppointmentId = appointment.Id,
            PetName = appointment.Pet?.Name ?? string.Empty,
            OwnerName = appointment.Pet?.Owner?.FullName ?? string.Empty,
            ServiceName = appointment.Service?.Name ?? string.Empty,
            AppointmentDateText = $"{appointment.AppointmentDate:dd.MM.yyyy} {appointment.StartTime:HH:mm} - {appointment.EndTime:HH:mm}",
            Diagnosis = appointment.ExaminationNote?.Diagnosis ?? string.Empty,
            Treatment = appointment.ExaminationNote?.Treatment,
            Notes = appointment.ExaminationNote?.Notes ?? string.Empty
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExaminationNote(ExaminationNoteViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _appointmentService.SaveExaminationNoteAsync(
            model.AppointmentId,
            model.Diagnosis,
            model.Treatment,
            model.Notes,
            CurrentUserId,
            IsAdmin,
            IsVet);

        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Muayene notu kaydedilemedi.");
            return View(model);
        }

        TempData["Success"] = "Muayene notu kaydedildi ve randevu 'Tamamlandı' olarak işaretlendi.";
        return RedirectToAction(nameof(Details), new { id = model.AppointmentId });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var appointment = await _context.Appointments
            .AsNoTracking()
            .Include(a => a.Pet)
            .Include(a => a.Veterinarian)
            .Include(a => a.Service)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment == null)
            return NotFound();

        if (!IsAdmin && appointment.Pet?.OwnerId != CurrentUserId)
            return Forbid();

        return View(appointment);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Pet)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment == null)
            return NotFound();

        if (!IsAdmin && appointment.Pet?.OwnerId != CurrentUserId)
            return Forbid();

        if (!IsAdmin && appointment.Status != AppointmentStatus.Bekliyor && appointment.Status != AppointmentStatus.IptalEdildi)
        {
            TempData["Error"] = "Onaylanmış veya tamamlanmış randevular silinemez.";
            return RedirectToAction(nameof(Index));
        }

        _context.Appointments.Remove(appointment);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Randevu kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateBookingListsAsync(BookAppointmentViewModel vm)
    {
        var petQuery = _context.Pets.AsNoTracking().Include(p => p.Owner).AsQueryable();
        if (!IsAdmin)
            petQuery = petQuery.Where(p => p.OwnerId == CurrentUserId);

        var pets = await petQuery.OrderBy(p => p.Name).ToListAsync();
        vm.Pets = pets.Select(p => new SelectListItem(
            IsAdmin ? $"{p.Name} ({p.Species} — {p.Owner?.FullName})" : $"{p.Name} ({p.Species})",
            p.Id.ToString())).ToList();

        var clinics = await _context.Clinics.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync();
        vm.Clinics = clinics.Select(c => new SelectListItem(c.Name, c.Id.ToString())).ToList();

        var services = await _context.Services.AsNoTracking()
            .Include(s => s.Clinic)
            .Where(s => s.IsActive && s.Clinic!.IsActive)
            .OrderBy(s => s.Clinic!.Name).ThenBy(s => s.Name)
            .ToListAsync();

        vm.Services = services.Select(s => new SelectListItem(
            $"{s.Clinic!.Name} — {s.Name} ({s.DurationMinutes} dk, {s.Price:N0} ₺)",
            s.Id.ToString())).ToList();

        var vets = await _context.Veterinarians.AsNoTracking()
            .Include(v => v.Clinic)
            .Where(v => v.IsActive)
            .OrderBy(v => v.Clinic!.Name).ThenBy(v => v.FullName)
            .ToListAsync();

        vm.Veterinarians = vets.Select(v => new SelectListItem(
            $"{v.FullName} — {v.Specialization} ({v.Clinic!.Name})",
            v.Id.ToString())).ToList();
    }
}
