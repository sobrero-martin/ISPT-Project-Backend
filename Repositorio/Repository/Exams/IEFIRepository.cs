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
        private readonly AppDbContext bbdd;

        public IEFIRepository(AppDbContext bbdd)
        {
            this.bbdd = bbdd;
        }

        public async Task<ResponseDTO<List<IEFIDivisionStudentDTO>>> GetStudents(long divisionId, long? studentPersonId = null, long? teacherId = null)
        {
            try
            {
                if (teacherId.HasValue && !await IsTeacherAssignedToDivision(divisionId, teacherId.Value))
                    throw new Exception("TeacherNotAssignedToDivision");

                var iefi = await bbdd.IEFIs.FirstOrDefaultAsync(x => x.DivisionId == divisionId && x.state);
                var evaluationIds = await bbdd.DivisionExams.AsNoTracking()
                    .Where(evaluation => evaluation.DivisionId == divisionId && evaluation.state)
                    .Select(evaluation => evaluation.Id)
                    .ToListAsync();

                var enrollments = await bbdd.FileDivisions.AsNoTracking()
                    .Where(fd => fd.DivisionId == divisionId && fd.state
                    && fd.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado
                    && (!studentPersonId.HasValue || fd.FileCurriculum.File.StudentId == studentPersonId.Value))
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
                    var grades = await bbdd.Grades.AsNoTracking()
                        .Where(grade => grade.FileDivisionId == student.Id && grade.state
                            && evaluationIds.Contains(grade.DivisionExamId))
                        .ToListAsync();

                    var attendance = await bbdd.Attendances.AsNoTracking()
                        .Where(a => a.FileDivisionId == student.Id && a.state && a.AttendanceDay.Status && a.Status != EnumAttendanceStatus.Pendiente)
                        .Select(a => a.Status).ToListAsync();

                    var ieGrade = iefi == null ? null : await bbdd.IEFIGrades.AsNoTracking()
                        .FirstOrDefaultAsync(g => g.IEFIId == iefi.Id && g.FileDivisionId == student.Id);

                    var average = grades.Count == 0 ? (double?)null : Math.Round(grades.Average(grade => (double)grade.GradeNumber), 2);
                    var percentage = attendance.Count == 0 ?
                        (double?)null : Math.Round(attendance.Count(a => a == EnumAttendanceStatus.Presente) * 100d / attendance.Count, 2);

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

                return new ResponseDTO<List<IEFIDivisionStudentDTO>>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Estudiantes de IEFI obtenidos con éxito.",
                    Object = result
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "TeacherNotAssignedToDivision")
                    return new ResponseDTO<List<IEFIDivisionStudentDTO>>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No estás asignado a esta división.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener estudiantes de IEFI: {ex.Message}");
                return new ResponseDTO<List<IEFIDivisionStudentDTO>>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Error al obtener estudiantes de IEFI.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<string>> SaveGrades(long divisionId, IEFIRegistrationDTO registration, long teacherId)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                if (!HasValidRegistrationData(registration))
                    throw new Exception("InvalidRegistrationData");

                if (!await IsTeacherAssignedToDivision(divisionId, teacherId))
                    throw new Exception("TeacherNotAssignedToDivision");

                var division = await bbdd.Divisions.FirstOrDefaultAsync(item => item.Id == divisionId);
                if (division == null)
                    throw new Exception("DivisionNotFound");
                if (division.DivisionState != "Closed")
                    throw new Exception("DivisionMustBeClosed");

                var iefi = await bbdd.IEFIs.FirstOrDefaultAsync(x => x.DivisionId == divisionId && x.state);
                if (iefi == null) throw new Exception("IEFIMustExist");
                if (iefi.IsFinalized)
                    throw new Exception("IEFIAlreadyFinalized");
                var grades = registration.Grades;
                if (grades == null || grades.Count == 0 || grades.Select(item => item.FileDivisionId).Distinct().Count() != grades.Count
                    || grades.Any(item => item.Grade.HasValue && (item.Grade < 1 || item.Grade > 10)))
                    throw new Exception("InvalidIEFIScores");

                var results = await bbdd.IEFIGrades
                    .Include(item => item.FileDivision)
                    .Where(item => item.IEFIId == iefi.Id)
                    .ToListAsync();
                var resultsByStudent = results.ToDictionary(item => item.FileDivisionId);
                if (grades.Any(item => !resultsByStudent.ContainsKey(item.FileDivisionId)))
                    throw new Exception("StudentNotRegisteredForIEFI");

                var subjectId = await bbdd.Divisions
                    .Where(item => item.Id == divisionId)
                    .Select(item => item.DivisionTemplate!.SubjectId)
                    .FirstAsync();
                var promotedStudentsWhoPassed = new HashSet<long>();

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
                        if (result.FileDivision.StudentFileSubjectStatus == EnumStudentFileSubjectStatus.Promocional)
                            promotedStudentsWhoPassed.Add(result.FileDivision.FileCurriculumId);

                        result.FileDivision.StudentFileSubjectStatus = EnumStudentFileSubjectStatus.Aprobado;
                        result.FileDivision.StudentSubjectDateExpiration = null;
                    }
                    else if (result.FileDivision != null)
                    {
                        result.FileDivision.StudentFileSubjectStatus = EnumStudentFileSubjectStatus.Regular;
                        result.FileDivision.StudentSubjectDateExpiration ??= DateTime.Today.AddYears(2);
                    }
                }

                if (promotedStudentsWhoPassed.Count > 0)
                    await RemovePendingFinalExamRegistrations(subjectId, promotedStudentsWhoPassed);

                var updatedStudentIds = grades.Select(item => item.FileDivisionId).ToHashSet();
                var hasPendingStudents = results.Any(result =>
                    !updatedStudentIds.Contains(result.FileDivisionId)
                    && !result.Grade.HasValue
                    && (result.GradeState is null or EnumFinalGradeForIEFIandFExam.Pendiente));
                if (hasPendingStudents)
                    throw new Exception("IEFIScoresIncomplete");

                iefi.RecordBook = registration.RecordBook;
                iefi.PageNumber = registration.PageNumber;
                iefi.IsFinalized = true;
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();
                return new ResponseDTO<string>()
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Nota de IEFI guardada con éxito.",
                    Object = "Nota actualizada."
                };
            }
            catch (Exception ex)
            {

                await transaction.RollbackAsync();
                if (ex.Message == "InvalidRegistrationData")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Ingresá un número de libro y folio válido (mayor que cero).",
                        Object = null
                    };
                if (ex.Message == "TeacherNotAssignedToDivision")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No estás asignado a esta división.",
                        Object = null
                    };
                if (ex.Message == "DivisionNotFound")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró el curso.",
                        Object = null
                    };
                if (ex.Message == "DivisionMustBeClosed")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "El cursado debe estar cerrado para guardar la IEFI.",
                        Object = null
                    };
                if (ex.Message == "IEFIMustExist")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró la IEFI del curso.",
                        Object = null
                    };
                if (ex.Message == "IEFIAlreadyFinalized")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "La IEFI ya fue guardada y está bloqueada hasta que el cursado se vuelva a cerrar.",
                        Object = null
                    };
                if (ex.Message == "InvalidIEFIScores")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Las notas deben ser únicas por estudiante y estar entre 1 y 10; una nota vacía indica ausencia.",
                        Object = null
                    };
                if (ex.Message == "StudentNotRegisteredForIEFI")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "La solicitud incluye estudiantes que no están inscriptos al IEFI.",
                        Object = null
                    };
                if (ex.Message == "IEFIScoresIncomplete")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Completá la nota o marcá la ausencia de cada estudiante antes de guardar la IEFI.",
                        Object = null
                    };

                Console.WriteLine($"Error al guardar notas de IEFI: {ex.Message}");
                return new ResponseDTO<string>()
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Error al guardar las notas de IEFI.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<string>> UpdateRegistrationData(long divisionId, IEFIRegistrationDTO registration, long teacherId)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                if (!HasValidRegistrationData(registration))
                    throw new Exception("InvalidRegistrationData");
                if (registration.Grades?.Count > 0)
                    throw new Exception("IEFIScoresCannotBeChanged");

                if (!await IsTeacherAssignedToDivision(divisionId, teacherId))
                    throw new Exception("TeacherNotAssignedToDivision");

                var division = await bbdd.Divisions.FirstOrDefaultAsync(item => item.Id == divisionId);
                if (division == null)
                    throw new Exception("DivisionNotFound");
                if (division.DivisionState != "Closed")
                    throw new Exception("DivisionMustBeClosed");

                var iefi = await bbdd.IEFIs.FirstOrDefaultAsync(item => item.DivisionId == divisionId && item.state);
                if (iefi == null)
                    throw new Exception("IEFIMustExist");
                if (!iefi.IsFinalized)
                    throw new Exception("IEFINotFinalized");

                var subjectId = await bbdd.Divisions
                    .Where(item => item.Id == divisionId)
                    .Select(item => item.DivisionTemplate!.SubjectId)
                    .FirstAsync();
                var studentsWhoPassed = await bbdd.IEFIGrades
                    .Where(grade => grade.IEFIId == iefi.Id
                        && grade.GradeState == EnumFinalGradeForIEFIandFExam.Aprobado)
                    .Select(grade => grade.FileDivision!.FileCurriculumId)
                    .Distinct()
                    .ToHashSetAsync();
                await RemovePendingFinalExamRegistrations(subjectId, studentsWhoPassed);

                iefi.RecordBook = registration.RecordBook;
                iefi.PageNumber = registration.PageNumber;
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();
                return new ResponseDTO<string>()
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Libro y folio actualizados.",
                    Object = "Los datos de registro de la IEFI se actualizaron correctamente."
                };
            }
            catch (Exception ex)
            {

                await transaction.RollbackAsync();
                if (ex.Message == "InvalidRegistrationData")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Ingresá un número de libro y folio válido (mayor que cero).",
                        Object = null
                    };
                if (ex.Message == "IEFIScoresCannotBeChanged")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Una IEFI registrada permite modificar únicamente el libro y el folio.",
                        Object = null
                    };
                if (ex.Message == "TeacherNotAssignedToDivision")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No estás asignado a esta división.",
                        Object = null
                    };
                if (ex.Message == "DivisionNotFound")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró el curso.",
                        Object = null
                    };
                if (ex.Message == "DivisionMustBeClosed")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "El cursado debe estar cerrado para registrar la IEFI.",
                        Object = null
                    };
                if (ex.Message == "IEFIMustExist")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró la IEFI del curso.",
                        Object = null
                    };
                if (ex.Message == "IEFINotFinalized")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "El primer registro debe guardar también las notas de la IEFI.",
                        Object = null
                    };

                Console.WriteLine($"Error al actualizar libro y folio de la IEFI: {ex.Message}");
                return new ResponseDTO<string>()
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Error al actualizar libro y folio de la IEFI.",
                    Object = null
                };
            }

        }

        private static bool HasValidRegistrationData(IEFIRegistrationDTO? registration) =>
            registration != null
            && registration.RecordBook.HasValue && registration.RecordBook.Value > 0
            && registration.PageNumber.HasValue && registration.PageNumber.Value > 0;

        private Task<bool> IsTeacherAssignedToDivision(long divisionId, long teacherId) =>
            bbdd.Divisions.AnyAsync(division => division.Id == divisionId
                && bbdd.TeacherDivisions.Any(assignment => assignment.TeacherId == teacherId
                    && assignment.DivisionId == division.DivisionTemplateId));

        public async Task<ResponseDTO<List<IEFIReadDTO>>> GetFull()
        {
            try
            {
                var iefis = await bbdd.Set<IEFI>()
                    .AsNoTracking()
                    .Where(i => i.state)
                    .Select(i => new IEFIReadDTO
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

                return new ResponseDTO<List<IEFIReadDTO>>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Listado de IEFI obtenido exitosamente.",
                    Object = iefis
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener el listado de IEFI: {ex.Message}");
                return new ResponseDTO<List<IEFIReadDTO>>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Error al obtener el listado de IEFI.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<IEFIReadDTO>> GetIEFIById(long id)
        {
            try
            {
                var iefi = await bbdd.Set<IEFI>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(i => i.Id == id && i.state);

                if (iefi == null)
                {
                    throw new Exception("IEFINotFound");
                }

                return new ResponseDTO<IEFIReadDTO>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Operación exitosa.",
                    Object = new IEFIReadDTO
                    {
                        Id = iefi.Id,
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

                if (ex.Message == "IEFINotFound")
                    return new ResponseDTO<IEFIReadDTO>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró el IEFI solicitado.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener el IEFI con ID {id}: {ex.Message}");
                return new ResponseDTO<IEFIReadDTO>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al consultar el IEFI.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<string>> Post(IEFIPostDTO iefi)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var iefiEntity = new IEFI
                {
                    Id = iefi.Id,
                    DivisionId = iefi.DivisionId,
                    Date = iefi.Date,
                    Time = iefi.Time,
                    RecordBook = iefi.RecordBook,
                    PageNumber = iefi.PageNumber
                };

                bbdd.Set<IEFI>().Add(iefiEntity);
                await bbdd.SaveChangesAsync();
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
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var existingIEFI = await bbdd.Set<IEFI>().FindAsync(iefi.Id);
                if (existingIEFI == null || !existingIEFI.state)
                {
                    throw new Exception("IEFINotFound");
                }

                existingIEFI.DivisionId = iefi.DivisionId;
                existingIEFI.Date = iefi.Date;
                existingIEFI.Time = iefi.Time;
                existingIEFI.RecordBook = iefi.RecordBook;
                existingIEFI.PageNumber = iefi.PageNumber;

                await bbdd.SaveChangesAsync();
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
                if (ex.Message == "IEFINotFound")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró el IEFI especificado.",
                        Object = null
                    };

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
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var iefi = await bbdd.Set<IEFI>().FirstOrDefaultAsync(i => i.Id == id && i.state);
                if (iefi == null)
                {
                    throw new Exception("IEFINotFound");
                }

                iefi.state = false;
                await bbdd.SaveChangesAsync();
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
                if (ex.Message == "IEFINotFound")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "El IEFI que se desea eliminar no existe.",
                        Object = null
                    };

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al eliminar el IEFI.",
                    Object = null
                };
            }
        }

        private async Task RemovePendingFinalExamRegistrations(long subjectId, HashSet<long> fileCurriculumIds)
        {
            if (fileCurriculumIds.Count == 0)
                return;

            var registrationsToRemove = await bbdd.FinalExamGrades
                .Where(grade => grade.state
                    && grade.Grade == null
                    && grade.GradeState == EnumFinalGradeForIEFIandFExam.Pendiente
                    && grade.FinalExam!.SubjectId == subjectId
                    && fileCurriculumIds.Contains(grade.FileDivision!.FileCurriculumId))
                .ToListAsync();
            bbdd.FinalExamGrades.RemoveRange(registrationsToRemove);
        }
    }
}
