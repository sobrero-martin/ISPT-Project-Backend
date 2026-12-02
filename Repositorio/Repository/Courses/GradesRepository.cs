using BD;
using BD.Entidades;
using DTO.DTOs.CoursesDTO;
using DTO.DTOs.DTO_Response;
using Microsoft.EntityFrameworkCore;
using Repositorio.Implementations.Courses;
using System.Net;

namespace Repositorio.Repository.Courses;

public class GradesRepository : IGradesRepository
{
    private readonly AppDbContext db;
    public GradesRepository(AppDbContext db) => this.db = db;

    public async Task<ResponseDTO<List<CourseGradeDTO>>> GetGrades(long evaluationId)
    {
        var evaluation = await db.DivisionExams.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == evaluationId && e.state);
        if (evaluation == null)
            return Error<List<CourseGradeDTO>>(HttpStatusCode.NotFound, "No se encontró la instancia evaluativa.");

        var recoveryStudentIds = evaluation.Type == DTO.ENUM.EnumExamTypes.Recuperatorio
            ? await db.DivisionExamRecoveryStudents.AsNoTracking()
                .Where(item => item.DivisionExamId == evaluationId)
                .Select(item => item.FileDivisionId)
                .ToListAsync()
            : null;
        var rows = await db.FileDivisions.AsNoTracking()
            .Where(fd => fd.DivisionId == evaluation.DivisionId && fd.state && fd.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado)
            .OrderBy(fd => fd.FileCurriculum.File.Code)
            .Select(fd => new CourseGradeDTO
            {
                FileDivisionId = fd.Id,
                FileCode = fd.FileCurriculum.File.Code,
                StudentName = fd.FileCurriculum.File.Student.Lastname + ", " + fd.FileCurriculum.File.Student.Firstname,
                Grade = db.Grades.Where(g => g.DivisionExamId == evaluationId && g.FileDivisionId == fd.Id && g.state)
                    .Select(g => (short?)g.GradeNumber).FirstOrDefault(),
                OriginalGrade = evaluation.RecoveredEvaluationId.HasValue
                    ? db.Grades.Where(g => g.DivisionExamId == evaluation.RecoveredEvaluationId.Value && g.FileDivisionId == fd.Id && g.state)
                        .Select(g => (short?)g.GradeNumber).FirstOrDefault()
                    : null,
                IsRecovery = evaluation.Type == DTO.ENUM.EnumExamTypes.Recuperatorio
            }).ToListAsync();

        if (recoveryStudentIds != null)
            rows = rows.Where(row => recoveryStudentIds.Contains(row.FileDivisionId)).ToList();
        return Ok(rows, "Estudiantes y notas cargados.");
    }

    public async Task<ResponseDTO<string>> SaveGrades(long evaluationId, List<CourseGradeUpdateDTO> grades)
    {
        var evaluation = await db.DivisionExams.FirstOrDefaultAsync(e => e.Id == evaluationId && e.state);
        if (evaluation == null)
            return Error<string>(HttpStatusCode.NotFound, "No se encontró la instancia evaluativa.");

        var enrollments = await db.FileDivisions
            .Where(fd => fd.DivisionId == evaluation.DivisionId && fd.state && fd.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado)
            .ToListAsync();
        var enrollmentIds = enrollments.Select(enrollment => enrollment.Id).ToList();
        var existingGrades = await db.Grades.Where(g => g.DivisionExamId == evaluationId && g.state).ToListAsync();
        var registeredRecoveryStudentIds = evaluation.Type == DTO.ENUM.EnumExamTypes.Recuperatorio
            ? await db.DivisionExamRecoveryStudents.Where(item => item.DivisionExamId == evaluationId)
                .Select(item => item.FileDivisionId).ToListAsync()
            : null;

        foreach (var update in grades)
        {
            if (!enrollmentIds.Contains(update.FileDivisionId)
                || (registeredRecoveryStudentIds != null && !registeredRecoveryStudentIds.Contains(update.FileDivisionId))
                || (update.Grade.HasValue && (update.Grade < 1 || update.Grade > 10)))
                return Error<string>(HttpStatusCode.BadRequest, "Una de las notas o inscripciones enviadas no es válida. Las notas deben estar entre 1 y 10.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        foreach (var update in grades)
        {
            var existing = existingGrades.FirstOrDefault(g => g.FileDivisionId == update.FileDivisionId);
            if (update.Grade is null)
            {
                if (evaluation.Type == DTO.ENUM.EnumExamTypes.Recuperatorio && existing != null)
                    existing.state = false;
                continue;
            }

            if (existing != null)
                existing.GradeNumber = update.Grade.Value;
            else
                db.Grades.Add(new Grade { FileDivisionId = update.FileDivisionId, DivisionExamId = evaluationId, GradeNumber = update.Grade.Value, state = true });
        }

        await db.SaveChangesAsync();

        var evaluations = await db.DivisionExams.AsNoTracking()
            .Where(item => item.DivisionId == evaluation.DivisionId && item.state)
            .ToListAsync();
        var evaluationIds = evaluations.Select(item => item.Id).ToList();
        var courseGrades = await db.Grades.AsNoTracking()
            .Where(grade => grade.state && enrollmentIds.Contains(grade.FileDivisionId))
            .ToListAsync();
        var recoveryStudents = await db.DivisionExamRecoveryStudents.AsNoTracking()
            .Where(item => evaluationIds.Contains(item.DivisionExamId)
                && enrollmentIds.Contains(item.FileDivisionId))
            .ToListAsync();
        var courseAttendance = await db.Attendances.AsNoTracking()
            .Where(item => item.state && item.AttendanceDay.state
                && enrollmentIds.Contains(item.FileDivisionId)
                && item.Status != DTO.ENUM.EnumAttendanceStatus.Pendiente)
            .ToListAsync();

        foreach (var enrollment in enrollments)
        {
            enrollment.StudentFileSubjectStatus = CourseStatusCalculator.Calculate(
                enrollment.Id, evaluations, courseGrades, recoveryStudents, courseAttendance);
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok("Notas guardadas.", "Notas guardadas correctamente.");
    }

    private static ResponseDTO<T> Ok<T>(T value, string message) => new() { Object = value, Message = message, StatusCode = HttpStatusCode.OK };
    private static ResponseDTO<T> Error<T>(HttpStatusCode status, string message) => new() { Object = default!, Message = message, StatusCode = status };
}
