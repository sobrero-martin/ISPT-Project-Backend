using BD;
using BD.Entidades;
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
    private readonly AppDbContext db;
    public AttendanceRepository(AppDbContext db) => this.db = db;

    public async Task<ResponseDTO<List<AttendanceDayDTO>>> GetDays(long divisionId)
    {
        var days = await db.AttendanceDays.Where(d => d.DivisionId == divisionId && d.state)
            .OrderByDescending(d => d.Date)
            .Select(d => new AttendanceDayDTO { Id = d.Id, Date = d.Date,
                Total = d.Attendances.Count(a => a.state),
                Present = d.Attendances.Count(a => a.state && a.Status == EnumAttendanceStatus.Presente),
                State = d.Attendances.Any(a => a.state) && d.Attendances.Where(a => a.state).All(a => a.Status != EnumAttendanceStatus.Pendiente) ? "Completa" : "Pendiente" })
            .ToListAsync();
        return Ok(days, "Días de asistencia cargados.");
    }

    public async Task<ResponseDTO<AttendanceDayDTO>> CreateToday(long divisionId, DateTime date)
    {
        var divisionExists = await db.Divisions.AnyAsync(d => d.Id == divisionId);
        if (!divisionExists) return Error<AttendanceDayDTO>(HttpStatusCode.NotFound, "No se encontró el curso.");
        var today = date.Date;
        var existing = await db.AttendanceDays.FirstOrDefaultAsync(d => d.DivisionId == divisionId && d.Date.Date == today && d.state);
        if (existing != null) return Ok(new AttendanceDayDTO { Id = existing.Id, Date = existing.Date }, "El día de hoy ya estaba cargado.");

        var day = new AttendanceDay { DivisionId = divisionId, Date = today, Status = false, Attendances = new List<Attendance>() };
        db.AttendanceDays.Add(day);
        var enrollments = db.FileDivisions.Where(fd => fd.DivisionId == divisionId && fd.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado);
        await foreach (var enrollment in enrollments.AsAsyncEnumerable())
            day.Attendances.Add(new Attendance { FileDivisionId = enrollment.Id, Status = EnumAttendanceStatus.Pendiente });
        await db.SaveChangesAsync();
        return Ok(new AttendanceDayDTO { Id = day.Id, Date = day.Date, Total = day.Attendances.Count, State = "Pendiente" }, "Día de asistencia creado.");
    }

    public async Task<ResponseDTO<string>> DeleteDay(long attendanceDayId)
    {
        var day = await db.AttendanceDays
            .Include(d => d.Attendances)
            .FirstOrDefaultAsync(d => d.Id == attendanceDayId && d.state);
        if (day == null) return Error<string>(HttpStatusCode.NotFound, "No se encontró el día de asistencia.");

        day.state = false;
        foreach (var attendance in day.Attendances)
            attendance.state = false;

        await db.SaveChangesAsync();
        return Ok("Eliminado", "Día de asistencia eliminado.");
    }

    public async Task<ResponseDTO<List<DailyAttendanceDTO>>> GetDaily(long attendanceDayId)
    {
        var day = await db.AttendanceDays.Where(d => d.Id == attendanceDayId && d.state).Select(d => d.Id).FirstOrDefaultAsync();
        if (day == 0) return Error<List<DailyAttendanceDTO>>(HttpStatusCode.NotFound, "No se encontró el día de asistencia.");
        var rows = await db.Attendances.Where(a => a.AttendanceDayId == attendanceDayId && a.state)
            .OrderBy(a => a.FileDivision.FileCurriculum.File.Code)
            .Select(a => new DailyAttendanceDTO {
                FileDivisionId = a.FileDivisionId,
                FileCode = a.FileDivision.FileCurriculum.File.Code,
                StudentName = a.FileDivision.FileCurriculum.File.Student.Lastname + ", " + a.FileDivision.FileCurriculum.File.Student.Firstname,
                Status = a.Status.ToString()
            }).ToListAsync();
        return Ok(rows, "Asistencia diaria cargada.");
    }

    public async Task<ResponseDTO<string>> UpdateDaily(long attendanceDayId, List<AttendanceUpdateDTO> attendances)
    {
        var day = await db.AttendanceDays.AsNoTracking()
            .Where(d => d.Id == attendanceDayId && d.state)
            .Select(d => new { d.Id, d.DivisionId })
            .FirstOrDefaultAsync();
        if (day == null)
            return Error<string>(HttpStatusCode.NotFound, "No se encontró el día de asistencia.");
        var rows = await db.Attendances.Where(a => a.AttendanceDayId == attendanceDayId && a.state).ToListAsync();
        foreach (var update in attendances)
        {
            var row = rows.FirstOrDefault(a => a.FileDivisionId == update.FileDivisionId);
            if (row == null || !new[] { "Presente", "Ausente", "Justificado" }.Contains(update.Status))
                return Error<string>(HttpStatusCode.BadRequest, "La asistencia enviada no es válida.");
            row.Status = Enum.Parse<EnumAttendanceStatus>(update.Status);
        }
        await db.SaveChangesAsync();

        var enrollments = await db.FileDivisions
            .Where(enrollment => enrollment.DivisionId == day.DivisionId && enrollment.state
                && enrollment.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado)
            .ToListAsync();
        var enrollmentIds = enrollments.Select(enrollment => enrollment.Id).ToList();
        var evaluations = await db.DivisionExams.AsNoTracking()
            .Where(evaluation => evaluation.DivisionId == day.DivisionId && evaluation.state)
            .ToListAsync();
        var evaluationIds = evaluations.Select(item => item.Id).ToList();
        var grades = await db.Grades.AsNoTracking()
            .Where(grade => grade.state && enrollmentIds.Contains(grade.FileDivisionId))
            .ToListAsync();
        var recoveryStudents = await db.DivisionExamRecoveryStudents.AsNoTracking()
            .Where(item => evaluationIds.Contains(item.DivisionExamId)
                && enrollmentIds.Contains(item.FileDivisionId))
            .ToListAsync();
        var courseAttendance = await db.Attendances.AsNoTracking()
            .Where(item => item.state && item.AttendanceDay.state
                && enrollmentIds.Contains(item.FileDivisionId)
                && item.Status != EnumAttendanceStatus.Pendiente)
            .ToListAsync();

        foreach (var enrollment in enrollments)
            enrollment.StudentFileSubjectStatus = CourseStatusCalculator.Calculate(
                enrollment.Id, evaluations, grades, recoveryStudents, courseAttendance);

        await db.SaveChangesAsync();
        return Ok("Guardado", "Asistencia actualizada.");
    }

    private static ResponseDTO<T> Ok<T>(T value, string message) => new() { Object = value, Message = message, StatusCode = HttpStatusCode.OK };
    private static ResponseDTO<T> Error<T>(HttpStatusCode status, string message) => new() { Object = default!, Message = message, StatusCode = status };
}
