using BD;
using BD.Entities;
using DTO.DTOs.CareerDTO;
using DTO.DTOs.CoursesDTO;
using DTO.DTOs.CoursesDTO.InscriptionForm;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.ExamDTO;
using DTO.DTOs.SchoolYearDTO;
using DTO.ENUM;
using DTO.DTOs.StudentsDTO;
using Microsoft.EntityFrameworkCore;
using Repositorio.Implementations.Students;
using Repositorio.Repository.Courses;
using System.Net;

namespace Repositorio.Repository;

public class StudentCoursesRepository : IStudentCoursesRepository
{

    private readonly AppDbContext bbdd;

    public StudentCoursesRepository(AppDbContext bbdd)
    {
        this.bbdd = bbdd;
    }

    public async Task<ResponseDTO<List<CareerInscriptionDTO>>> GetAllAvailableCareerInscription(long studentId)
    {
        try
        {
            var activeCurriculumIds = await bbdd.FileCurriculum
                .AsNoTracking()
                .Where(fc => fc.state && fc.File.state && fc.File.StudentId == studentId && fc.File.Status == EnumStudentStatus.Activo)
                .Select(fc => fc.CurriculumId)
                .Distinct()
                .ToListAsync();

            if (activeCurriculumIds.Count == 0)
                return new ResponseDTO<List<CareerInscriptionDTO>>
                {
                    Message = "No tenés un legajo activo habilitado para inscribirte.",
                    Object = new List<CareerInscriptionDTO>(),
                    StatusCode = HttpStatusCode.OK
                };

            var careers = await bbdd.SchoolYears
                .Where(sy => activeCurriculumIds.Contains(sy.CurriculumId) && sy.StartDate.Date <= DateTime.Today && DateTime.Today <= sy.EndDate.Date)
                .Select(sy => new
                {
                    sy.CurriculumId,
                    sy.Curriculum.Career.Name,
                    sy.Curriculum.Duration,
                    sy.Curriculum.Career.Title,
                    sy.SchoolYearNumber,
                    sy.EndDate
                }).Distinct().ToListAsync();
            if (careers.Count == 0)
                throw new Exception("NotAvailable");

            return new ResponseDTO<List<CareerInscriptionDTO>>
            {
                Message = "¡Operación éxitosa!",
                Object = careers.Select(c => new CareerInscriptionDTO
                {
                    CurriculumId = c.CurriculumId,
                    CareerName = c.Name,
                    Duration = c.Duration,
                    Title = c.Title,
                    VigencyDate = c.EndDate.ToString("dd/MM/yyyy"),
                    SchoolYearNumber = c.SchoolYearNumber
                }).ToList(),
                StatusCode = HttpStatusCode.OK
            };
        }
        catch (Exception e)
        {

            if (e.Message == "NotAvailable")
                return new ResponseDTO<List<CareerInscriptionDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "¡No hay fechas de inscripción disponibles por el momento!",
                    Object = null
                };

            Console.WriteLine($"Error al intentar obtener las carreras para inscripción: " + e.Message);

            return new ResponseDTO<List<CareerInscriptionDTO>>()
            {
                Message = "¡Error al intentar obtener las carreras para inscribirse! Contacte con preceptoría.",
                Object = null,
                StatusCode = HttpStatusCode.InternalServerError
            };
        }
    }
    public async Task<ResponseDTO<InscriptionFormDTO>> GetAllSubjectsFromCareer(long curriculumId, int schoolYear, long studentId)
    {
        try
        {
            var activeFileCurriculum = await bbdd.FileCurriculum
                .AsNoTracking()
                .FirstOrDefaultAsync(fc => fc.state && fc.File.state && fc.File.StudentId == studentId &&
                    fc.CurriculumId == curriculumId && fc.File.Status == EnumStudentStatus.Activo);

            if (activeFileCurriculum == null)
                throw new Exception("NotFound");

            var cicloActuales = await bbdd.SchoolYears
                .Where(sy => sy.CurriculumId == curriculumId && sy.SchoolYearNumber == schoolYear).ToListAsync();
            var divisionesActuales = await bbdd.Divisions.Where(d => cicloActuales.Select(c => c.Id).Contains(d.SchoolYearId))
                .Include(d => d.DivisionTemplate).ToListAsync();

            var subjectRequests = await bbdd.FileDivisions
                .AsNoTracking()
                .Where(fd => fd.FileCurriculumId == activeFileCurriculum.Id && fd.state)
                .Select(fd => new
                {
                    fd.Division!.DivisionTemplate!.SubjectId,
                    fd.FileDivisionAdmitedStatus
                })
                .ToListAsync();

            var requestStatusBySubject = subjectRequests
                .GroupBy(request => request.SubjectId)
                .ToDictionary(group => group.Key, group =>
                    group.Any(request => request.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Pendiente)
                        ? EnumInscriptionSubjectStudentStatus.Requested
                        : group.Any(request => request.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado)
                            ? EnumInscriptionSubjectStudentStatus.Enrolled
                            : EnumInscriptionSubjectStudentStatus.RejectedRequest);

            var espaciosCurriculares = await bbdd.Subjects.Where(s => s.CurriculumId == curriculumId &&
            cicloActuales.Select(c => c.YearNumber).Contains(s.Year)).ToListAsync();

            var subjectIds = espaciosCurriculares.Select(s => s.Id).ToList();
            var correlatives = await bbdd.Correlatives
                .AsNoTracking()
                .Where(c => c.state && subjectIds.Contains(c.SubjectId))
                .Select(c => new
                {
                    c.SubjectId,
                    c.SubjectCorrelativeId,
                    c.IsMandatory,
                    CorrelativeName = c.SubjectCorrelative!.Name
                })
                .ToListAsync();

            var fileDivisions = await bbdd.FileDivisions
                .AsNoTracking()
                .Where(fd => fd.FileCurriculumId == activeFileCurriculum.Id && fd.state && fd.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado)
                .Select(fd => new
                {
                    fd.Id,
                    fd.Division!.DivisionTemplate!.SubjectId,
                    fd.StudentFileSubjectStatus,
                    fd.StudentSubjectDateExpiration
                })
                .ToListAsync();
            var fileDivisionIds = fileDivisions.Select(fd => fd.Id).ToList();

            var gradeSummaries = await bbdd.Grades
                .AsNoTracking()
                .Where(g => g.state && fileDivisionIds.Contains(g.FileDivisionId))
                .GroupBy(g => g.FileDivisionId)
                .Select(g => new { FileDivisionId = g.Key, Count = g.Count(), LowestGrade = g.Min(x => x.GradeNumber) })
                .ToDictionaryAsync(g => g.FileDivisionId);

            var attendanceSummaries = await bbdd.Attendances
                .AsNoTracking()
                .Where(a => a.state && fileDivisionIds.Contains(a.FileDivisionId))
                .Where(a => a.Status != EnumAttendanceStatus.Pendiente)
                .GroupBy(a => a.FileDivisionId)
                .Select(g => new { FileDivisionId = g.Key, Count = g.Count(), Present = g.Count(a => a.Status == EnumAttendanceStatus.Presente) })
                .ToDictionaryAsync(a => a.FileDivisionId);

            var regularSubjectIds = fileDivisions
                .Where(fd => fd.StudentFileSubjectStatus is EnumStudentFileSubjectStatus.Regular or EnumStudentFileSubjectStatus.Promocional
                    && (!fd.StudentSubjectDateExpiration.HasValue || fd.StudentSubjectDateExpiration.Value.Date >= DateTime.Today)
                    && gradeSummaries.TryGetValue(fd.Id, out var grades) && grades.Count > 0 && grades.LowestGrade >= 4
                    && attendanceSummaries.TryGetValue(fd.Id, out var attendance) && attendance.Count > 0
                    && attendance.Present * 100d / attendance.Count >= 75)
                .Select(fd => fd.SubjectId)
                .ToHashSet();

            var approvedSubjectIds = new HashSet<long>();

            var finalExamApprovedSubjects = await bbdd.FinalExamGrades
                .AsNoTracking()
                .Where(grade => grade.state && grade.GradeState == EnumFinalGradeForIEFIandFExam.Aprobado
                    && grade.FileDivision!.state && grade.FileDivision.FileCurriculumId == activeFileCurriculum.Id
                    && grade.FinalExam!.state)
                .Select(grade => grade.FinalExam!.SubjectId)
                .Distinct()
                .ToListAsync();
            approvedSubjectIds.UnionWith(finalExamApprovedSubjects);

            var iefiApprovedSubjects = await bbdd.IEFIGrades
                .AsNoTracking()
                .Where(grade => grade.GradeState == EnumFinalGradeForIEFIandFExam.Aprobado && grade.Grade >= 7
                    && grade.FileDivision!.state && grade.FileDivision.FileCurriculumId == activeFileCurriculum.Id
                    && grade.IEFI!.state && grade.IEFI.Division!.state)
                .Select(grade => grade.IEFI!.Division!.DivisionTemplate!.SubjectId)
                .Distinct()
                .ToListAsync();
            approvedSubjectIds.UnionWith(iefiApprovedSubjects);

            var correlativesBySubject = correlatives.GroupBy(c => c.SubjectId)
                .ToDictionary(group => group.Key, group => group
                    .Select(c => (c.SubjectCorrelativeId, c.IsMandatory, c.CorrelativeName))
                    .ToList());

            return new ResponseDTO<InscriptionFormDTO>
            {
                Message = "Espacios curriculares habilitados según las correlatividades del legajo.",
                Object = new InscriptionFormDTO
                {
                    YearsAvailable = cicloActuales.Count,
                    Subjects = espaciosCurriculares.Select(subject =>
                    {
                        var subjectCorrelatives = correlativesBySubject.TryGetValue(subject.Id, out var foundCorrelatives)
                            ? foundCorrelatives
                            : new List<(long SubjectCorrelativeId, bool IsMandatory, string CorrelativeName)>();
                        var missingCorrelatives = subjectCorrelatives
                            .Where(c =>
                            {
                                var isApproved = approvedSubjectIds.Contains(c.SubjectCorrelativeId);
                                var isRegular = regularSubjectIds.Contains(c.SubjectCorrelativeId);

                                return c.IsMandatory ? !isApproved : !isApproved && !isRegular;
                            })
                            .Select(c => c.CorrelativeName)
                            .ToList();

                        var isApproved = approvedSubjectIds.Contains(subject.Id);
                        var hasPreviousRequest = requestStatusBySubject.TryGetValue(subject.Id, out var requestStatus);
                        var isAvailable = !isApproved && missingCorrelatives.Count == 0;

                        return new SubjectsInscriptionDTO
                        {
                            SubjectId = subject.Id,
                            IsAvailable = isApproved
                                ? EnumInscriptionSubjectStudentStatus.Approved
                                : hasPreviousRequest
                                    ? requestStatus
                                    : isAvailable
                                        ? EnumInscriptionSubjectStudentStatus.Available
                                        : EnumInscriptionSubjectStudentStatus.Unavailable,
                            MissingCorrelatives = missingCorrelatives,
                            SubjectName = subject.Name,
                            YearAvailable = subject.Year,
                            Divisions = divisionesActuales.Where(d => d.DivisionTemplate!.SubjectId == subject.Id)
                                .Select(d => new DivisionInscriptionDTO
                                {
                                    DivisionId = d.Id,
                                    DivisionName = d.DivisionTemplate!.Name
                                }).ToList()
                        };
                    }).ToList()
                },
                StatusCode = HttpStatusCode.OK
            };
        }
        catch (Exception e)
        {

            if (e.Message == "NotFound")
                return new ResponseDTO<InscriptionFormDTO>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No tenés un legajo activo habilitado para este plan de estudios.",
                    Object = null
                };

            Console.WriteLine($"Error al intentar obtener los espacios curriculares para inscripción: " + e.Message);

            return new ResponseDTO<InscriptionFormDTO>()
            {
                Message = "¡Error al cargar los espacios curriculares para inscribirse! Contacte con preceptoría.",
                Object = null,
                StatusCode = HttpStatusCode.InternalServerError
            };
        }
    }

    public async Task<ResponseDTO<List<ScheduleInscriptionDTO>>> GetAllDivisionSchedules(List<long> divisionIds)
    {
        try
        {
            return new ResponseDTO<List<ScheduleInscriptionDTO>>()
            {
                Message = "¡Operación éxitosa!",
                Object = await bbdd.Schedules.Where(s => divisionIds.Contains(s.DivisionId)).Select(s => new ScheduleInscriptionDTO
                {
                    Division = s.Division.DivisionTemplate.Name,
                    Day = s.Day,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime
                }).ToListAsync(),
                StatusCode = HttpStatusCode.OK
            };
        }
        catch (Exception e)
        {
            Console.WriteLine($"Error al intentar obtener los horarios del espacios curriculares para inscripción: " + e.Message);

            return new ResponseDTO<List<ScheduleInscriptionDTO>>()
            {
                Message = "¡Error al cargar los horarios del espacios curricular! Contacte con preceptoría.",
                Object = null,
                StatusCode = HttpStatusCode.InternalServerError
            };
        }
    }

    public async Task<ResponseDTO<string>> Inscription(StudentInscriptionDTO inscription, long studentId)
    {
        using var transaction = await bbdd.Database.BeginTransactionAsync();
        try
        {
            if (inscription?.DivisionIds == null)
                throw new Exception("NotComission");

            var divisionIds = inscription.DivisionIds.Distinct().ToList();
            if (divisionIds.Count == 0)
                throw new Exception("AtLeastOneCommision");

            if (divisionIds.Count != inscription.DivisionIds.Count)
                throw new Exception("DuplicatedComissions");

            var divisions = await bbdd.Divisions
                .AsNoTracking()
                .Where(d => divisionIds.Contains(d.Id) && d.state)
                .Select(d => new
                {
                    d.Id,
                    d.SchoolYearId,
                    d.SchoolYear!.CurriculumId,
                    d.SchoolYear.SchoolYearNumber,
                    d.SchoolYear.StartDate,
                    d.SchoolYear.EndDate,
                    d.DivisionTemplate!.SubjectId
                })
                .ToListAsync();

            if (divisions.Count != divisionIds.Count)
                throw new Exception("NotFound");

            if (divisions.GroupBy(d => d.SubjectId).Any(group => group.Count() > 1))
                throw new Exception("OneComissionPerSubject");

            var curriculumIds = divisions.Select(d => d.CurriculumId).Distinct().ToList();
            var fileCurricula = await bbdd.FileCurriculum
                .Where(fc => fc.state && fc.File.state && fc.File.StudentId == studentId && fc.File.Status == EnumStudentStatus.Activo
                    && curriculumIds.Contains(fc.CurriculumId))
                .ToDictionaryAsync(fc => fc.CurriculumId);

            var fileCurriculumIds = fileCurricula.Values.Select(fc => fc.Id).ToList();
            var requestedSubjectIds = divisions.Select(division => division.SubjectId).Distinct().ToList();
            var previousSubjectRequests = await bbdd.FileDivisions
                .AsNoTracking()
                .Where(fd => fd.state && fileCurriculumIds.Contains(fd.FileCurriculumId)
                    && requestedSubjectIds.Contains(fd.Division!.DivisionTemplate!.SubjectId))
                .Select(fd => fd.Division!.DivisionTemplate!.SubjectId)
                .Distinct()
                .ToListAsync();

            if (previousSubjectRequests.Count > 0)
                throw new Exception("ActiveRequest");

            var availableSubjectsBySchoolYear = new Dictionary<(long CurriculumId, int SchoolYearNumber), InscriptionFormDTO>();
            foreach (var division in divisions)
            {
                if (division.StartDate.Date > DateTime.Today || DateTime.Today > division.EndDate.Date)
                    throw new Exception("InscriptionClosed");

                if (!fileCurricula.ContainsKey(division.CurriculumId))
                    throw new Exception("FileUnavailable");

                var key = (division.CurriculumId, division.SchoolYearNumber);
                if (!availableSubjectsBySchoolYear.TryGetValue(key, out var form))
                {
                    var formResponse = await GetAllSubjectsFromCareer(division.CurriculumId, division.SchoolYearNumber, studentId);
                    if (formResponse.StatusCode != HttpStatusCode.OK || formResponse.Object == null)
                        throw new Exception("BadRequest");
                    form = formResponse.Object as InscriptionFormDTO;
                    availableSubjectsBySchoolYear[key] = form;
                }

                var requestedSubject = form.Subjects.FirstOrDefault(subject => subject.Divisions.Any(option => option.DivisionId == division.Id));
                if (requestedSubject == null || requestedSubject.IsAvailable != EnumInscriptionSubjectStudentStatus.Available)
                    throw new Exception("OneSelectedSubjectUnavailable");
            }

            foreach (var division in divisions)
            {
                var fileCurriculum = fileCurricula[division.CurriculumId];
                bbdd.FileDivisions.Add(new BD.Entities.FileDivision
                {
                    FileCurriculumId = fileCurriculum.Id,
                    DivisionId = division.Id,
                    FileDivisionAdmitedStatus = EnumFileDivisionAdmitedStatus.Pendiente,
                    StudentFileSubjectStatus = EnumStudentFileSubjectStatus.SinCursar
                });
            }

            await bbdd.SaveChangesAsync();
            await transaction.CommitAsync();
            return new ResponseDTO<string>
            {
                StatusCode = HttpStatusCode.Created,
                Message = "Solicitud de inscripción enviada a preceptoría.",
                Object = "Solicitud enviada."
            };
        }
        catch (Exception e)
        {

            await transaction.RollbackAsync();
            if (e.Message == "NotComission")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "La solicitud no contiene comisiones para inscribirse.",
                    Object = null
                };
            if (e.Message == "AtLeastOneCommision")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "Seleccioná al menos una comisión para enviar la solicitud.",
                    Object = null
                };
            if (e.Message == "DuplicatedComissions")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "La solicitud contiene comisiones repetidas.",
                    Object = null
                };
            if (e.Message == "NotFound")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "Una o más comisiones seleccionadas ya no existen.",
                    Object = null
                };
            if (e.Message == "OneComissionPerSubject")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "Solo podés seleccionar una comisión por espacio curricular.",
                    Object = null
                };
            if (e.Message == "ActiveRequest")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "Ya existe una solicitud activa o una decisión de preceptoría para uno de los espacios curriculares seleccionados.",
                    Object = null
                };
            if (e.Message == "InscriptionClosed")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "El período de inscripción para una de las comisiones seleccionadas está cerrado.",
                    Object = null
                };
            if (e.Message == "FileUnavailable")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No tenés un legajo activo para una de las carreras seleccionadas.",
                    Object = null
                };
            if (e.Message == "OneSelectedSubjectUnavailable")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "Un espacio curricular seleccionado ya no cumple los requisitos de inscripción.",
                    Object = null
                };
            if (e.Message == "BadRequest")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No se pudo validar el espacio curricular para la inscripción.",
                    Object = null
                };

            Console.WriteLine($"Error al enviar la solicitud de inscripción: {e}");

            return new ResponseDTO<string>()
            {
                Message = "¡Error al enviar la solicitud de inscripción! Si el error persiste, contactá con preceptoría.",
                Object = null,
                StatusCode = HttpStatusCode.InternalServerError
            };
        }
    }

    public async Task<ResponseDTO<List<StudentSubjectDTO>>> GetCoursesByStudentId(long fileId)
    {
        try
        {
            var fileExists = await bbdd.Files.AsNoTracking().AnyAsync(file => file.Id == fileId && file.state);
            if (!fileExists)
                throw new Exception("NotFound");

            var enrollments = await bbdd.FileDivisions
                .AsNoTracking()
                .Where(fd => fd.state
                    && fd.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado
                    && fd.FileCurriculum.state
                    && fd.FileCurriculum.FileId == fileId
                    && fd.Division != null && fd.Division.state
                    && fd.Division.DivisionTemplate != null && fd.Division.DivisionTemplate.TemplateState
                    && fd.Division.DivisionTemplate.Subject != null && fd.Division.DivisionTemplate.Subject.state
                    && fd.Division.SchoolYear != null && fd.Division.SchoolYear.state)
                .Select(fd => new
                {
                    fd.Id,
                    DivisionId = fd.DivisionId,
                    fd.StudentFileSubjectStatus,
                    fd.StudentSubjectDateExpiration,
                    Subject = fd.Division!.DivisionTemplate!.Subject!.Name,
                    SchoolYear = fd.Division.SchoolYear!.SchoolYearNumber,
                    Division = fd.Division.DivisionTemplate.Name
                })
                .ToListAsync();

            var enrollmentIds = enrollments.Select(enrollment => enrollment.Id).ToList();
            var divisionIds = enrollments.Select(enrollment => enrollment.DivisionId).Distinct().ToList();
            var evaluations = await bbdd.DivisionExams.AsNoTracking()
                .Where(evaluation => evaluation.state && divisionIds.Contains(evaluation.DivisionId))
                .ToListAsync();
            var evaluationIds = evaluations.Select(evaluation => evaluation.Id).ToList();
            var courseGrades = await bbdd.Grades.AsNoTracking()
                .Where(grade => grade.state && enrollmentIds.Contains(grade.FileDivisionId))
                .ToListAsync();
            var recoveryStudents = await bbdd.DivisionExamRecoveryStudents.AsNoTracking()
                .Where(item => evaluationIds.Contains(item.DivisionExamId) && enrollmentIds.Contains(item.FileDivisionId))
                .ToListAsync();

            var results = new List<StudentSubjectDTO>();
            foreach (var enrollment in enrollments)
            {
                var grades = CourseStatusCalculator.GetEffectiveGrades(
                        enrollment.Id,
                        evaluations.Where(evaluation => evaluation.DivisionId == enrollment.DivisionId).ToList(),
                        courseGrades,
                        recoveryStudents)
                    .Select(grade => (double)grade)
                    .ToList();
                var attendance = await bbdd.Attendances.AsNoTracking()
                    .Where(item => item.state && item.AttendanceDay.state && item.FileDivisionId == enrollment.Id
                        && item.Status != EnumAttendanceStatus.Pendiente)
                    .Select(item => item.Status)
                    .ToListAsync();

                results.Add(new StudentSubjectDTO
                {
                    FileDivisionId = enrollment.Id,
                    DivisionId = enrollment.DivisionId,
                    Subject = enrollment.Subject,
                    SchoolYear = enrollment.SchoolYear,
                    Division = enrollment.Division,
                    Average = grades.Count == 0 ? null : Math.Round(grades.Average(), 2),
                    AttendancePercentage = attendance.Count == 0 ? null : Math.Round(attendance.Count(status => status == EnumAttendanceStatus.Presente) * 100d / attendance.Count, 2),
                    Status = enrollment.StudentFileSubjectStatus.ToString(),
                    RegularityExpirationDate = enrollment.StudentSubjectDateExpiration
                });
            }

            return new ResponseDTO<List<StudentSubjectDTO>>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Espacios curriculares del legajo obtenidos con éxito.",
                Object = results
            };
        }
        catch (Exception e)
        {

            if (e.Message == "NotFound")
                return new ResponseDTO<List<StudentSubjectDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No se encontró el legajo seleccionado.",
                    Object = null
                };

            Console.WriteLine($"Error al obtener los espacios curriculares del legajo: {e}");
            return new ResponseDTO<List<StudentSubjectDTO>>
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "Hubo un error al obtener los espacios curriculares del legajo.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<List<StudentSubjectDTO>>> GetStudentSubjects(long personId)
    {
        try
        {
            var enrollments = await bbdd.Set<FileDivision>()
                .AsNoTracking()
                .Where(fd => fd.state
                    && fd.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado
                    && fd.FileCurriculum.state
                    && fd.FileCurriculum.File.state
                    && fd.FileCurriculum.File.StudentId == personId
                    && fd.Division != null
                    && fd.Division.state
                    && fd.Division.DivisionTemplate != null
                    && fd.Division.DivisionTemplate.TemplateState
                    && fd.Division.DivisionTemplate.Subject != null
                    && fd.Division.DivisionTemplate.Subject.state
                    && fd.Division.SchoolYear != null
                    && fd.Division.SchoolYear.state)
                .Select(fd => new
                {
                    fd.Id,
                    DivisionId = fd.DivisionId,
                    IsClosed = fd.Division!.DivisionState == "Closed",
                    fd.FileCurriculumId,
                    SubjectId = fd.Division!.DivisionTemplate!.SubjectId,
                    fd.StudentFileSubjectStatus,
                    Subject = fd.Division!.DivisionTemplate!.Subject!.Name,
                    SchoolYear = fd.Division.SchoolYear!.SchoolYearNumber,
                    Division = fd.Division.DivisionTemplate.Name
                })
                .ToListAsync();

            var enrollmentIds = enrollments.Select(enrollment => enrollment.Id).ToList();
            var subjectDivisionIds = enrollments.Select(enrollment => enrollment.DivisionId).Distinct().ToList();
            var subjectEvaluations = await bbdd.DivisionExams.AsNoTracking()
                .Where(evaluation => evaluation.state && subjectDivisionIds.Contains(evaluation.DivisionId))
                .ToListAsync();
            var subjectEvaluationIds = subjectEvaluations.Select(evaluation => evaluation.Id).ToList();
            var subjectGrades = await bbdd.Grades.AsNoTracking()
                .Where(grade => grade.state && enrollmentIds.Contains(grade.FileDivisionId))
                .ToListAsync();
            var subjectRecoveryStudents = await bbdd.DivisionExamRecoveryStudents.AsNoTracking()
                .Where(item => subjectEvaluationIds.Contains(item.DivisionExamId) && enrollmentIds.Contains(item.FileDivisionId))
                .ToListAsync();
            var iEFIRegisteredEnrollmentIds = await bbdd.IEFIGrades.AsNoTracking()
                .Where(grade => enrollmentIds.Contains(grade.FileDivisionId) && grade.IEFI != null && grade.IEFI.state)
                .Select(grade => grade.FileDivisionId)
                .Distinct()
                .ToHashSetAsync();
            var subjectIds = enrollments.Select(enrollment => enrollment.SubjectId).Distinct().ToList();
            var finalExamGrades = await bbdd.FinalExamGrades
                .AsNoTracking()
                .Where(grade => grade.state
                    && grade.FileDivision!.FileCurriculum.File.StudentId == personId
                    && subjectIds.Contains(grade.FinalExam!.SubjectId))
                .Select(grade => new
                {
                    grade.FileDivisionId,
                    SubjectId = grade.FinalExam!.SubjectId,
                    grade.FinalExamId,
                    grade.Grade,
                    grade.GradeState,
                    SubjectName = grade.FinalExam!.Subject!.Name,
                    Date = grade.FinalExam!.Date,
                    grade.FinalExam.Time,
                    Condition = grade.FileDivision!.StudentFileSubjectStatus.ToString()
                })
                .ToListAsync();
            var registrationsByEnrollment = finalExamGrades
                .Where(grade => grade.Grade == null && grade.GradeState == EnumFinalGradeForIEFIandFExam.Pendiente)
                .GroupBy(registration => registration.SubjectId)
                .ToDictionary(group => group.Key, group => group.OrderBy(registration => registration.Date).First());
            var latestFinalExamByEnrollment = finalExamGrades
                .Where(grade => grade.GradeState != EnumFinalGradeForIEFIandFExam.Pendiente
                    || (grade.Grade.HasValue && grade.Grade.Value >= 1))
                .GroupBy(grade => grade.SubjectId)
                .ToDictionary(group => group.Key, group => group.OrderByDescending(grade => grade.Date).ThenByDescending(grade => grade.Time).First());
            var finalExamIds = latestFinalExamByEnrollment.Values.Select(grade => grade.FinalExamId).Distinct().ToList();
            var finalExamTribunals = await bbdd.FinalExamTribunals.AsNoTracking()
                .Where(member => member.state && finalExamIds.Contains(member.FinalExamId))
                .Include(member => member.Person)
                .ToListAsync();
            var tribunalsByExam = finalExamTribunals
                .GroupBy(member => member.FinalExamId)
                .ToDictionary(group => group.Key, group => group
                    .OrderBy(member => member.FinalExamTribunalRole)
                    .Select(member => new StudentFinalExamTribunalDTO
                    {
                        Position = member.FinalExamTribunalRole.ToString(),
                        FullName = $"{member.Person.Firstname} {member.Person.Lastname}"
                    }).ToList());

            var result = new List<StudentSubjectDTO>();
            foreach (var enrollment in enrollments)
            {
                registrationsByEnrollment.TryGetValue(enrollment.SubjectId, out var finalExamRegistration);
                latestFinalExamByEnrollment.TryGetValue(enrollment.SubjectId, out var lastFinalExam);
                var passedFinalExam = lastFinalExam != null
                    && lastFinalExam.GradeState != EnumFinalGradeForIEFIandFExam.NoAsistio
                    && lastFinalExam.Grade.HasValue
                    && lastFinalExam.Grade.Value >= 4;
                var grades = CourseStatusCalculator.GetEffectiveGrades(
                        enrollment.Id,
                        subjectEvaluations.Where(evaluation => evaluation.DivisionId == enrollment.DivisionId).ToList(),
                        subjectGrades,
                        subjectRecoveryStudents)
                    .Select(grade => (double)grade)
                    .ToList();

                var attendance = await bbdd.Set<Attendance>()
                    .AsNoTracking()
                    .Where(a => a.FileDivisionId == enrollment.Id && a.state && a.AttendanceDay.state)
                    .Select(a => a.Status)
                    .ToListAsync();

                result.Add(new StudentSubjectDTO
                {
                    FileDivisionId = enrollment.Id,
                    DivisionId = enrollment.DivisionId,
                    IsClosed = enrollment.IsClosed,
                    SubjectId = enrollment.SubjectId,
                    CanViewIEFI = enrollment.IsClosed && (
                        enrollment.StudentFileSubjectStatus == EnumStudentFileSubjectStatus.Promocional
                        || iEFIRegisteredEnrollmentIds.Contains(enrollment.Id)),
                    Subject = enrollment.Subject,
                    SchoolYear = enrollment.SchoolYear,
                    Division = enrollment.Division,
                    Average = grades.Count == 0 ? null : Math.Round(grades.Average(), 2),
                    AttendancePercentage = attendance.Count(status => status != EnumAttendanceStatus.Pendiente) == 0
                        ? null
                        : Math.Round(attendance.Count(status => status == EnumAttendanceStatus.Presente) * 100d
                            / attendance.Count(status => status != EnumAttendanceStatus.Pendiente), 2),
                    Status = passedFinalExam
                        ? EnumStudentFileSubjectStatus.Aprobado.ToString()
                        : enrollment.StudentFileSubjectStatus.ToString(),
                    HasFinalExamRegistration = finalExamRegistration != null,
                    RegisteredFinalExamDate = finalExamRegistration?.Date,
                    RegisteredFinalExamTime = finalExamRegistration?.Time,
                    LastFinalExam = lastFinalExam == null ? null : new StudentLastFinalExamDTO
                    {
                        SubjectName = lastFinalExam.SubjectName,
                        Condition = passedFinalExam
                            ? EnumStudentFileSubjectStatus.Aprobado.ToString()
                            : lastFinalExam.Condition,
                        Grade = lastFinalExam.Grade,
                        Result = lastFinalExam.GradeState == EnumFinalGradeForIEFIandFExam.NoAsistio
                            ? "Ausente"
                            : lastFinalExam.Grade.HasValue && lastFinalExam.Grade.Value >= 1
                                ? lastFinalExam.Grade.Value >= 4 ? "Aprobado" : "Desaprobado"
                                : lastFinalExam.GradeState == EnumFinalGradeForIEFIandFExam.Pendiente
                                    ? "Por rendir"
                                    : "Desaprobado",
                        Date = lastFinalExam.Date,
                        Time = lastFinalExam.Time,
                        Tribunal = tribunalsByExam.TryGetValue(lastFinalExam.FinalExamId, out var tribunal)
                            ? tribunal
                            : []
                    }
                });
            }

            return new ResponseDTO<List<StudentSubjectDTO>>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Espacios curriculares del estudiante obtenidos con éxito.",
                Object = result
            };
        }
        catch (Exception e)
        {
            Console.WriteLine($"Error al obtener los espacios curriculares del estudiante: {e}");
            return new ResponseDTO<List<StudentSubjectDTO>>
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "Hubo un error al obtener los espacios curriculares del estudiante.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<List<StudentAttendanceDTO>>> GetStudentAttendance(long personId, long fileDivisionId)
    {
        try
        {
            var belongsToStudent = await bbdd.FileDivisions.AsNoTracking()
                .AnyAsync(fd => fd.Id == fileDivisionId && fd.FileCurriculum.File.StudentId == personId);
            if (!belongsToStudent) throw new Exception("NotFound");
            

            var attendance = await bbdd.Attendances.AsNoTracking()
                .Where(a => a.FileDivisionId == fileDivisionId && a.state && a.AttendanceDay.state)
                .OrderBy(a => a.AttendanceDay.Date)
                .Select(a => new StudentAttendanceDTO
                {
                    Date = a.AttendanceDay.Date,
                    Status = a.Status.ToString()
                })
                .ToListAsync();

            return new ResponseDTO<List<StudentAttendanceDTO>>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Asistencias del cursado obtenidas con éxito.",
                Object = attendance
            };

        }
        catch (Exception ex)
        {

            if (ex.Message == "NotFound")
                return new ResponseDTO<List<StudentAttendanceDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No se encontró el cursado del estudiante.",
                    Object = null
                };

            return new ResponseDTO<List<StudentAttendanceDTO>>
            {
                StatusCode = System.Net.HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<List<StudentEvaluationDTO>>> GetStudentEvaluations(long personId, long fileDivisionId)
    {
        try
        {
            var belongsToStudent = await bbdd.FileDivisions.AsNoTracking()
                .AnyAsync(fd => fd.Id == fileDivisionId && fd.FileCurriculum.File.StudentId == personId);
            if (!belongsToStudent) throw new Exception("NotFound");
            

            var evaluations = await bbdd.Grades.AsNoTracking()
                .Where(g => g.FileDivisionId == fileDivisionId && g.state && g.DivisionExam.state)
                .OrderBy(g => g.DivisionExam.Date)
                .ThenBy(g => g.DivisionExam.Number)
                .Select(g => new StudentEvaluationDTO
                {
                    Id = g.DivisionExamId,
                    Date = g.DivisionExam.Date,
                    Type = (int)g.DivisionExam.Type,
                    Number = g.DivisionExam.Number,
                    Grade = g.GradeNumber
                })
                .ToListAsync();

            return new ResponseDTO<List<StudentEvaluationDTO>>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Evaluaciones del estudiante obtenidas con éxito.",
                Object = evaluations
            };

        }
        catch (Exception ex)
        {
            if (ex.Message == "NotFound")
                return new ResponseDTO<List<StudentEvaluationDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No se encontró el cursado del estudiante.",
                    Object = null
                };

            return new ResponseDTO<List<StudentEvaluationDTO>>
            {
                StatusCode = System.Net.HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }
    }


    public async Task<ResponseDTO<string>> ExtendRegularity(long fileDivisionId, DateTime newExpirationDate)
    {
        using var transaction = await bbdd.Database.BeginTransactionAsync();
        try
        {
            var fileDivision = await bbdd.FileDivisions
                .FirstOrDefaultAsync(item => item.Id == fileDivisionId && item.state);
            if (fileDivision == null)
                throw new Exception("NotFound");

            var expiredRegularity = fileDivision.StudentFileSubjectStatus == EnumStudentFileSubjectStatus.Libre
                && fileDivision.StudentSubjectDateExpiration.HasValue
                && fileDivision.StudentSubjectDateExpiration.Value.Date < DateTime.Today;

            if (fileDivision.StudentFileSubjectStatus is not (EnumStudentFileSubjectStatus.Regular or EnumStudentFileSubjectStatus.Promocional)
                && !expiredRegularity)
                throw new Exception("IsNotRegular");

            if (!fileDivision.StudentSubjectDateExpiration.HasValue)
                throw new Exception("NotAvailable");

            if (newExpirationDate.Date <= DateTime.Today
                || newExpirationDate.Date <= fileDivision.StudentSubjectDateExpiration.Value.Date)
                throw new Exception("DateUnavailable");

            fileDivision.StudentSubjectDateExpiration = newExpirationDate.Date;
            if (expiredRegularity)
                fileDivision.StudentFileSubjectStatus = EnumStudentFileSubjectStatus.Regular;
            await bbdd.SaveChangesAsync();
            await transaction.CommitAsync();

            return new ResponseDTO<string>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Regularidad extendida con éxito.",
                Object = "La nueva fecha de vencimiento se guardó correctamente."
            };

        }
        catch (Exception ex)
        {

            await transaction.RollbackAsync();
            if (ex.Message == "NotFound")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No se encontró el cursado del legajo.",
                    Object = null
                };
            if (ex.Message == "IsNotRegular")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "Solo se puede extender un cursado Regular o Promocional, o una regularidad vencida.",
                    Object = null
                };
            if (ex.Message == "NotAvailable")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "Este cursado no tiene una fecha de vencimiento de regularidad para extender.",
                    Object = null
                };
            if (ex.Message == "DateUnavailable")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "La nueva fecha debe ser posterior al vencimiento vigente y a la fecha de hoy.",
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
