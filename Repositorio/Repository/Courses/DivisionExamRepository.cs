using BD;
using BD.Entities;
using DTO.DTOs.CoursesDTO;
using DTO.DTOs.DTO_Response;
using DTO.ENUM;
using Microsoft.EntityFrameworkCore;
using Repositorio.Implementations.Courses;
using System.Net;

namespace Repositorio.Repository.Courses
{
    public class DivisionExamRepository : IDivisionExamRepository
    {
        private readonly AppDbContext bbdd;

        public DivisionExamRepository(AppDbContext bbdd)
        {
            this.bbdd = bbdd;
        }

        public async Task<ResponseDTO<List<DivisionExamReadDTO>>> GetAllEvaluations(long divisionId)
        {
            try
            {
                return new ResponseDTO<List<DivisionExamReadDTO>>()
                {
                    Message = "¡Operación exitosa!",
                    Object = await bbdd.DivisionExams.Where(de => de.DivisionId == divisionId && de.state).Select(r => new DivisionExamReadDTO
                    {
                        Id = r.Id,
                        Date = r.Date,
                        Number = r.Number,
                        Type = r.Type.ToString(),
                        RecoveredEvaluationId = r.RecoveredEvaluationId,
                    }).AsNoTracking().ToListAsync(),
                    StatusCode = HttpStatusCode.OK
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener instancias evaluativas: {ex.Message}");

                return new ResponseDTO<List<DivisionExamReadDTO>>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al obtener las instancias evaluativas.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<string>> CreateEvaluation(DivisionExamPostDTO divisionExamDTO)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                if (await bbdd.Divisions.AnyAsync(division => division.Id == divisionExamDTO.DivisionId
                    && division.DivisionState == "Closed"))
                    throw new Exception("DivisionClosed");

                if (!Enum.IsDefined(divisionExamDTO.Type))
                    throw new Exception("NotValid");

                DivisionExam? recoveredEvaluation = null;
                if (divisionExamDTO.Type == EnumExamTypes.Recuperatorio)
                {
                    if (!divisionExamDTO.RecoveredEvaluationId.HasValue)
                        throw new Exception("NotRecoveryExamSelected");

                    recoveredEvaluation = await bbdd.DivisionExams.FirstOrDefaultAsync(item =>
                        item.Id == divisionExamDTO.RecoveredEvaluationId.Value
                        && item.DivisionId == divisionExamDTO.DivisionId
                        && item.state);
                    if (recoveredEvaluation == null || recoveredEvaluation.Type == EnumExamTypes.Recuperatorio)
                        throw new Exception("NotValidForRecovery");

                    if (await bbdd.DivisionExams.AnyAsync(item => item.state
                        && item.Type == EnumExamTypes.Recuperatorio
                        && item.RecoveredEvaluationId == recoveredEvaluation.Id))
                        throw new Exception("AlreadyAnRecoveryExists");
                }
                else if (divisionExamDTO.RecoveredEvaluationId.HasValue)
                    throw new Exception("OnlyOneRecovery");

                var divisionExam = new DivisionExam
                {
                    DivisionId = divisionExamDTO.DivisionId,
                    Date = divisionExamDTO.Date,
                    Type = divisionExamDTO.Type,
                    Number = recoveredEvaluation?.Number ?? divisionExamDTO.Number,
                    RecoveredEvaluationId = recoveredEvaluation?.Id,
                    state = true
                };

                bbdd.DivisionExams.Add(divisionExam);
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.Created,
                    Message = "¡Operación exitosa!",
                    Object = $"¡Instancia evaluativa creada con éxito!"
                };
            }
            catch (Exception ex)
            {

                Console.WriteLine($"Error al crear la instancia evaluativa: {ex.Message}");
                await transaction.RollbackAsync();
                if (ex.Message == "DivisionClosed")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.Conflict,
                        Message = "El curso está cerrado y no admite cambios.",
                        Object = null
                    };
                if (ex.Message == "NotValid")
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "El tipo de instancia evaluativa no es válido.",
                        Object = null
                    };
                if (ex.Message == "NotRecoveryExamSelected")
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "Seleccioná la instancia evaluativa que se va a recuperar.",
                        Object = null
                    };
                if (ex.Message == "NotValidForRecovery")
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "La instancia original no es válida para recuperar.",
                        Object = null
                    };
                if (ex.Message == "AlreadyAnRecoveryExists")
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "Ya existe un recuperatorio para esta instancia.",
                        Object = null
                    };
                if (ex.Message == "OnlyOneRecovery")
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "Solo un recuperatorio puede vincularse a otra instancia.",
                        Object = null
                    };


                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al crear la instancia evaluativa.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<string>> DeleteEvaluation(long evaluationId)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var divisionExam = await bbdd.DivisionExams.FirstOrDefaultAsync(de => de.Id == evaluationId);
                if (divisionExam == null) throw new Exception("NotFound");

                if (await bbdd.Divisions.AnyAsync(division => division.Id == divisionExam.DivisionId
                    && division.DivisionState == "Closed"))
                    throw new Exception("DivisionClosed");

                if (divisionExam.Type != EnumExamTypes.Recuperatorio
                    && await bbdd.DivisionExams.AnyAsync(item => item.state && item.RecoveredEvaluationId == evaluationId))
                    throw new Exception("NotValid");

                divisionExam.state = false;
                if (divisionExam.Type == EnumExamTypes.Recuperatorio)
                {
                    var registrations = await bbdd.DivisionExamRecoveryStudents
                        .Where(item => item.DivisionExamId == divisionExam.Id)
                        .ToListAsync();
                    bbdd.DivisionExamRecoveryStudents.RemoveRange(registrations);
                }

                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "¡Operación exitosa!",
                    Object = $"¡Instancia evaluativa eliminada con éxito!"
                };
            }
            catch (Exception ex)
            {

                Console.WriteLine($"Error al eliminar la instancia evaluativa: {ex.Message}");
                await transaction.RollbackAsync();
                if (ex.Message == "DivisionClosed")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.Conflict,
                        Message = "El curso está cerrado y no admite cambios.",
                        Object = null
                    };
                if (ex.Message == "NotValid")
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "No se puede eliminar una instancia que tiene un recuperatorio asociado.",
                        Object = null
                    };


                if (ex.Message.Contains("NotFound"))
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.NotFound,
                        Message = "La instancia evaluativa que se desea eliminar no existe.",
                        Object = null
                    };

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al intentar eliminar la instancia evaluativa.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<List<RecoveryStudentDTO>>> GetRecoveryStudents(long evaluationId)
        {
            try
            {
                var recovery = await bbdd.DivisionExams.AsNoTracking()
                    .FirstOrDefaultAsync(item => item.Id == evaluationId && item.state
                        && item.Type == EnumExamTypes.Recuperatorio && item.RecoveredEvaluationId.HasValue);
                if (recovery == null)
                    throw new Exception("NotFound");

                var originalGrades = await bbdd.Grades.AsNoTracking()
                    .Where(grade => grade.DivisionExamId == recovery.RecoveredEvaluationId && grade.state)
                    .ToListAsync();
                var selectedIds = await bbdd.DivisionExamRecoveryStudents.AsNoTracking()
                    .Where(item => item.DivisionExamId == recovery.Id)
                    .Select(item => item.FileDivisionId)
                    .ToListAsync();
                var enrollments = await bbdd.FileDivisions.AsNoTracking()
                    .Where(fileDivision => fileDivision.DivisionId == recovery.DivisionId
                        && fileDivision.state
                        && fileDivision.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado)
                    .OrderBy(fileDivision => fileDivision.FileCurriculum.File.Code)
                    .Select(fileDivision => new RecoveryStudentDTO
                    {
                        FileDivisionId = fileDivision.Id,
                        FileCode = fileDivision.FileCurriculum.File.Code,
                        StudentName = fileDivision.FileCurriculum.File.Student.Lastname + ", " + fileDivision.FileCurriculum.File.Student.Firstname
                    })
                    .ToListAsync();

                var rows = enrollments.Select(enrollment =>
                {
                    var originalGrade = originalGrades.FirstOrDefault(grade => grade.FileDivisionId == enrollment.FileDivisionId);
                    enrollment.OriginalGrade = originalGrade?.GradeNumber;
                    enrollment.Selected = selectedIds.Contains(enrollment.FileDivisionId);
                    return enrollment;
                }).ToList();

                return new ResponseDTO<List<RecoveryStudentDTO>>()
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Estudiantes disponibles para el recuperatorio.",
                    Object = rows
                };

            }
            catch (Exception ex)
            {

                if (ex.Message == "NotFound")
                    return new ResponseDTO<List<RecoveryStudentDTO>>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "No se encontró el recuperatorio o su instancia original.",
                        Object = null
                    };

                return new ResponseDTO<List<RecoveryStudentDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al completar la operación.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<string>> SaveRecoveryStudents(long evaluationId, List<long> fileDivisionIds)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                if (fileDivisionIds == null || fileDivisionIds.Distinct().Count() != fileDivisionIds.Count)
                    throw new Exception("NotValid");

                var recovery = await bbdd.DivisionExams.FirstOrDefaultAsync(item => item.Id == evaluationId && item.state
                    && item.Type == EnumExamTypes.Recuperatorio && item.RecoveredEvaluationId.HasValue);
                if (recovery == null)
                    throw new Exception("NotFound");

                if (await bbdd.Divisions.AnyAsync(division => division.Id == recovery.DivisionId
                    && division.DivisionState == "Closed"))
                    throw new Exception("DivisionClosed");

                var enrollments = await bbdd.FileDivisions
                    .Where(fileDivision => fileDivision.DivisionId == recovery.DivisionId
                        && fileDivision.state
                        && fileDivision.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado)
                    .Select(fileDivision => fileDivision.Id)
                    .ToListAsync();
                if (fileDivisionIds.Any(id => !enrollments.Contains(id)))
                    throw new Exception("BadRequest");

                var current = await bbdd.DivisionExamRecoveryStudents
                    .Where(item => item.DivisionExamId == recovery.Id)
                    .ToListAsync();
                var desiredIds = fileDivisionIds.ToHashSet();
                var currentIds = current.Select(item => item.FileDivisionId).ToHashSet();
                bbdd.DivisionExamRecoveryStudents.RemoveRange(current.Where(item => !desiredIds.Contains(item.FileDivisionId)));
                bbdd.DivisionExamRecoveryStudents.AddRange(fileDivisionIds
                    .Where(id => !currentIds.Contains(id))
                    .Select(id => new DivisionExamRecoveryStudent
                    {
                        DivisionExamId = recovery.Id,
                        FileDivisionId = id
                    }));
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();
                return new ResponseDTO<string>()
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Estudiantes del recuperatorio guardados.",
                    Object = "Selección guardada."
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
                if (ex.Message == "NotValid")
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "La selección de estudiantes no es válida.",
                        Object = null
                    };
                if (ex.Message == "NotFound")
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "No se encontró el recuperatorio o su instancia original.",
                        Object = null
                    };
                if (ex.Message == "BadRequest")
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "La selección incluye estudiantes que no están inscriptos en el cursado.",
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
}
