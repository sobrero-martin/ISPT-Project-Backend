using BD;
using BD.Entities;
using DTO.DTOs.DTO_Response;
using DTO.ENUM;
using DTO.DTOs.ExamDTO;
using Microsoft.EntityFrameworkCore;
using Repositorio.Implementations.Exams;
using System.Net;

namespace Repositorio.Repository.Exams
{
    public class IEFIRepository : IIEFIRepository
    {
        private readonly AppDbContext context;

        public IEFIRepository(AppDbContext context)
        {
            this.context = context;
        }

        public async Task<ResponseDTO<List<IEFIDivisionStudentDTO>>> GetStudents(long divisionId, long? studentPersonId = null, long? teacherId = null)
        {
            try
            {
                if (teacherId.HasValue && !await IsTeacherAssignedToDivision(divisionId, teacherId.Value))
                    return new ResponseDTO<List<IEFIDivisionStudentDTO>>
                    {
                        StatusCode = HttpStatusCode.Forbidden,
                        Message = "No estás asignado a esta división.",
                        Object = null
                    };

                var iefi = await context.IEFIs.FirstOrDefaultAsync(x => x.DivisionId == divisionId && x.state);
                var evaluationIds = await context.DivisionExams.AsNoTracking()
                    .Where(evaluation => evaluation.DivisionId == divisionId && evaluation.state)
                    .Select(evaluation => evaluation.Id)
                    .ToListAsync();
                var enrollments = await context.FileDivisions.AsNoTracking()
                    .Where(fd => fd.DivisionId == divisionId && fd.state && fd.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado && (!studentPersonId.HasValue || fd.FileCurriculum.File.StudentId == studentPersonId.Value))
                    .Select(fd => new
                    {
                        fd.Id,
                        fd.FileCurriculum.File.Code,
                        fd.FileCurriculum.File.Student.Firstname,
                        fd.FileCurriculum.File.Student.Lastname,
                    })
                    .ToListAsync();

                var result = new List<IEFIDivisionStudentDTO>();
                foreach (var student in enrollments)
                {
                    var grades = await context.Grades.AsNoTracking()
                        .Where(grade => grade.FileDivisionId == student.Id && grade.state
                            && evaluationIds.Contains(grade.DivisionExamId))
                        .ToListAsync();
                    var attendance = await context.Attendances.AsNoTracking()
                        .Where(a => a.FileDivisionId == student.Id && a.state && a.AttendanceDay.Status && a.Status != EnumAttendanceStatus.Pendiente)
                        .Select(a => a.Status).ToListAsync();
                    var ieGrade = iefi == null ? null : await context.IEFIGrades.AsNoTracking().FirstOrDefaultAsync(g => g.IEFIId == iefi.Id && g.FileDivisionId == student.Id);
                    var average = grades.Count == 0 ? (double?)null : Math.Round(grades.Average(grade => (double)grade.GradeNumber), 2);
                    var percentage = attendance.Count == 0 ? (double?)null : Math.Round(attendance.Count(a => a == EnumAttendanceStatus.Presente) * 100d / attendance.Count, 2);
                    result.Add(new IEFIDivisionStudentDTO
                    {
                        FileDivisionId = student.Id,
                        FileCode = student.Code,
                        FirstName = student.Firstname,
                        LastName = student.Lastname,
                        Average = average,
                        AttendancePercentage = percentage,
                        IsFinalized = iefi?.IsFinalized ?? false,
                        RecordBook = iefi?.RecordBook,
                        PageNumber = iefi?.PageNumber,
                        Registered = ieGrade != null,
                        Grade = ieGrade?.Grade,
                        GradeState = ieGrade?.GradeState.ToString()
                    });
                }

                return new ResponseDTO<List<IEFIDivisionStudentDTO>> { StatusCode = HttpStatusCode.OK, Message = "Estudiantes de IEFI obtenidos con éxito.", Object = result };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener estudiantes de IEFI: {ex.Message}");
                return new ResponseDTO<List<IEFIDivisionStudentDTO>> { StatusCode = HttpStatusCode.InternalServerError, Message = "Error al obtener estudiantes de IEFI.", Object = null };
            }
        }

        public async Task<ResponseDTO<string>> SaveGrades(long divisionId, IEFIRegistrationDTO registration, long teacherId)
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            try
            {
                if (!HasValidRegistrationData(registration))
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.BadRequest, Message = "Ingresá un número de libro y folio válido (mayor que cero).", Object = null };

                if (!await IsTeacherAssignedToDivision(divisionId, teacherId))
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.Forbidden,
                        Message = "No estás asignado a esta división.",
                        Object = null
                    };

                var division = await context.Divisions.FirstOrDefaultAsync(item => item.Id == divisionId);
                if (division == null)
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.NotFound, Message = "No se encontró el curso.", Object = null };
                if (division.DivisionState != "Closed")
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.Conflict, Message = "El cursado debe estar cerrado para guardar la IEFI.", Object = null };

                var iefi = await context.IEFIs.FirstOrDefaultAsync(x => x.DivisionId == divisionId && x.state);
                if (iefi == null) return new ResponseDTO<string> { StatusCode = HttpStatusCode.NotFound, Message = "No se encontró la IEFI del curso.", Object = null };
                if (iefi.IsFinalized)
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.Conflict, Message = "La IEFI ya fue guardada y está bloqueada hasta que el cursado se vuelva a cerrar.", Object = null };
                var grades = registration.Grades;
                if (grades == null || grades.Count == 0 || grades.Select(item => item.FileDivisionId).Distinct().Count() != grades.Count
                    || grades.Any(item => item.Grade.HasValue && (item.Grade < 1 || item.Grade > 10)))
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.BadRequest, Message = "Las notas deben ser únicas por estudiante y estar entre 1 y 10; una nota vacía indica ausencia.", Object = null };

                var results = await context.IEFIGrades
                    .Include(item => item.FileDivision)
                    .Where(item => item.IEFIId == iefi.Id)
                    .ToListAsync();
                var resultsByStudent = results.ToDictionary(item => item.FileDivisionId);
                if (grades.Any(item => !resultsByStudent.ContainsKey(item.FileDivisionId)))
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.BadRequest, Message = "La solicitud incluye estudiantes que no están inscriptos al IEFI.", Object = null };

                foreach (var update in grades)
                {
                    var result = resultsByStudent[update.FileDivisionId];
                    result.Grade = update.Grade;
                    result.GradeState = update.Grade == null
                        ? EnumFinalGradeForIEFIandFExam.NoAsistio
                        : update.Grade >= 7
                            ? EnumFinalGradeForIEFIandFExam.Aprobado
                            : EnumFinalGradeForIEFIandFExam.Desaprobado;

                    if (result.FileDivision != null && result.GradeState == EnumFinalGradeForIEFIandFExam.Aprobado)
                    {
                        result.FileDivision.StudentFileSubjectStatus = EnumStudentFileSubjectStatus.Aprobado;
                        result.FileDivision.StudentSubjectDateExpiration = null;
                    }
                    else if (result.FileDivision != null)
                    {
                        result.FileDivision.StudentFileSubjectStatus = EnumStudentFileSubjectStatus.Regular;
                        result.FileDivision.StudentSubjectDateExpiration ??= DateTime.Today.AddYears(2);
                    }
                }

                var updatedStudentIds = grades.Select(item => item.FileDivisionId).ToHashSet();
                var hasPendingStudents = results.Any(result =>
                    !updatedStudentIds.Contains(result.FileDivisionId)
                    && !result.Grade.HasValue
                    && (result.GradeState is null or EnumFinalGradeForIEFIandFExam.Pendiente));
                if (hasPendingStudents)
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.BadRequest, Message = "Completá la nota o marcá la ausencia de cada estudiante antes de guardar la IEFI.", Object = null };

                iefi.RecordBook = registration.RecordBook;
                iefi.PageNumber = registration.PageNumber;
                iefi.IsFinalized = true;
                await context.SaveChangesAsync();
                await transaction.CommitAsync();
                return new ResponseDTO<string> { StatusCode = HttpStatusCode.OK, Message = "Nota de IEFI guardada con éxito.", Object = "Nota actualizada." };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                Console.WriteLine($"Error al guardar notas de IEFI: {ex.Message}");
                return new ResponseDTO<string> { StatusCode = HttpStatusCode.InternalServerError, Message = "Error al guardar las notas de IEFI.", Object = null };
            }
        }

        public async Task<ResponseDTO<string>> UpdateRegistrationData(long divisionId, IEFIRegistrationDTO registration, long teacherId)
        {
            try
            {
                if (!HasValidRegistrationData(registration))
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.BadRequest, Message = "Ingresá un número de libro y folio válido (mayor que cero).", Object = null };
                if (registration.Grades?.Count > 0)
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.BadRequest, Message = "Una IEFI registrada permite modificar únicamente el libro y el folio.", Object = null };

                if (!await IsTeacherAssignedToDivision(divisionId, teacherId))
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.Forbidden, Message = "No estás asignado a esta división.", Object = null };

                var division = await context.Divisions.FirstOrDefaultAsync(item => item.Id == divisionId);
                if (division == null)
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.NotFound, Message = "No se encontró el curso.", Object = null };
                if (division.DivisionState != "Closed")
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.Conflict, Message = "El cursado debe estar cerrado para registrar la IEFI.", Object = null };

                var iefi = await context.IEFIs.FirstOrDefaultAsync(item => item.DivisionId == divisionId && item.state);
                if (iefi == null)
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.NotFound, Message = "No se encontró la IEFI del curso.", Object = null };
                if (!iefi.IsFinalized)
                    return new ResponseDTO<string> { StatusCode = HttpStatusCode.Conflict, Message = "El primer registro debe guardar también las notas de la IEFI.", Object = null };

                iefi.RecordBook = registration.RecordBook;
                iefi.PageNumber = registration.PageNumber;
                await context.SaveChangesAsync();
                return new ResponseDTO<string> { StatusCode = HttpStatusCode.OK, Message = "Libro y folio actualizados.", Object = "Los datos de registro de la IEFI se actualizaron correctamente." };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al actualizar libro y folio de la IEFI: {ex.Message}");
                return new ResponseDTO<string> { StatusCode = HttpStatusCode.InternalServerError, Message = "Error al actualizar libro y folio de la IEFI.", Object = null };
            }
        }

        private static bool HasValidRegistrationData(IEFIRegistrationDTO? registration) =>
            registration != null
            && registration.RecordBook.HasValue && registration.RecordBook.Value > 0
            && registration.PageNumber.HasValue && registration.PageNumber.Value > 0;

        private Task<bool> IsTeacherAssignedToDivision(long divisionId, long teacherId) =>
            context.Divisions.AnyAsync(division => division.Id == divisionId
                && context.TeacherDivisions.Any(assignment => assignment.TeacherId == teacherId
                    && assignment.DivisionId == division.DivisionTemplateId));

        public async Task<ResponseDTO<List<IEFIDTO>>> GetFull()
        {
            try
            {
                var iefis = await context.Set<IEFI>()
                    .AsNoTracking()
                    .Where(i => i.state)
                    .Select(i => new IEFIDTO
                    {
                        Id = i.Id,
                        DivisionId = i.DivisionId,
                        SubjectName = i.Division!.DivisionTemplate!.Subject!.Name,
                        Date = i.Date,
                        Time = i.Time,
                        RecordBook = i.RecordBook,
                        PageNumber = i.PageNumber
                    })
                    .ToListAsync();

                return new ResponseDTO<List<IEFIDTO>>
                {
                    StatusCode = HttpStatusCode.OK,
                    Object = iefis,
                    Message = "Listado de IEFI obtenido exitosamente."
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener el listado de IEFI: {ex.Message}");
                return new ResponseDTO<List<IEFIDTO>>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Error al obtener el listado de IEFI."
                };
            }
        }

        public async Task<ResponseDTO<IEFIPostDTO>> GetIEFIById(long id)
        {
            try
            {
                var iefi = await context.Set<IEFI>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(i => i.Id == id && i.state);

                if (iefi == null)
                {
                    return new ResponseDTO<IEFIPostDTO>
                    {
                        StatusCode = HttpStatusCode.NotFound,
                        Message = "No se encontró el IEFI solicitado.",
                        Object = null
                    };
                }

                return new ResponseDTO<IEFIPostDTO>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Operación exitosa.",
                    Object = new IEFIPostDTO
                    {
                        Id = iefi.Id,
                        CreatedById = iefi.CreatedBy,
                        DivisionId = iefi.DivisionId,
                        Date = iefi.Date,
                        Time = iefi.Time,
                        RecordBook = iefi.RecordBook,
                        PageNumber = iefi.PageNumber
                    }
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener el IEFI con ID {id}: {ex.Message}");
                return new ResponseDTO<IEFIPostDTO>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al consultar el IEFI.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<string>> Post(IEFIPostDTO iefi)
        {
            using var transaction = await context.Database.BeginTransactionAsync();
            try
            {
                var iefiEntity = new IEFI
                {
                    Id = iefi.Id,
                    CreatedBy = iefi.CreatedById ?? Guid.Empty,
                    DivisionId = iefi.DivisionId,
                    Date = iefi.Date,
                    Time = iefi.Time,
                    RecordBook = iefi.RecordBook,
                    PageNumber = iefi.PageNumber
                };

                context.Set<IEFI>().Add(iefiEntity);
                await context.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.Created,
                    Message = "Operación exitosa.",
                    Object = $"¡IEFI #{iefiEntity.Id} creado con éxito!"
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al crear el IEFI: {ex.Message}");
                await transaction.RollbackAsync();
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al crear el IEFI.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<string>> Edit(IEFIPostDTO iefi)
        {
            using var transaction = await context.Database.BeginTransactionAsync();
            try
            {
                var existingIEFI = await context.Set<IEFI>().FindAsync(iefi.Id);
                if (existingIEFI == null || !existingIEFI.state)
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.NotFound,
                        Message = "No se encontró el IEFI especificado."
                    };
                }

                existingIEFI.DivisionId = iefi.DivisionId;
                existingIEFI.Date = iefi.Date;
                existingIEFI.Time = iefi.Time;
                existingIEFI.RecordBook = iefi.RecordBook;
                existingIEFI.PageNumber = iefi.PageNumber;
                existingIEFI.UpdatedBy = iefi.UpdatedById ?? iefi.CreatedById;

                await context.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Operación exitosa.",
                    Object = $"¡IEFI #{iefi.Id} actualizado con éxito!"
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al actualizar el IEFI: {ex.Message}");
                await transaction.RollbackAsync();
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al actualizar el IEFI.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<string>> Delete(long id)
        {
            using var transaction = await context.Database.BeginTransactionAsync();
            try
            {
                var iefi = await context.Set<IEFI>().FirstOrDefaultAsync(i => i.Id == id && i.state);
                if (iefi == null)
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.NotFound,
                        Message = "El IEFI que se desea eliminar no existe.",
                        Object = null
                    };
                }

                iefi.state = false;
                await context.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "¡Operación exitosa!",
                    Object = "¡IEFI eliminado con éxito!"
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al eliminar el IEFI: {ex.Message}");
                await transaction.RollbackAsync();
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al eliminar el IEFI.",
                    Object = null
                };
            }
        }
    }
}
