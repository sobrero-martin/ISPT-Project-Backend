using BD;
using BD.Entities;
using DTO.DTOs.CoursesDTO;
using DTO.DTOs.DTO_Response;
using DTO.ENUM;
using Microsoft.EntityFrameworkCore;
using Repositorio.Implementations.Assistance;
using Repositorio.Repository.Courses;
using System.Net;

namespace Repositorio.Repository.Assitance;

public class AttendanceRepository : IAttendanceRepository
{
    private readonly AppDbContext bbdd;
    public AttendanceRepository(AppDbContext bbdd) => this.bbdd = bbdd;

    public async Task<ResponseDTO<List<AttendanceDayDTO>>> GetDays(long divisionId)
    {
        try
        {
            var days = await bbdd.AttendanceDays.Where(d => d.DivisionId == divisionId && d.state)
                .OrderByDescending(d => d.Date)
                .Select(d => new AttendanceDayDTO
                {
                    Id = d.Id,
                    Date = d.Date,
                    Total = d.Attendances.Count(a => a.state),
                    Present = d.Attendances.Count(a => a.state && a.Status == EnumAttendanceStatus.Presente),
                    State = d.Attendances.Any(a => a.state) && d.Attendances.Where(a => a.state).All(a => a.Status != EnumAttendanceStatus.Pendiente) ? "Completa" : "Pendiente"
                })
                .ToListAsync();
            return new ResponseDTO<List<AttendanceDayDTO>>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Días de asistencia cargados.",
                Object = days
            };

        }
        catch (Exception ex)
        {
            return new ResponseDTO<List<AttendanceDayDTO>>
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<AttendanceDayDTO>> CreateToday(long divisionId, DateTime date)
    {
        using var transaction = await bbdd.Database.BeginTransactionAsync();
        try
        {
            var divisionExists = await bbdd.Divisions.AnyAsync(d => d.Id == divisionId);
            if (!divisionExists) throw new Exception("NotFound");
            if (await bbdd.Divisions.AnyAsync(division => division.Id == divisionId
                && division.DivisionState == "Closed"))
                throw new Exception("DivisionClosed");

            var today = date.Date;
            var existing = await bbdd.AttendanceDays.FirstOrDefaultAsync(d => d.DivisionId == divisionId && d.Date.Date == today && d.state);
            if (existing != null)
            {
                await transaction.CommitAsync();
                return new ResponseDTO<AttendanceDayDTO>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "El día de hoy ya estaba cargado.",
                    Object = new AttendanceDayDTO { Id = existing.Id, Date = existing.Date }
                };
            }

            var day = new AttendanceDay { DivisionId = divisionId, Date = today, Status = false, Attendances = new List<Attendance>() };
            bbdd.AttendanceDays.Add(day);
            var attendances = await bbdd.FileDivisions
                .Where(fd => fd.DivisionId == divisionId
                    && fd.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado)
                .Select(enrollment => new Attendance
                {
                    FileDivisionId = enrollment.Id,
                    Status = EnumAttendanceStatus.Pendiente
                })
                .ToListAsync();
            day.Attendances.AddRange(attendances);
            await bbdd.SaveChangesAsync();
            await transaction.CommitAsync();

            return new ResponseDTO<AttendanceDayDTO>
            {
                StatusCode = HttpStatusCode.Created,
                Message = "Día de asistencia creado con éxito.",
                Object = new AttendanceDayDTO { Id = day.Id, Date = day.Date, Total = day.Attendances.Count, State = "Pendiente" }
            };

        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            if (ex.Message == "DivisionClosed")
                return new ResponseDTO<AttendanceDayDTO>
                {
                    StatusCode = HttpStatusCode.Conflict,
                    Message = "El curso está cerrado y no admite cambios.",
                    Object = null
                };
            if (ex.Message == "NotFound")
                return new ResponseDTO<AttendanceDayDTO>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No se encontró el curso.",
                    Object = null
                };

            return new ResponseDTO<AttendanceDayDTO>
            {
                StatusCode = System.Net.HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }

    }

    public async Task<ResponseDTO<string>> DeleteDay(long attendanceDayId)
    {
        using var transaction = await bbdd.Database.BeginTransactionAsync();
        try
        {
            var day = await bbdd.AttendanceDays
                .Include(d => d.Attendances)
                .FirstOrDefaultAsync(d => d.Id == attendanceDayId && d.state);

            if (day == null) throw new Exception("NotFound");

            if (await bbdd.Divisions.AnyAsync(division => division.Id == day.DivisionId
                && division.DivisionState == "Closed"))
                throw new Exception("DivisionClosed");

            day.state = false;
            foreach (var attendance in day.Attendances)
                attendance.state = false;

            await bbdd.SaveChangesAsync();
            await transaction.CommitAsync();
            return new ResponseDTO<string>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Día de asistencia eliminado.",
                Object = "Eliminado"
            };

        }
        catch (Exception ex)
        {

            await transaction.RollbackAsync();
            if (ex.Message == "DivisionClosed")
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.Conflict,
                    Message = "El curso está cerrado y no admite cambios.",
                    Object = null
                };
            if (ex.Message == "NotFound")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No se encontró el día de asistencia.",
                    Object = null
                };

            return new ResponseDTO<string>
            {
                StatusCode = System.Net.HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<List<DailyAttendanceDTO>>> GetDaily(long attendanceDayId)
    {
        try
        {
            var day = await bbdd.AttendanceDays.Where(d => d.Id == attendanceDayId && d.state).Select(d => d.Id).FirstOrDefaultAsync();
            if (day == 0) throw new Exception("NotFound");

            var rows = await bbdd.Attendances.Where(a => a.AttendanceDayId == attendanceDayId && a.state)
                .OrderBy(a => a.FileDivision.FileCurriculum.File.Code)
                .Select(a => new DailyAttendanceDTO
                {
                    FileDivisionId = a.FileDivisionId,
                    FileCode = a.FileDivision.FileCurriculum.File.Code,
                    StudentName = a.FileDivision.FileCurriculum.File.Student.Lastname + ", " + a.FileDivision.FileCurriculum.File.Student.Firstname,
                    Status = a.Status.ToString()
                }).ToListAsync();
            return new ResponseDTO<List<DailyAttendanceDTO>>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Asistencia diaria cargada.",
                Object = rows
            };
        }
        catch (Exception ex)
        {
            if (ex.Message == "NotFound")
                return new ResponseDTO<List<DailyAttendanceDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No se encontró el día de asistencia.",
                    Object = null
                };

            return new ResponseDTO<List<DailyAttendanceDTO>>
            {
                StatusCode = System.Net.HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<string>> UpdateDaily(long attendanceDayId, List<AttendanceUpdateDTO> attendances, bool isAuxiliaryPreceptor)
    {
        using var transaction = await bbdd.Database.BeginTransactionAsync();
        try
        {
            var day = await bbdd.AttendanceDays.AsNoTracking()
                .Where(d => d.Id == attendanceDayId && d.state)
                .Select(d => new { d.Id, d.DivisionId })
                .FirstOrDefaultAsync();

            if (day == null)
                throw new Exception("NotFound");

            if (await bbdd.Divisions.AnyAsync(division => division.Id == day.DivisionId
                && division.DivisionState == "Closed"))
                throw new Exception("DivisionClosed");

            if (isAuxiliaryPreceptor && attendances.Any(attendance => attendance.Status == "Justificado"))
                throw new Exception("JustifiedNotAllowed");

            var rows = await bbdd.Attendances.Where(a => a.AttendanceDayId == attendanceDayId && a.state).ToListAsync();

            foreach (var update in attendances)
            {
                var row = rows.FirstOrDefault(a => a.FileDivisionId == update.FileDivisionId);
                if (row == null || !new[] { "Presente", "Ausente", "Justificado" }.Contains(update.Status))
                    throw new Exception("BadRequest");
                row.Status = Enum.Parse<EnumAttendanceStatus>(update.Status);
            }
            await bbdd.SaveChangesAsync();

            var enrollments = await bbdd.FileDivisions
                .Where(enrollment => enrollment.DivisionId == day.DivisionId && enrollment.state
                    && enrollment.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado)
                .ToListAsync();
            var enrollmentIds = enrollments.Select(enrollment => enrollment.Id).ToList();
            var evaluations = await bbdd.DivisionExams.AsNoTracking()
                .Where(evaluation => evaluation.DivisionId == day.DivisionId && evaluation.state)
                .ToListAsync();
            var evaluationIds = evaluations.Select(item => item.Id).ToList();
            var grades = await bbdd.Grades.AsNoTracking()
                .Where(grade => grade.state && enrollmentIds.Contains(grade.FileDivisionId))
                .ToListAsync();
            var recoveryStudents = await bbdd.DivisionExamRecoveryStudents.AsNoTracking()
                .Where(item => evaluationIds.Contains(item.DivisionExamId)
                    && enrollmentIds.Contains(item.FileDivisionId))
                .ToListAsync();
            var courseAttendance = await bbdd.Attendances.AsNoTracking()
                .Where(item => item.state && item.AttendanceDay.state
                    && enrollmentIds.Contains(item.FileDivisionId)
                    && item.Status != EnumAttendanceStatus.Pendiente)
                .ToListAsync();

            foreach (var enrollment in enrollments)
                enrollment.StudentFileSubjectStatus = CourseStatusCalculator.Calculate(
                    enrollment.Id, evaluations, grades, recoveryStudents, courseAttendance);

            await bbdd.SaveChangesAsync();
            await transaction.CommitAsync();
            return new ResponseDTO<string>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Asistencia actualizada.",
                Object = "Guardado"
            };

        }
        catch (Exception ex)
        {

            await transaction.RollbackAsync();
            if (ex.Message == "DivisionClosed")
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.Conflict,
                    Message = "El curso está cerrado y no admite cambios.",
                    Object = null
                };
            if (ex.Message == "NotFound")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No se encontró el día de asistencia.",
                    Object = null
                };
            if (ex.Message == "BadRequest")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "La asistencia enviada no es válida.",
                    Object = null
                };
            if (ex.Message == "JustifiedNotAllowed")
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.BadRequest,
                    Message = "El preceptor auxiliar solo puede marcar presente o ausente.",
                    Object = null
                };

            return new ResponseDTO<string>
            {
                StatusCode = System.Net.HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }

    }
}
