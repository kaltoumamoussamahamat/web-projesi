using VetClinicApp.Models.DTOs;
using VetClinicApp.Models.Enums;

namespace VetClinicApp.Services.Interfaces;

public interface IVeterinarianQueryService
{
    Task<List<VeterinarianDto>> GetAllVeterinariansAsync(int? clinicId = null, string? specialization = null);
    Task<ServiceResult<List<AvailableVetSlotsDto>>> GetAvailableSlotsAsync(int serviceId, DateOnly date, int? clinicId = null);
}

public interface IAppointmentService
{
    Task<ServiceResult<AppointmentDto>> CreateAppointmentAsync(string currentUserId, bool isAdmin, CreateAppointmentRequestDto request);
    Task<ServiceResult<AppointmentDto>> UpdateAppointmentAsync(
        int appointmentId,
        DateOnly date,
        TimeOnly startTime,
        string? ownerNotes,
        string currentUserId,
        bool isAdmin);
    Task<ServiceResult<AppointmentDto>> CreateAppointmentByPetNameAsync(
        string currentUserId,
        bool isAdmin,
        string petName,
        int serviceId,
        int veterinarianId,
        DateOnly date,
        TimeOnly startTime,
        string? ownerNotes = null);
    Task<List<AppointmentDto>> GetAppointmentsForUserAsync(
        string currentUserId,
        bool isAdmin,
        bool isVet,
        AppointmentStatus? statusFilter = null);
    Task<ServiceResult<AppointmentDto>> UpdateStatusAsync(
        int appointmentId,
        AppointmentStatus newStatus,
        string currentUserId,
        bool isAdmin,
        bool isVet,
        string? reason = null);
    Task<ServiceResult<AppointmentDto>> SaveExaminationNoteAsync(
        int appointmentId,
        string diagnosis,
        string? treatment,
        string notes,
        string currentUserId,
        bool isAdmin,
        bool isVet);
}

public interface IVaccinationService
{
    Task<ServiceResult<PetVaccinationScheduleDto>> GetScheduleByPetIdAsync(int petId, string currentUserId, bool isAdmin, bool isVet);
    Task<ServiceResult<PetVaccinationScheduleDto>> GetScheduleByPetNameAsync(string petName, string currentUserId, bool isAdmin, bool isVet);
}

public interface IReportService
{
    Task<ReportSummaryDto> GetServiceRevenueReportAsync(int? clinicId = null, DateOnly? from = null, DateOnly? to = null);
}
