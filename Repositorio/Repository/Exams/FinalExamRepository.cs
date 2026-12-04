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
    public class FinalExamRepository : IFinalExamRepository
    {
        private readonly AppDbContext bbdd;

        private static int GetMonthIndex(DateTime date) => date.Year * 12 + date.Month;

        private static HashSet<long> GetNextTurnExamIds(IEnumerable<FinalExam> exams, DateTime latestGradedExamDate)
        {
            var firstAvailableMonth = GetMonthIndex(latestGradedExamDate) + 2;
            var firstScheduledMonth = exams
                .Select(exam => GetMonthIndex(exam.Date))
                .Where(month => month >= firstAvailableMonth)
                .DefaultIfEmpty(-1)
                .Min();

            return firstScheduledMonth < 0
                ? new HashSet<long>()
                : exams
                    .Where(exam => GetMonthIndex(exam.Date) == firstScheduledMonth
                        || GetMonthIndex(exam.Date) == firstScheduledMonth + 1)
                    .Select(exam => exam.Id)
                    .ToHashSet();
        }

        public FinalExamRepository(AppDbContext bbdd)
        {
            this.bbdd = bbdd;
        }

        public async Task<ResponseDTO<List<FinalExamStudentGradeDTO>>> GetRegisteredStudents(long finalExamId, long? teacherPersonId = null)
        {
            try
            {
                var exam = await bbdd.FinalExams.AsNoTracking()
                    .Where(item => item.Id == finalExamId && item.state)
                    .Select(item => new { item.Id, item.Date })
                    .FirstOrDefaultAsync();

                if (exam == null)
                    throw new Exception("FinalExamNotFound");

                var teacherRole = teacherPersonId.HasValue
                    ? await bbdd.FinalExamTribunals.AsNoTracking()
                        .Where(member => member.FinalExamId == finalExamId && member.PersonId == teacherPersonId.Value && member.state)
                        .Select(member => (EnumFinalExamTribunalRole?)member.FinalExamTribunalRole)
                        .FirstOrDefaultAsync()
                    : null;
                if (teacherPersonId.HasValue && !teacherRole.HasValue)
                    throw new Exception("TeacherNotAssignedToFinalExam");
                var canEditGrade = teacherRole == EnumFinalExamTribunalRole.Titular;

                var students = await bbdd.FinalExamGrades.AsNoTracking()
                    .Where(grade => grade.FinalExamId == finalExamId && grade.state)
                    .OrderBy(grade => grade.FileDivision!.FileCurriculum.File.Code)
                    .Select(grade => new FinalExamStudentGradeDTO
                    {
                        FileDivisionId = grade.FileDivisionId,
                        FileCode = grade.FileDivision!.FileCurriculum.File.Code,
                        StudentName = $"{grade.FileDivision.FileCurriculum.File.Student.Firstname} {grade.FileDivision.FileCurriculum.File.Student.Lastname}",
                        Condition = grade.FileDivision.StudentFileSubjectStatus == EnumStudentFileSubjectStatus.Regular
                            && grade.FileDivision.StudentSubjectDateExpiration.HasValue
                            && grade.FileDivision.StudentSubjectDateExpiration.Value.Date < exam.Date.Date
                                ? EnumStudentFileSubjectStatus.Libre.ToString()
                                : grade.FileDivision.StudentFileSubjectStatus.ToString(),
                        Grade = grade.Grade,
                        Result = grade.GradeState == EnumFinalGradeForIEFIandFExam.NoAsistio
                            ? "Ausente"
                            : grade.Grade.HasValue && grade.Grade.Value >= 1
                                ? grade.Grade.Value >= 4 ? "Aprobado" : "Desaprobado"
                                : grade.GradeState == EnumFinalGradeForIEFIandFExam.Pendiente
                                    ? "Por rendir"
                                    : "Desaprobado",
                        CanEditGrade = canEditGrade
                    })
                    .ToListAsync();

                return new ResponseDTO<List<FinalExamStudentGradeDTO>>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Estudiantes inscriptos a la mesa obtenidos con éxito.",
                    Object = students
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "FinalExamNotFound")
                    return new ResponseDTO<List<FinalExamStudentGradeDTO>>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró la mesa de examen.",
                        Object = null
                    };
                if (ex.Message == "TeacherNotAssignedToFinalExam")
                    return new ResponseDTO<List<FinalExamStudentGradeDTO>>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No estás asignado al tribunal de esta mesa.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener estudiantes inscriptos a la mesa: {ex.Message}");
                return new ResponseDTO<List<FinalExamStudentGradeDTO>>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "No se pudieron obtener los estudiantes de la mesa.",
                    Object = null,
                };
            }
        }

        public async Task<ResponseDTO<string>> SaveStudentGrade(long finalExamId, long fileDivisionId, int? grade, long teacherPersonId)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                if (!await bbdd.FinalExamTribunals.AnyAsync(member => member.FinalExamId == finalExamId
                    && member.PersonId == teacherPersonId
                    && member.FinalExamTribunalRole == EnumFinalExamTribunalRole.Titular
                    && member.state))
                    throw new Exception("OnlyTitularCanLoadGrades");

                if (grade.HasValue && (grade.Value < 1 || grade.Value > 10))
                    throw new Exception("GradeOutOfRange");

                var registration = await bbdd.FinalExamGrades
                    .Include(item => item.FileDivision)
                    .ThenInclude(fileDivision => fileDivision!.FileCurriculum)
                    .ThenInclude(fileCurriculum => fileCurriculum.File)
                    .Include(item => item.FinalExam)
                    .FirstOrDefaultAsync(item => item.FinalExamId == finalExamId
                        && item.FileDivisionId == fileDivisionId && item.state);
                if (registration == null)
                    throw new Exception("StudentNotRegisteredToExam");

                registration.Grade = grade;
                registration.GradeState = grade == null
                    ? EnumFinalGradeForIEFIandFExam.NoAsistio
                    : grade.Value >= 4
                        ? EnumFinalGradeForIEFIandFExam.Aprobado
                        : EnumFinalGradeForIEFIandFExam.Desaprobado;

                if (registration.GradeState == EnumFinalGradeForIEFIandFExam.Aprobado && registration.FileDivision?.FileCurriculum != null && registration.FinalExam != null)
                {
                    var fileId = registration.FileDivision.FileCurriculum.FileId;
                    var subjectFileDivisions = await bbdd.FileDivisions
                        .Where(fileDivision => fileDivision.state
                            && fileDivision.FileCurriculum.FileId == fileId
                            && fileDivision.Division!.DivisionTemplate!.SubjectId == registration.FinalExam.SubjectId)
                        .ToListAsync();
                    foreach (var fileDivision in subjectFileDivisions)
                    {
                        fileDivision.StudentFileSubjectStatus = EnumStudentFileSubjectStatus.Aprobado;
                        fileDivision.StudentSubjectDateExpiration = null;
                    }
                }

                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Nota de mesa guardada con éxito.",
                    Object = "Nota actualizada."
                };
            }
            catch (Exception ex)
            {

                await transaction.RollbackAsync();
                if (ex.Message == "OnlyTitularCanLoadGrades")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Solo el docente titular puede cargar las notas de esta mesa.",
                        Object = null
                    };
                if (ex.Message == "GradeOutOfRange")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "La nota debe estar entre 1 y 10.",
                        Object = null
                    };
                if (ex.Message == "StudentNotRegisteredToExam")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "El estudiante no está inscripto a esta mesa.",
                        Object = null
                    };

                Console.WriteLine($"Error al guardar nota de mesa de examen: {ex.Message}");
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "No se pudo guardar la nota de la mesa.",
                    Object = null,
                };
            }

        }

        public async Task<ResponseDTO<List<StudentFinalExamOptionDTO>>> GetStudentOptions(long fileDivisionId, long studentPersonId)
        {
            try
            {
                var enrollment = await bbdd.FileDivisions.AsNoTracking()
                    .Where(fd => fd.Id == fileDivisionId && fd.state
                        && fd.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado
                        && fd.FileCurriculum.File.StudentId == studentPersonId)
                    .Select(fd => new
                    {
                        fd.FileCurriculumId,
                        SubjectId = fd.Division!.DivisionTemplate!.SubjectId,
                        fd.StudentFileSubjectStatus,
                        fd.StudentSubjectDateExpiration
                    })
                    .FirstOrDefaultAsync();

                if (enrollment == null)
                    throw new Exception("AcceptedEnrollmentNotFound");

                var passedIEFI = await bbdd.IEFIGrades.AsNoTracking()
                    .AnyAsync(grade => grade.GradeState == EnumFinalGradeForIEFIandFExam.Aprobado
                        && grade.Grade >= 7
                        && grade.FileDivision!.state
                        && grade.FileDivision.FileCurriculumId == enrollment.FileCurriculumId
                        && grade.IEFI!.state
                        && grade.IEFI.Division!.state
                        && grade.IEFI.Division.DivisionTemplate!.SubjectId == enrollment.SubjectId);

                var exams = await bbdd.FinalExams.AsNoTracking()
                    .Where(exam => exam.state && exam.SubjectId == enrollment.SubjectId)
                    .Include(exam => exam.Subject)
                    .ToListAsync();

                var examIds = exams.Select(exam => exam.Id).ToList();

                var registrations = await bbdd.FinalExamGrades.AsNoTracking()
                    .Where(grade => grade.state && examIds.Contains(grade.FinalExamId)
                        && grade.FileDivision!.FileCurriculumId == enrollment.FileCurriculumId
                        && grade.FinalExam!.SubjectId == enrollment.SubjectId
                        && grade.Grade == null && grade.GradeState == EnumFinalGradeForIEFIandFExam.Pendiente)
                    .Select(grade => new { grade.FinalExamId, grade.FileDivisionId })
                    .ToListAsync();

                var activeRegistration = registrations.FirstOrDefault();

                var now = DateTime.Now;
                var latestGradedExam = await bbdd.FinalExamGrades.AsNoTracking()
                    .Where(grade => grade.state
                        && grade.FileDivision!.FileCurriculumId == enrollment.FileCurriculumId
                        && grade.FinalExam!.SubjectId == enrollment.SubjectId
                        && grade.GradeState != EnumFinalGradeForIEFIandFExam.Pendiente)
                    .OrderByDescending(grade => grade.FinalExam!.Date)
                    .ThenByDescending(grade => grade.FinalExam!.Time)
                    .Select(grade => new { grade.FinalExam!.Date, grade.FinalExam.Time })
                    .FirstOrDefaultAsync();

                var upcomingExams = exams.Where(exam => exam.Date.Date > now.Date
                        || (exam.Date.Date == now.Date && exam.Time > TimeOnly.FromDateTime(now))
                        || activeRegistration?.FinalExamId == exam.Id)
                    .OrderBy(exam => exam.Date).ThenBy(exam => exam.Time).ToList();

                var nextTurnExamIds = latestGradedExam == null
                    ? new HashSet<long>()
                    : GetNextTurnExamIds(upcomingExams.Where(exam => exam.Date.Date > now.Date
                        || (exam.Date.Date == now.Date && exam.Time > TimeOnly.FromDateTime(now))), latestGradedExam.Date);

                var visibleExamIds = upcomingExams.Select(exam => exam.Id).ToHashSet();

                var tribunals = await bbdd.FinalExamTribunals.AsNoTracking()
                    .Where(member => visibleExamIds.Contains(member.FinalExamId) && member.state)
                    .Include(member => member.Person)
                    .ToListAsync();

                var options = exams.Where(exam => visibleExamIds.Contains(exam.Id)).Select(exam => new StudentFinalExamOptionDTO
                {
                    Id = exam.Id,
                    SubjectId = exam.SubjectId,
                    SubjectName = exam.Subject!.Name,
                    Date = exam.Date,
                    Time = exam.Time,
                    StudentCondition = enrollment.StudentFileSubjectStatus == EnumStudentFileSubjectStatus.SinCursar
                        || (enrollment.StudentFileSubjectStatus == EnumStudentFileSubjectStatus.Regular
                            && enrollment.StudentSubjectDateExpiration.HasValue
                            && enrollment.StudentSubjectDateExpiration.Value.Date < exam.Date.Date)
                            ? EnumStudentFileSubjectStatus.Libre.ToString()
                            : enrollment.StudentFileSubjectStatus.ToString(),
                    IsRegistered = activeRegistration?.FinalExamId == exam.Id,
                    RegisteredFileDivisionId = activeRegistration?.FinalExamId == exam.Id ? activeRegistration.FileDivisionId : null,
                    IsRegistrationClosed = exam.Date.Date.Add(exam.Time.ToTimeSpan()).AddHours(-48) < now,
                    IsBlockedByAnotherTurn = passedIEFI
                        || (activeRegistration != null && activeRegistration.FinalExamId != exam.Id)
                        || (latestGradedExam != null && exam.Id != activeRegistration?.FinalExamId && !nextTurnExamIds.Contains(exam.Id)),
                    RegistrationBlockMessage = passedIEFI
                        ? "Aprobaste la IEFI de este espacio curricular y no podés inscribirte a una mesa de examen."
                        : activeRegistration != null && activeRegistration.FinalExamId != exam.Id
                        ? "Debés cancelar tu inscripción actual para elegir otro turno."
                        : latestGradedExam != null && !nextTurnExamIds.Contains(exam.Id)
                            ? "Ya rendiste este espacio curricular. Podrás inscribirte en el próximo turno disponible."
                            : exam.Date.Date.Add(exam.Time.ToTimeSpan()).AddHours(-48) < now
                                ? "El plazo de inscripción cerró. Solo podés inscribirte hasta 48 horas antes del examen."
                                : null,
                    Tribunal = tribunals.Where(member => member.FinalExamId == exam.Id)
                        .OrderBy(member => member.FinalExamTribunalRole)
                        .Select(member => new StudentFinalExamTribunalDTO
                        {
                            Position = member.FinalExamTribunalRole.ToString(),
                            FullName = $"{member.Person.Firstname} {member.Person.Lastname}"
                        }).ToList()
                }).OrderBy(option => option.Date).ThenBy(option => option.Time).ToList();

                return new ResponseDTO<List<StudentFinalExamOptionDTO>>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Fechas de examen disponibles obtenidas con éxito.",
                    Object = options
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "AcceptedEnrollmentNotFound")
                    return new ResponseDTO<List<StudentFinalExamOptionDTO>>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró una inscripción aceptada a este espacio curricular.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener fechas de examen del estudiante: {ex.Message}");
                return new ResponseDTO<List<StudentFinalExamOptionDTO>>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "No se pudieron obtener las fechas de examen.",
                    Object = null,
                };
            }
        }

        public async Task<ResponseDTO<string>> RegisterStudent(long finalExamId, long fileDivisionId, long studentPersonId)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var exam = await bbdd.FinalExams.FirstOrDefaultAsync(item => item.Id == finalExamId && item.state);
                var now = DateTime.Now;
                if (exam == null || exam.Date.Date < now.Date
                    || (exam.Date.Date == now.Date && exam.Time <= TimeOnly.FromDateTime(now)))
                    throw new Exception("ExamUnavailable");

                var registrationDeadline = exam.Date.Date.Add(exam.Time.ToTimeSpan()).AddHours(-48);
                if (now > registrationDeadline)
                    throw new Exception("RegistrationDeadlinePassed");

                var enrollment = await bbdd.FileDivisions.FirstOrDefaultAsync(fd => fd.Id == fileDivisionId && fd.state
                    && fd.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado
                    && fd.FileCurriculum.File.StudentId == studentPersonId
                    && fd.Division!.DivisionTemplate!.SubjectId == exam.SubjectId);
                if (enrollment == null)
                    throw new Exception("AcceptedEnrollmentNotFound");

                var passedIEFI = await bbdd.IEFIGrades.AsNoTracking()
                    .AnyAsync(grade => grade.GradeState == EnumFinalGradeForIEFIandFExam.Aprobado
                        && grade.Grade >= 7
                        && grade.FileDivision!.state
                        && grade.FileDivision.FileCurriculumId == enrollment.FileCurriculumId
                        && grade.IEFI!.state
                        && grade.IEFI.Division!.state
                        && grade.IEFI.Division.DivisionTemplate!.SubjectId == exam.SubjectId);
                if (passedIEFI)
                    throw new Exception("StudentAlreadyPassedIEFI");

                var activeRegistration = await bbdd.FinalExamGrades
                    .Include(grade => grade.FinalExam)
                    .FirstOrDefaultAsync(grade => grade.state && grade.Grade == null && grade.GradeState == EnumFinalGradeForIEFIandFExam.Pendiente
                        && grade.FileDivision!.FileCurriculumId == enrollment.FileCurriculumId
                        && grade.FinalExam!.SubjectId == exam.SubjectId);
                if (activeRegistration != null && activeRegistration.FinalExamId != finalExamId)
                    throw new Exception("RegistrationExistsForAnotherExam");
                if (activeRegistration != null)
                    throw new Exception("AlreadyRegisteredToExam");

                var latestGradedExam = await bbdd.FinalExamGrades.AsNoTracking()
                    .Where(grade => grade.state
                        && grade.FileDivision!.FileCurriculumId == enrollment.FileCurriculumId
                        && grade.FinalExam!.SubjectId == exam.SubjectId
                        && grade.GradeState != EnumFinalGradeForIEFIandFExam.Pendiente)
                    .OrderByDescending(grade => grade.FinalExam!.Date)
                    .ThenByDescending(grade => grade.FinalExam!.Time)
                    .Select(grade => new { grade.FinalExam!.Date, grade.FinalExam.Time })
                    .FirstOrDefaultAsync();
                if (latestGradedExam != null)
                {
                    var upcomingExams = await bbdd.FinalExams.AsNoTracking()
                        .Where(item => item.state && item.SubjectId == exam.SubjectId
                            && (item.Date.Date > now.Date || (item.Date.Date == now.Date && item.Time > TimeOnly.FromDateTime(now))))
                        .ToListAsync();
                    var nextTurnExamIds = GetNextTurnExamIds(upcomingExams, latestGradedExam.Date);
                    if (!nextTurnExamIds.Contains(exam.Id))
                        throw new Exception("StudentMustWaitForNextTurn");
                }

                bbdd.FinalExamGrades.Add(new FinalExamGrade
                {
                    FinalExamId = finalExamId,
                    FileDivisionId = fileDivisionId,
                    Grade = null,
                    GradeState = EnumFinalGradeForIEFIandFExam.Pendiente
                });

                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();
                return new ResponseDTO<string>()
                {
                    StatusCode = HttpStatusCode.Created,
                    Message = "Inscripción a la mesa realizada con éxito.",
                    Object = "Inscripción registrada."
                };
            }
            catch (Exception ex)
            {

                await transaction.RollbackAsync();
                if (ex.Message == "ExamUnavailable")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "La fecha de examen ya no está disponible.",
                        Object = null
                    };
                if (ex.Message == "RegistrationDeadlinePassed")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "El plazo de inscripción cerró. Solo podés inscribirte hasta 48 horas antes del examen.",
                        Object = null
                    };
                if (ex.Message == "AcceptedEnrollmentNotFound")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No tenés una inscripción aceptada a este espacio curricular.",
                        Object = null
                    };
                if (ex.Message == "StudentAlreadyPassedIEFI")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Aprobaste la IEFI de este espacio curricular y no podés inscribirte a una mesa de examen.",
                        Object = null
                    };
                if (ex.Message == "RegistrationExistsForAnotherExam")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Ya estás inscripto a otro turno de este espacio curricular. Cancelá esa inscripción para elegir un turno nuevo.",
                        Object = null
                    };
                if (ex.Message == "AlreadyRegisteredToExam")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Ya estás inscripto a esta mesa.",
                        Object = null
                    };
                if (ex.Message == "StudentMustWaitForNextTurn")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Ya rendiste este espacio curricular. Podrás inscribirte en el próximo turno disponible.",
                        Object = null
                    };

                Console.WriteLine($"Error al inscribir estudiante a mesa: {ex.Message}");
                return new ResponseDTO<string>()
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "No se pudo realizar la inscripción.",
                    Object = null
                };
            }

        }

        public async Task<ResponseDTO<string>> CancelStudentRegistration(long finalExamId, long fileDivisionId, long studentPersonId)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var registration = await bbdd.FinalExamGrades
                    .Include(grade => grade.FinalExam)
                    .Include(grade => grade.FileDivision)
                    .ThenInclude(enrollment => enrollment!.FileCurriculum)
                    .FirstOrDefaultAsync(grade => grade.FinalExamId == finalExamId
                        && grade.FileDivisionId == fileDivisionId && grade.state
                        && grade.Grade == null && grade.GradeState == EnumFinalGradeForIEFIandFExam.Pendiente
                        && grade.FileDivision!.FileCurriculum.File.StudentId == studentPersonId);
                if (registration == null)
                    throw new Exception("CancellableRegistrationNotFound");

                bbdd.FinalExamGrades.Remove(registration);
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();
                return new ResponseDTO<string>()
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Inscripción cancelada con éxito.",
                    Object = "Inscripción cancelada."
                };
            }
            catch (Exception ex)
            {

                await transaction.RollbackAsync();
                if (ex.Message == "CancellableRegistrationNotFound")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró una inscripción cancelable.",
                        Object = null
                    };

                Console.WriteLine($"Error al cancelar inscripción a mesa: {ex.Message}");
                return new ResponseDTO<string>()
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "No se pudo cancelar la inscripción.",
                    Object = null
                };
            }

        }

        public async Task<ResponseDTO<List<FinalExamReadDTO>>> GetFull(long? teacherPersonId = null)
        {
            try
            {
                var examsQuery = bbdd.Set<FinalExam>()
                    .AsNoTracking()
                    .Where(fe => fe.state);
                if (teacherPersonId.HasValue)
                {
                    examsQuery = examsQuery.Where(exam => bbdd.FinalExamTribunals.Any(member =>
                        member.FinalExamId == exam.Id && member.PersonId == teacherPersonId.Value && member.state));
                }

                var exams = await examsQuery
                    .Select(e => new FinalExamReadDTO
                    {
                        Id = e.Id,
                        SubjectId = e.SubjectId,
                        SubjectName = e.Subject!.Name,
                        Date = e.Date,
                        Time = e.Time,
                        RecordBook = e.RecordBook,
                        PageNumber = e.PageNumber
                    })
                    .ToListAsync();

                return new ResponseDTO<List<FinalExamReadDTO>>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Listado de mesas de exámen obtenido exitosamente.",
                    Object = exams
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener el listado de mesas de exámen: {ex.Message}");
                return new ResponseDTO<List<FinalExamReadDTO>>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Error al obtener el listado de mesas de exámen.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<FinalExamDetailReadDTO>> GetFinalExamById(long id, long? teacherPersonId = null)
        {
            try
            {
                if (teacherPersonId.HasValue && !await bbdd.FinalExamTribunals.AnyAsync(member =>
                    member.FinalExamId == id && member.PersonId == teacherPersonId.Value && member.state))
                    throw new Exception("TeacherNotAssignedToFinalExam");

                var exam = await bbdd.Set<FinalExam>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.Id == id);

                if (exam == null)
                {
                    throw new Exception("FinalExamNotFound");
                }

                var subjectName = await bbdd.Set<Subject>()
                    .AsNoTracking()
                    .Where(subject => subject.Id == exam.SubjectId)
                    .Select(subject => subject.Name)
                    .FirstOrDefaultAsync() ?? string.Empty;

                var tribunals = await bbdd.FinalExamTribunals
                    .AsNoTracking()
                    .Where(t => t.FinalExamId == id)
                    .Select(t => new
                    {
                        t.PersonId,
                        t.FinalExamTribunalRole,
                        PersonName = t.Person.Lastname + ", " + t.Person.Firstname
                    })
                    .ToListAsync();

                var president =
                    tribunals.FirstOrDefault(t => t.FinalExamTribunalRole == EnumFinalExamTribunalRole.Titular);

                var vocals = tribunals.Where(t => t.FinalExamTribunalRole == EnumFinalExamTribunalRole.Vocal).ToList();

                var examDto = new FinalExamDetailReadDTO
                {
                    Id = exam.Id,
                    SubjectId = exam.SubjectId,
                    SubjectName = subjectName,
                    Date = exam.Date,
                    Time = exam.Time,
                    RecordBook = exam.RecordBook,
                    PageNumber = exam.PageNumber,
                    Tribunal = new FinalExamTribunalReadDTO
                    {
                        PresidentId = president?.PersonId ?? 0,
                        PresidentName = president?.PersonName ?? string.Empty,
                        Vocal1Id = vocals.Count > 0 ? vocals[0].PersonId : null,
                        Vocal1Name = vocals.Count > 0 ? vocals[0].PersonName : null,
                        Vocal2Id = vocals.Count > 1 ? vocals[1].PersonId : null,
                        Vocal2Name = vocals.Count > 1 ? vocals[1].PersonName : null
                    }
                };

                return new ResponseDTO<FinalExamDetailReadDTO>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Operación exitosa.",
                    Object = examDto
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "TeacherNotAssignedToFinalExam")
                    return new ResponseDTO<FinalExamDetailReadDTO>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No estás asignado al tribunal de esta mesa.",
                        Object = null
                    };
                if (ex.Message == "FinalExamNotFound")
                    return new ResponseDTO<FinalExamDetailReadDTO>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró la mesa de examen solicitada.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener la mesa de examen con ID {id}: {ex.Message}");

                return new ResponseDTO<FinalExamDetailReadDTO>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al consultar la mesa de examen.",
                    Object = null,
                };
            }
        }

        public async Task<ResponseDTO<string>> Post(FinalExamPostDTO exam)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var finalExamEntity = new FinalExam
                {
                    Id = exam.Id,
                    SubjectId = exam.SubjectId,
                    Date = exam.Date,
                    Time = exam.Time,
                    RecordBook = exam.RecordBook,
                    PageNumber = exam.PageNumber
                };

                bbdd.Set<FinalExam>().Add(finalExamEntity);
                await bbdd.SaveChangesAsync();

                bbdd.FinalExamTribunals.Add(new FinalExamTribunal()
                {
                    FinalExamId = finalExamEntity.Id,
                    FinalExamTribunalRole = EnumFinalExamTribunalRole.Titular,
                    PersonId = exam.Tribunal.PresidentId
                });

                if (exam.Tribunal.Vocal1Id is > 0)
                {
                    bbdd.FinalExamTribunals.Add(new FinalExamTribunal()
                    {
                        FinalExamId = finalExamEntity.Id,
                        FinalExamTribunalRole = EnumFinalExamTribunalRole.Vocal,
                        PersonId = (long)exam.Tribunal.Vocal1Id
                    });
                }

                if (exam.Tribunal.Vocal2Id is > 0)
                {
                    bbdd.FinalExamTribunals.Add(new FinalExamTribunal()
                    {
                        FinalExamId = finalExamEntity.Id,
                        FinalExamTribunalRole = EnumFinalExamTribunalRole.Vocal,
                        PersonId = (long)exam.Tribunal.Vocal2Id
                    });
                }

                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.Created,
                    Message = "Operación exitosa.",
                    Object = $"¡Mesa de examen:{finalExamEntity.Id} creada con éxito!"
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al crear la mesa de examen: {ex.Message}");
                await transaction.RollbackAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al crear la mesa de examen.",
                    Object = null,
                };
            }
        }

        public async Task<ResponseDTO<string>> Edit(FinalExamPostDTO exam)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var existingExam = await bbdd.Set<FinalExam>().FindAsync(exam.Id);

                if (existingExam == null)
                {
                    throw new Exception("FinalExamNotFound");
                }

                existingExam.SubjectId = exam.SubjectId;
                existingExam.Date = exam.Date;
                existingExam.Time = exam.Time;
                existingExam.RecordBook = exam.RecordBook;
                existingExam.PageNumber = exam.PageNumber;

                var currentTribunals = await bbdd.FinalExamTribunals
                    .Where(t => t.FinalExamId == exam.Id)
                    .ToListAsync();

                bbdd.FinalExamTribunals.RemoveRange(currentTribunals);

                var newTribunalList = new List<FinalExamTribunal>
                {
                    new()
                    {
                        FinalExamId = exam.Id,
                        FinalExamTribunalRole = EnumFinalExamTribunalRole.Titular,
                        PersonId = exam.Tribunal.PresidentId
                    }
                };

                if (exam.Tribunal.Vocal1Id is > 0)
                {
                    newTribunalList.Add(new FinalExamTribunal
                    {
                        FinalExamId = exam.Id,
                        FinalExamTribunalRole = EnumFinalExamTribunalRole.Vocal,
                        PersonId = exam.Tribunal.Vocal1Id.Value
                    });
                }

                if (exam.Tribunal.Vocal2Id is > 0)
                {
                    newTribunalList.Add(new FinalExamTribunal
                    {
                        FinalExamId = exam.Id,
                        FinalExamTribunalRole = EnumFinalExamTribunalRole.Vocal,
                        PersonId = exam.Tribunal.Vocal2Id.Value
                    });
                }

                bbdd.FinalExamTribunals.AddRange(newTribunalList);

                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Operación exitosa.",
                    Object = $"¡Mesa de examen #{exam.Id} actualizada con éxito!"
                };
            }
            catch (Exception ex)
            {

                Console.WriteLine($"Error al actualizar la mesa de examen: {ex.Message}");
                await transaction.RollbackAsync();
                if (ex.Message == "FinalExamNotFound")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró la mesa de examen especificada.",
                        Object = null
                    };


                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al actualizar la mesa de examen.",
                    Object = null,
                };
            }
        }

        public async Task<ResponseDTO<string>> Delete(long id)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var me = await bbdd.Set<FinalExam>().FirstOrDefaultAsync(f => f.Id == id);
                if (me == null) throw new Exception("FinalExamNotFound");

                me.state = false;
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "¡Operación éxitosa!",
                    Object = "¡Mesa de examen borrada con éxito!"
                };
            }
            catch (Exception e)
            {
                Console.WriteLine($"Error al eliminar la mesa de examen: {e.Message}");
                await transaction.RollbackAsync();

                if (e.Message == "FinalExamNotFound")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.NotFound,
                        Message = "La mesa de examen que se desea eliminar no existe.",
                        Object = null,
                    };

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al eliminar la mesa de examen.",
                    Object = null,
                };
            }
        }
    }
}
