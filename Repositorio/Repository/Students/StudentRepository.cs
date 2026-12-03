using BD;
using BD.Entities;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.ExamDTO;
using DTO.DTOs.SchoolYearDTO;
using DTO.DTOs.StudentsDTO;
using DTO.ENUM;
using ExcelDataReader;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Net;
using System.Text;
using Repositorio.Implementations.Students;
using Repositorio.Repository.Courses;
using File = BD.Entities.File;


namespace Repositorio.Repository;

public class StudentRepository : PersonRepository, IStudentRepository
{
    private readonly AppDbContext bbdd;
    private readonly UserManager<IdentityUser> userManager;

    public StudentRepository(AppDbContext bbdd, UserManager<IdentityUser> userManager, IEmailService emailService)
        : base(bbdd, userManager, "Estudiante", "estudiante", "estudiantes", emailService)
    {
        this.bbdd = bbdd;
        this.userManager = userManager;
    }

    public async Task<ResponseDTO<List<StudentReadDTO>>> GetAllStudents()
    {
        try
        {
            var peopleIdentity = await userManager.GetUsersInRoleAsync("Estudiante");
            var peopleId = peopleIdentity.Select(p => p.Id).ToList();

            var people = await bbdd.People
                .AsNoTracking()
                .Where(p => peopleId.Contains(p.UserId))
                .Select(p => new StudentReadDTO()
                {
                    Id = p.Id,
                    Firstname = p.Firstname,
                    Lastname = p.Lastname,
                    TypeDocument = p.TypeDocument,
                    DocumentNumber = p.DocumentNumber,
                })
                .ToListAsync();

            return new ResponseDTO<List<StudentReadDTO>>()
            {
                StatusCode = HttpStatusCode.OK,
                Message = "¡Listado de estudiantes obtenido con éxito!",
                Object = people
            };
        }
        catch (Exception e)
        {
            Console.WriteLine($"Error al intentar obtener el listado de estudiantes: " + e.Message);
            return new ResponseDTO<List<StudentReadDTO>>()
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "¡Hubo un error al intentar obtener el listado de estudiantes!",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<List<StudentInDangerDTO>>> GetStudentsInDanger()
    {
        try
        {
            var today = DateTime.Today;
            var currentYear = today.Year;
            var enrollments = await bbdd.FileDivisions.AsNoTracking()
                .Where(fileDivision => fileDivision.state
                    && fileDivision.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado
                    && fileDivision.StudentFileSubjectStatus != EnumStudentFileSubjectStatus.Aprobado
                    && fileDivision.FileCurriculum.state
                    && fileDivision.FileCurriculum.File.state
                    && fileDivision.FileCurriculum.File.Student.state
                    && fileDivision.Division != null
                    && fileDivision.Division.state
                    && fileDivision.Division.SchoolYear != null
                    && fileDivision.Division.SchoolYear.state)
                .Select(fileDivision => new
                {
                    FileDivisionId = fileDivision.Id,
                    FileCurriculumId = fileDivision.FileCurriculumId,
                    fileDivision.DivisionId,
                    PersonId = fileDivision.FileCurriculum.File.Student.Id,
                    FileId = fileDivision.FileCurriculum.FileId,
                    DocumentNumber = fileDivision.FileCurriculum.File.Student.DocumentNumber,
                    StudentName = fileDivision.FileCurriculum.File.Student.Lastname + ", " + fileDivision.FileCurriculum.File.Student.Firstname,
                    CareerName = fileDivision.FileCurriculum.Curriculum.Career.Name,
                    HasDniDocument = fileDivision.FileCurriculum.File.DNI,
                    HasPictureDocument = fileDivision.FileCurriculum.File.Picture,
                    HasBirthdateDocument = fileDivision.FileCurriculum.File.BirthdateDocument,
                    SubjectName = fileDivision.Division!.DivisionTemplate!.Subject!.Name,
                    TeacherName = bbdd.TeacherDivisions
                        .Where(teacherDivision => teacherDivision.state
                            && teacherDivision.DivisionId == fileDivision.Division.DivisionTemplateId
                            && teacherDivision.StartDate <= today
                            && (!teacherDivision.EndDate.HasValue || teacherDivision.EndDate.Value >= today))
                        .OrderBy(teacherDivision => teacherDivision.TeacherStatus == EnumTeacherStatus.Titular ? 0 : 1)
                        .ThenByDescending(teacherDivision => teacherDivision.StartDate)
                        .Select(teacherDivision => teacherDivision.Teacher.Lastname + ", " + teacherDivision.Teacher.Firstname)
                        .FirstOrDefault(),
                    ExpirationDate = fileDivision.StudentSubjectDateExpiration,
                    fileDivision.StudentRiskFollowUpStatus,
                    DocumentationStatus = fileDivision.FileCurriculum.DocumentationRiskFollowUpStatus
                })
                .OrderBy(enrollment => enrollment.StudentName)
                .ThenBy(enrollment => enrollment.SubjectName)
                .ToListAsync();

            var fileIds = enrollments.Select(enrollment => enrollment.FileId).Distinct().ToList();
            var annualDocumentationByFile = await bbdd.Documentations.AsNoTracking()
                .Where(documentation => documentation.state
                    && documentation.Date == currentYear
                    && fileIds.Contains(documentation.FileId))
                .Select(documentation => new
                {
                    documentation.FileId,
                    documentation.CUS,
                    documentation.CNIRDS,
                    documentation.CDA,
                    documentation.Cooperative
                })
                .ToDictionaryAsync(documentation => documentation.FileId);

            var enrollmentIds = enrollments.Select(enrollment => enrollment.FileDivisionId).ToList();
            var attendanceByEnrollment = await bbdd.Attendances.AsNoTracking()
                .Where(attendance => attendance.state
                    && attendance.AttendanceDay.state
                    && enrollmentIds.Contains(attendance.FileDivisionId)
                    && attendance.Status != EnumAttendanceStatus.Pendiente)
                .GroupBy(attendance => attendance.FileDivisionId)
                .Select(group => new
                {
                    FileDivisionId = group.Key,
                    Total = group.Count(),
                    Present = group.Count(attendance => attendance.Status == EnumAttendanceStatus.Presente),
                    Absences = group.Count(attendance => attendance.Status == EnumAttendanceStatus.Ausente
                        || attendance.Status == EnumAttendanceStatus.Justificado)
                })
                .ToDictionaryAsync(metric => metric.FileDivisionId);
            var divisionsWithRecordedAttendance = enrollments
                .Where(enrollment => attendanceByEnrollment.ContainsKey(enrollment.FileDivisionId))
                .Select(enrollment => enrollment.DivisionId)
                .ToHashSet();

            var riskDivisionIds = enrollments.Select(enrollment => enrollment.DivisionId).Distinct().ToList();
            var riskEvaluations = await bbdd.DivisionExams.AsNoTracking()
                .Where(evaluation => evaluation.state && riskDivisionIds.Contains(evaluation.DivisionId))
                .ToListAsync();
            var riskEvaluationIds = riskEvaluations.Select(evaluation => evaluation.Id).ToList();
            var gradesByEnrollment = await bbdd.Grades.AsNoTracking()
                .Where(grade => grade.state
                    && grade.DivisionExam.state
                    && enrollmentIds.Contains(grade.FileDivisionId))
                .ToListAsync();
            var recoveryStudents = await bbdd.DivisionExamRecoveryStudents.AsNoTracking()
                .Where(item => riskEvaluationIds.Contains(item.DivisionExamId)
                    && enrollmentIds.Contains(item.FileDivisionId))
                .ToListAsync();
            var gradesByEnrollmentLookup = gradesByEnrollment
                .GroupBy(grade => grade.FileDivisionId)
                .ToDictionary(group => group.Key, group => group.ToList());
            var divisionsWithRecordedGrades = gradesByEnrollment
                .Join(enrollments,
                    grade => grade.FileDivisionId,
                    enrollment => enrollment.FileDivisionId,
                    (_, enrollment) => enrollment.DivisionId)
                .ToHashSet();

            var rows = new List<StudentInDangerDTO>(enrollments.Count);
            foreach (var enrollment in enrollments)
            {
                var riskScore = 0;
                var isHighRisk = false;
                var causes = new List<string>();

                var studentGrades = gradesByEnrollmentLookup.GetValueOrDefault(enrollment.FileDivisionId) ?? [];
                var effectiveGrades = CourseStatusCalculator.GetEffectiveGradeResults(
                    enrollment.FileDivisionId,
                    riskEvaluations.Where(evaluation => evaluation.DivisionId == enrollment.DivisionId).ToList(),
                    studentGrades,
                    recoveryStudents);
                var average = effectiveGrades.Count == 0
                    ? (double?)null
                    : effectiveGrades.Average(grade => (double)grade.GradeNumber);
                var partialGrades = effectiveGrades
                    .Where(grade => grade.Evaluation.Type == EnumExamTypes.Parcial)
                    .OrderBy(grade => grade.Evaluation.Date)
                    .ThenBy(grade => grade.Evaluation.Number)
                    .ToList();

                if (average.HasValue)
                {
                    if (average.Value < 4)
                    {
                        isHighRisk = true;
                        riskScore += 3;
                        causes.Add($"Promedio muy bajo: {average.Value:0.##}");
                    }
                    else if (average.Value < 7)
                    {
                        riskScore++;
                        causes.Add($"Promedio regular: {average.Value:0.##}");
                    }
                }
                else if (divisionsWithRecordedGrades.Contains(enrollment.DivisionId))
                {
                    riskScore++;
                    causes.Add("Sin evaluaciones registradas");
                }

                if (attendanceByEnrollment.TryGetValue(enrollment.FileDivisionId, out var attendance)
                    && attendance.Total > 0)
                {
                    var attendancePercentage = attendance.Present * 100d / attendance.Total;
                    if (attendancePercentage < 75)
                    {
                        isHighRisk = true;
                        riskScore += 3;
                        var absencePercentage = Math.Round(attendance.Absences * 100d / attendance.Total,
                            MidpointRounding.AwayFromZero);
                        causes.Add($"Asistencia insuficiente: {attendancePercentage:0.#}% ({absencePercentage:0}% de inasistencia)");
                    }
                    else if (attendancePercentage < 90)
                    {
                        riskScore += attendancePercentage < 80 ? 2 : 1;
                        causes.Add($"Asistencia regular: {attendancePercentage:0.#}%");
                    }
                }
                else if (divisionsWithRecordedAttendance.Contains(enrollment.DivisionId))
                {
                    riskScore++;
                    causes.Add("Sin registros de asistencia");
                }

                var failedPartialCount = partialGrades.Count(grade => grade.GradeNumber < 4);
                if (failedPartialCount > 0)
                {
                    riskScore += failedPartialCount;
                    if (failedPartialCount >= 2)
                        isHighRisk = true;
                    causes.Add(failedPartialCount == 1
                        ? "1 parcial desaprobado"
                        : $"{failedPartialCount} parciales desaprobados");
                }

                var gradeDeclines = 0;
                for (var gradeIndex = 1; gradeIndex < partialGrades.Count; gradeIndex++)
                {
                    if (partialGrades[gradeIndex].GradeNumber < partialGrades[gradeIndex - 1].GradeNumber)
                        gradeDeclines++;
                }
                if (gradeDeclines > 0)
                {
                    riskScore += gradeDeclines;
                    if (gradeDeclines >= 2)
                        isHighRisk = true;
                    causes.Add(gradeDeclines == 1
                        ? "Descenso en la nota de un parcial"
                        : $"Descenso en las notas de {gradeDeclines} parciales");
                }

                if (enrollment.ExpirationDate.HasValue
                    && (enrollment.ExpirationDate.Value.Date - today).TotalDays <= 90)
                {
                    var daysUntilExpiration = (enrollment.ExpirationDate.Value.Date - today).TotalDays;
                    if (daysUntilExpiration < 0)
                    {
                        isHighRisk = true;
                        riskScore += 3;
                        causes.Add("Regularidad vencida");
                    }
                    else if (daysUntilExpiration <= 30)
                    {
                        riskScore += 2;
                        causes.Add("Regularidad próxima a vencer");
                    }
                    else
                    {
                        riskScore++;
                        causes.Add("Regularidad próxima a vencer");
                    }
                }

                if (riskScore >= 4)
                    isHighRisk = true;

                rows.Add(new StudentInDangerDTO
                {
                    FileDivisionId = enrollment.FileDivisionId,
                    FileCurriculumId = null,
                    PersonId = enrollment.PersonId,
                    DocumentNumber = enrollment.DocumentNumber,
                    StudentName = enrollment.StudentName,
                    CareerName = enrollment.CareerName,
                    SubjectName = enrollment.SubjectName,
                    TeacherName = enrollment.TeacherName ?? "Sin docente asignado",
                    Risk = isHighRisk ? "Alto" : riskScore > 0 ? "Medio" : "Bajo",
                    Causes = causes.Count == 0 ? "Sin indicadores de riesgo detectados" : string.Join("; ", causes),
                    Status = enrollment.StudentRiskFollowUpStatus.ToString()
                });
            }

            // La documentación corresponde al legajo/carrera, no a un espacio curricular.
            // Se agrega una única fila general por legajo con cursados activos no aprobados.
            foreach (var enrollment in enrollments
                .GroupBy(item => item.FileCurriculumId)
                .Select(group => group.First())
                .Select(item =>
                {
                    var missingDocuments = new List<string>();
                    if (!item.HasDniDocument) missingDocuments.Add("DNI");
                    if (!item.HasPictureDocument) missingDocuments.Add("Fotografía");
                    if (!item.HasBirthdateDocument) missingDocuments.Add("Partida de nacimiento");

                    if (!annualDocumentationByFile.TryGetValue(item.FileId, out var annualDocumentation))
                    {
                        missingDocuments.AddRange(["CUS", "CNIRDS", "CDA", "Cooperadora"]);
                    }
                    else
                    {
                        if (!annualDocumentation.CUS) missingDocuments.Add("CUS");
                        if (!annualDocumentation.CNIRDS) missingDocuments.Add("CNIRDS");
                        if (!annualDocumentation.CDA) missingDocuments.Add("CDA");
                        if (!annualDocumentation.Cooperative) missingDocuments.Add("Cooperadora");
                    }

                    return new { Enrollment = item, MissingDocuments = missingDocuments };
                })
                .Where(item => item.MissingDocuments.Count > 0))
            {
                rows.Add(new StudentInDangerDTO
                {
                    FileDivisionId = null,
                    FileCurriculumId = enrollment.Enrollment.FileCurriculumId,
                    PersonId = enrollment.Enrollment.PersonId,
                    DocumentNumber = enrollment.Enrollment.DocumentNumber,
                    StudentName = enrollment.Enrollment.StudentName,
                    CareerName = enrollment.Enrollment.CareerName,
                    SubjectName = string.Empty,
                    TeacherName = string.Empty,
                    Risk = enrollment.MissingDocuments.Count >= 3 ? "Medio" : "Bajo",
                    Causes = $"Falta documentación ({enrollment.MissingDocuments.Count}): {string.Join(", ", enrollment.MissingDocuments)}",
                    Status = enrollment.Enrollment.DocumentationStatus.ToString()
                });
            }

            rows = rows.OrderBy(row => row.Risk == "Alto" ? 0 : row.Risk == "Medio" ? 1 : 2)
                .ThenBy(row => row.StudentName)
                .ThenBy(row => row.CareerName)
                .ThenBy(row => row.SubjectName)
                .ToList();

            return new ResponseDTO<List<StudentInDangerDTO>>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Listado de estudiantes en riesgo obtenido con éxito.",
                Object = rows
            };
        }
        catch (Exception exception)
        {
            Console.WriteLine($"Error al obtener estudiantes en riesgo: {exception}");
            return new ResponseDTO<List<StudentInDangerDTO>>
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "No se pudo obtener el listado de estudiantes en riesgo.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<string>> UpdateStudentRiskStatus(UpdateStudentRiskStatusDTO request)
    {
        using var transaction = await bbdd.Database.BeginTransactionAsync();
        try
        {
            if ((request.FileDivisionId.HasValue == request.FileCurriculumId.HasValue)
                || !Enum.TryParse<EnumStudentRiskFollowUpStatus>(request.Status, true, out var parsedStatus)
                || !Enum.IsDefined(parsedStatus))
                throw new Exception("BusinessRule_000");

            if (request.FileDivisionId.HasValue)
            {
                var enrollment = await bbdd.FileDivisions.FirstOrDefaultAsync(fileDivision => fileDivision.Id == request.FileDivisionId.Value
                    && fileDivision.state
                    && fileDivision.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado
                    && fileDivision.StudentFileSubjectStatus != EnumStudentFileSubjectStatus.Aprobado
                    && fileDivision.Division != null
                    && fileDivision.Division.state
                    && fileDivision.Division.SchoolYear != null
                    && fileDivision.Division.SchoolYear.state);

                if (enrollment == null)
                    throw new Exception("BusinessRule_001");

                enrollment.StudentRiskFollowUpStatus = parsedStatus;
            }
            else
            {
                var fileCurriculum = await bbdd.FileCurriculum.FirstOrDefaultAsync(item => item.Id == request.FileCurriculumId!.Value
                    && item.state
                    && item.File.state
                    && item.File.Student.state
                    && bbdd.FileDivisions.Any(fileDivision => fileDivision.FileCurriculumId == item.Id
                        && fileDivision.state
                        && fileDivision.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado
                        && fileDivision.StudentFileSubjectStatus != EnumStudentFileSubjectStatus.Aprobado
                        && fileDivision.Division != null
                        && fileDivision.Division.state
                        && fileDivision.Division.SchoolYear != null
                        && fileDivision.Division.SchoolYear.state)
                    && (!item.File.DNI
                        || !item.File.Picture
                        || !item.File.BirthdateDocument
                        || !item.File.Documentations.Any(documentation => documentation.state
                            && documentation.Date == DateTime.Today.Year
                            && documentation.CUS
                            && documentation.CNIRDS
                            && documentation.CDA
                            && documentation.Cooperative)));

                if (fileCurriculum == null)
                    throw new Exception("BusinessRule_002");

                fileCurriculum.DocumentationRiskFollowUpStatus = parsedStatus;
            }

            await bbdd.SaveChangesAsync();
            await transaction.CommitAsync();

            return new ResponseDTO<string>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Estado de seguimiento actualizado con éxito.",
                Object = "El estado se guardó correctamente."
            };

        }
        catch (Exception ex)
        {

            await transaction.RollbackAsync();
            if (ex.Message == "BusinessRule_000")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "El estado de seguimiento seleccionado no es válido.",
                    Object = null
                };
            if (ex.Message == "BusinessRule_001")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No se encontró un cursado vigente para actualizar.",
                    Object = null
                };
            if (ex.Message == "BusinessRule_002")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "No se encontró un legajo con documentación incompleta en cursados vigentes.",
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

    public async Task<ResponseDTO<List<StudentFileDivisionReadDTO>>> GetStudentsBySchoolYearId(long schoolYearId)
    {

        try
        {
            var curriculum = await bbdd.Set<SchoolYear>()
                .AsNoTracking()
                .Where(sy => sy.Id == schoolYearId)
                .Select(sy => sy.Curriculum)
                .FirstOrDefaultAsync();

            if (curriculum == null)
            {
                throw new Exception("BusinessRule_000");
            }

            var fileCurriculums = await bbdd.Set<FileCurriculum>()
                .AsNoTracking()
                .Where(fc => fc.CurriculumId == curriculum!.Id)
                .Select(fc => fc.FileId)
                .ToListAsync();

            if (!fileCurriculums.Any())
            {
                return new ResponseDTO<List<StudentFileDivisionReadDTO>>()
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "¡No hay estudiantes registrados para el año escolar indicado!",
                    Object = new List<StudentFileDivisionReadDTO>()
                };
            }
            /*
            var files = await bbdd.Set<File>()
                .AsNoTracking()
                .Where(f => fileCurriculums.Contains(f.Id))
                .ToListAsync();*/

            var students = await bbdd.Set<Person>()
                .Where(p => p.Files.Any(f => fileCurriculums.Contains(f.Id)))
                .Select(p => new StudentFileDivisionReadDTO()
                {
                    FileId = p.Files.FirstOrDefault(f => fileCurriculums.Contains(f.Id))!.Id,
                    FileCode = p.Files.FirstOrDefault(f => fileCurriculums.Contains(f.Id))!.Code,
                    FirstName = p.Firstname,
                    LastName = p.Lastname,
                    DocumentNumber = p.DocumentNumber
                })
                .ToListAsync();
            return new ResponseDTO<List<StudentFileDivisionReadDTO>>()
            {
                StatusCode = HttpStatusCode.OK,
                Message = "¡Listado de estudiantes por año escolar obtenido con éxito!",
                Object = students
            };
        }
        catch (Exception e)
        {

            if (e.Message == "BusinessRule_000")
                return new ResponseDTO<List<StudentFileDivisionReadDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "¡No se encontró el año escolar especificado o no tiene un plan de estudio asignado!",
                    Object = null
                };

            Console.WriteLine($"Error al intentar obtener el listado de estudiantes por año escolar: " + e.Message);
            return new ResponseDTO<List<StudentFileDivisionReadDTO>>()
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "¡Hubo un error al intentar obtener el listado de estudiantes por año escolar!",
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
            if (!belongsToStudent)
            {
                throw new Exception("BusinessRule_000");
            }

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

            if (ex.Message == "BusinessRule_000")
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
            if (!belongsToStudent)
            {
                throw new Exception("BusinessRule_000");
            }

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

            if (ex.Message == "BusinessRule_000")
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


    private static bool HasExcelSignature(byte[] fileBytes)
    {
        var isXlsx = fileBytes.Length >= 4 && fileBytes[0] == 0x50 && fileBytes[1] == 0x4B &&
                     fileBytes[2] == 0x03 && fileBytes[3] == 0x04;
        var isXls = fileBytes.Length >= 8 && fileBytes[0] == 0xD0 && fileBytes[1] == 0xCF &&
                    fileBytes[2] == 0x11 && fileBytes[3] == 0xE0 && fileBytes[4] == 0xA1 &&
                    fileBytes[5] == 0xB1 && fileBytes[6] == 0x1A && fileBytes[7] == 0xE1;

        return isXlsx || isXls;
    }

    private static string[] SplitDelimitedLine(string line, char delimiter)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var insideQuotes = false;

        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (character == '"')
            {
                if (insideQuotes && index + 1 < line.Length && line[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else
                {
                    insideQuotes = !insideQuotes;
                }
            }
            else if (character == delimiter && !insideQuotes)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else
            {
                field.Append(character);
            }
        }

        fields.Add(field.ToString());
        return fields.ToArray();
    }

    private static List<StudentImportDTO> ReadDelimitedStudents(byte[] fileBytes)
    {
        string contents;
        try
        {
            contents = new UTF8Encoding(false, true).GetString(fileBytes);
        }
        catch (DecoderFallbackException)
        {
            // Algunas exportaciones guardadas como .xls son texto ANSI (Windows-1252).
            contents = Encoding.Latin1.GetString(fileBytes);
        }

        var lines = contents.TrimStart('\uFEFF')
            .Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2)
            throw new InvalidDataException("El archivo de texto no contiene encabezados y filas de estudiantes.");

        var header = lines[0];
        var delimiter = header.Count(character => character == '\t') >= header.Count(character => character == ',')
            ? '\t'
            : ',';
        if (!header.Contains(delimiter))
            throw new InvalidDataException("El archivo no tiene una firma de Excel ni un formato tabulado o CSV reconocido.");

        var students = new List<StudentImportDTO>();
        for (var index = 1; index < lines.Length; index++)
        {
            var columns = SplitDelimitedLine(lines[index], delimiter);
            if (columns.Length < 4) continue;

            var documentNumber = columns[0].Trim();
            if (string.IsNullOrWhiteSpace(documentNumber)) continue;

            students.Add(new StudentImportDTO
            {
                DocumentNumber = documentNumber,
                LastName = columns[2].Trim(),
                FirstName = columns[3].Trim()
            });
        }

        return students;
    }

    public async Task<ResponseDTO<int?>> ImportStudentsFromExcel(Stream fileStream)
    {
        using var transaction = await bbdd.Database.BeginTransactionAsync();
        try
        {
            using var fileBuffer = new MemoryStream();
            if (fileStream.CanSeek) fileStream.Position = 0;
            await fileStream.CopyToAsync(fileBuffer);
            var fileBytes = fileBuffer.ToArray();

            List<StudentImportDTO> studentsToImport;
            if (HasExcelSignature(fileBytes))
            {
                using var workbookStream = new MemoryStream(fileBytes);
                using var reader = ExcelReaderFactory.CreateReader(workbookStream);
                var result = reader.AsDataSet(new ExcelDataSetConfiguration()
                {
                    ConfigureDataTable = (_) => new ExcelDataTableConfiguration()
                    {
                        UseHeaderRow = true
                    }
                });

                if (result.Tables.Count == 0)
                    throw new InvalidDataException("El libro de Excel no contiene hojas con datos.");

                DataTable table = result.Tables[0];
                studentsToImport = new List<StudentImportDTO>();
                foreach (DataRow row in table.Rows)
                {
                    var docNumber = row[0]?.ToString()?.Trim();
                    var lastName = row[2]?.ToString()?.Trim();
                    var firstName = row[3]?.ToString()?.Trim();

                    if (string.IsNullOrEmpty(docNumber)) continue;

                    studentsToImport.Add(new StudentImportDTO
                    {
                        DocumentNumber = docNumber,
                        LastName = lastName,
                        FirstName = firstName
                    });
                }
            }
            else
            {
                studentsToImport = ReadDelimitedStudents(fileBytes);
            }

            if (!studentsToImport.Any())
            {
                throw new Exception("BusinessRule_000");
            }

            var incomingDocs = studentsToImport.Select(s => s.DocumentNumber).ToList();

            var existingDocs = await bbdd.People
                .Where(p => incomingDocs.Contains(p.DocumentNumber))
                .Select(p => p.DocumentNumber)
                .ToListAsync();

            var processedDocsInFile = new HashSet<string>();
            var newPersons = new List<Person>();

            foreach (var dto in studentsToImport)
            {
                bool existsInDb = existingDocs.Contains(dto.DocumentNumber);
                bool isDuplicateInFile = !processedDocsInFile.Add(dto.DocumentNumber);

                if (!existsInDb && !isDuplicateInFile)
                {
                    var user = new IdentityUser
                    {
                        UserName = dto.DocumentNumber,
                        Email = $"{dto.DocumentNumber}@escuela.com",
                        EmailConfirmed = true
                    };

                    var createResult = await userManager.CreateAsync(user, $"{dto.DocumentNumber}");

                    if (createResult.Succeeded)
                    {
                        await userManager.AddToRoleAsync(user, "Estudiante");

                        newPersons.Add(new Person
                        {
                            UserId = user.Id,
                            DocumentNumber = dto.DocumentNumber,
                            Lastname = dto.LastName,
                            Firstname = dto.FirstName,
                            CUIL = dto.DocumentNumber,
                            TypeDocument = "DNI",
                            Gender = "Otro",
                            Birthdate = DateTime.MinValue,
                            CreatedAt = DateTime.Now,
                            state = true,
                            Observations = string.Empty,
                            PracticePlace = string.Empty,

                            Location = new Location
                            {
                                Country = string.Empty,
                                Province = string.Empty,
                                Department = string.Empty,
                                Address = string.Empty,
                                CreatedAt = DateTime.Now,
                                state = true
                            },

                            Contact = new Contact
                            {
                                Email = string.Empty,
                                PhoneNumber = string.Empty,
                                EmergencyNumber = string.Empty,
                                ContactNameEmergency = string.Empty,
                                CreatedAt = DateTime.Now,
                                state = true
                            }
                        });
                    }
                }
            }

            int importedCount = 0;
            if (newPersons.Any())
            {
                await bbdd.People.AddRangeAsync(newPersons);
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();
                importedCount = newPersons.Count;
            }

            return new ResponseDTO<int?>
            {
                StatusCode = System.Net.HttpStatusCode.OK,
                Message = $"Se importaron {importedCount} estudiantes correctamente.",
                Object = importedCount
            };
        }
        catch (Exception ex)
        {

            await transaction.RollbackAsync();
            if (ex.Message == "BusinessRule_000")
                return new ResponseDTO<int?>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "El archivo Excel no contiene datos válidos para importar.",
                    Object = null
                };

            return new ResponseDTO<int?>
            {
                StatusCode = System.Net.HttpStatusCode.InternalServerError,
                Message = $"Error al procesar el archivo Excel: {ex.Message}",
                Object = null
            };
        }

    }
}
