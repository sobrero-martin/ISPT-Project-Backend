using BD;
using BD.Entities;
using DTO.DTOs.CoursesDTO;
using DTO.DTOs.DTO_Response;
using Microsoft.EntityFrameworkCore;
using Repositorio.Implementations.Courses;
using System.Net;

namespace Repositorio.Repository.Courses;

public class GradesRepository : IGradesRepository
{
    private readonly AppDbContext bbdd;
    public GradesRepository(AppDbContext bbdd) => this.bbdd = bbdd;

    public async Task<ResponseDTO<List<CourseGradeDTO>>> GetGrades(long evaluationId)
    {
        try
        {
            var evaluation = await bbdd.DivisionExams.AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == evaluationId && e.state);
            if (evaluation == null)
                throw new Exception("NotFound");

            var recoveryStudentIds = evaluation.Type == DTO.ENUM.EnumExamTypes.Recuperatorio
                ? await bbdd.DivisionExamRecoveryStudents.AsNoTracking()
                    .Where(item => item.DivisionExamId == evaluationId)
                    .Select(item => item.FileDivisionId)
                    .ToListAsync()
                : null;

            var rows = await bbdd.FileDivisions.AsNoTracking()
                .Where(fd => fd.DivisionId == evaluation.DivisionId && fd.state && fd.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado)
                .OrderBy(fd => fd.FileCurriculum.File.Code)
                .Select(fd => new CourseGradeDTO
                {
                    FileDivisionId = fd.Id,
                    FileCode = fd.FileCurriculum.File.Code,
                    StudentName = fd.FileCurriculum.File.Student.Lastname + ", " + fd.FileCurriculum.File.Student.Firstname,
                    Grade = bbdd.Grades.Where(g => g.DivisionExamId == evaluationId && g.FileDivisionId == fd.Id && g.state)
                        .Select(g => (int?)g.GradeNumber).FirstOrDefault(),
                    OriginalGrade = evaluation.RecoveredEvaluationId.HasValue
                        ? bbdd.Grades.Where(g => g.DivisionExamId == evaluation.RecoveredEvaluationId.Value && g.FileDivisionId == fd.Id && g.state)
                            .Select(g => (int?)g.GradeNumber).FirstOrDefault()
                        : null,
                    IsRecovery = evaluation.Type == DTO.ENUM.EnumExamTypes.Recuperatorio
                }).ToListAsync();

            if (recoveryStudentIds != null)
                rows = rows.Where(row => recoveryStudentIds.Contains(row.FileDivisionId)).ToList();

            return new ResponseDTO<List<CourseGradeDTO>>()
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Estudiantes y notas cargados.",
                Object = rows
            };
        }
        catch (Exception ex)
        {
            if (ex.Message == "NotFound")
                return new ResponseDTO<List<CourseGradeDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No se encontró la instancia evaluativa.",
                    Object = null
                };

            return new ResponseDTO<List<CourseGradeDTO>>
            {
                StatusCode = System.Net.HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<string>> SaveGrades(long evaluationId, List<CourseGradeUpdateDTO> grades)
    {
        using var transaction = await bbdd.Database.BeginTransactionAsync();
        try
        {
            var evaluation = await bbdd.DivisionExams.FirstOrDefaultAsync(e => e.Id == evaluationId && e.state);
            if (evaluation == null)
                throw new Exception("NotFound");

            if (await bbdd.Divisions.AnyAsync(division => division.Id == evaluation.DivisionId
                && division.DivisionState == "Closed"))
                throw new Exception("DivisionClosed");

            var enrollments = await bbdd.FileDivisions
                .Where(fd => fd.DivisionId == evaluation.DivisionId && fd.state && fd.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado)
                .ToListAsync();

            var enrollmentIds = enrollments.Select(enrollment => enrollment.Id).ToList();
            var existingGrades = await bbdd.Grades.Where(g => g.DivisionExamId == evaluationId && g.state).ToListAsync();
            var registeredRecoveryStudentIds = evaluation.Type == DTO.ENUM.EnumExamTypes.Recuperatorio
                ? await bbdd.DivisionExamRecoveryStudents.Where(item => item.DivisionExamId == evaluationId)
                    .Select(item => item.FileDivisionId).ToListAsync()
                : null;

            foreach (var update in grades)
            {
                if (!enrollmentIds.Contains(update.FileDivisionId)
                    || (registeredRecoveryStudentIds != null && !registeredRecoveryStudentIds.Contains(update.FileDivisionId))
                    || (update.Grade.HasValue && (update.Grade < 1 || update.Grade > 10)))
                    throw new Exception("NotValid");
            }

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
                    existing.GradeNumber = (short)update.Grade.Value;
                else
                    bbdd.Grades.Add(new Grade { FileDivisionId = update.FileDivisionId, DivisionExamId = evaluationId, GradeNumber = (short)update.Grade.Value, state = true });
            }

            await bbdd.SaveChangesAsync();

            var evaluations = await bbdd.DivisionExams.AsNoTracking()
                .Where(item => item.DivisionId == evaluation.DivisionId && item.state)
                .ToListAsync();
            var evaluationIds = evaluations.Select(item => item.Id).ToList();
            var courseGrades = await bbdd.Grades.AsNoTracking()
                .Where(grade => grade.state && enrollmentIds.Contains(grade.FileDivisionId))
                .ToListAsync();
            var recoveryStudents = await bbdd.DivisionExamRecoveryStudents.AsNoTracking()
                .Where(item => evaluationIds.Contains(item.DivisionExamId)
                    && enrollmentIds.Contains(item.FileDivisionId))
                .ToListAsync();
            var courseAttendance = await bbdd.Attendances.AsNoTracking()
                .Where(item => item.state && item.AttendanceDay.state
                    && enrollmentIds.Contains(item.FileDivisionId)
                    && item.Status != DTO.ENUM.EnumAttendanceStatus.Pendiente)
                .ToListAsync();

            foreach (var enrollment in enrollments)
            {
                enrollment.StudentFileSubjectStatus = CourseStatusCalculator.Calculate(
                    enrollment.Id, evaluations, courseGrades, recoveryStudents, courseAttendance);
            }

            await bbdd.SaveChangesAsync();
            await transaction.CommitAsync();
            return new ResponseDTO<string>()
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Notas guardadas correctamente.",
                Object = "Notas guardadas."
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
                    Message = "No se encontró la instancia evaluativa.",
                    Object = null
                };
            if (ex.Message == "NotValid")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "Una de las notas o inscripciones enviadas no es válida. Las notas deben estar entre 1 y 10.",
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
