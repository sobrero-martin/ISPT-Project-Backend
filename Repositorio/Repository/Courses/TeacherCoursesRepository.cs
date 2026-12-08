using BD;
using BD.Entities;
using DTO.DTOs.CoursesDTO;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.SchoolYearDTO;
using Microsoft.EntityFrameworkCore;
using Repositorio.Repository.Courses;
using System.Net;

namespace Repositorio.Repository;

public class TeacherCoursesRepository : ITeacherCoursesRepository
{
    private readonly AppDbContext bbdd;

    public TeacherCoursesRepository(AppDbContext bbdd)
    {
        this.bbdd = bbdd;
    }

    public async Task<ResponseDTO<List<TeacherCoursesDTO>>> GetCoursesByTeacherId(long teacherId)
    {
        try
        {
            var courses = await bbdd.Divisions
                .AsNoTracking()
                .Where(d => bbdd.TeacherDivisions.Any(td => td.TeacherId == teacherId && td.DivisionId == d.DivisionTemplateId))
                .Select(d => new TeacherCoursesDTO
                {
                    DivisionId = d.Id,
                    IsClosed = d.DivisionState == "Closed",
                    IsPractical = bbdd.Correlatives.Any(correlative =>
                        correlative.SubjectId == d.DivisionTemplate!.SubjectId && correlative.IsMandatory),
                    Division = d.DivisionTemplate!.Name,
                    Subject = d.DivisionTemplate.Subject!.Name,
                    ContactHour = d.DivisionTemplate.Subject!.ContactHour,
                    SchoolYear = d.SchoolYear!.SchoolYearNumber,
                    Career = d.DivisionTemplate.Subject.Curriculum!.Career!.Name,
                    Curriculum = d.DivisionTemplate.Subject.Curriculum.Resolution
                })
                .ToListAsync();

            if (courses.Count == 0) throw new Exception("TeacherWithoutCoursesAssigned");

            return new ResponseDTO<List<TeacherCoursesDTO>>
            {
                Message = "¡Cursos del docente cargados con éxito!",
                Object = courses,
                StatusCode = HttpStatusCode.OK
            };
        }
        catch (Exception e)
        {
            Console.WriteLine($"Error al intentar obtener los cursos del docente con id ({teacherId}): " + e.Message);

            if (e.Message.Contains("TeacherWithoutCoursesAssigned"))
                return new ResponseDTO<List<TeacherCoursesDTO>>()
                {
                    Message = "¡Docente sin cursos asignados!",
                    Object = null,
                    StatusCode = HttpStatusCode.NotFound
                };

            return new ResponseDTO<List<TeacherCoursesDTO>>()
            {
                Message = "¡Error al intentar obtener los cursos del docente!",
                Object = null,
                StatusCode = HttpStatusCode.InternalServerError
            };
        }
    }

    public async Task<ResponseDTO<List<AttendanceCourseDTO>>> GetAttendanceCourses()
    {
        try
        {
            var courses = await bbdd.Divisions.AsNoTracking()
                .Where(division => division.state && division.DivisionTemplate != null
                    && division.SchoolYear != null && division.SchoolYear.state)
                .OrderByDescending(division => division.SchoolYear!.SchoolYearNumber)
                .ThenBy(division => division.DivisionTemplate!.Subject!.Name)
                .ThenBy(division => division.DivisionTemplate!.Name)
                .Select(division => new AttendanceCourseDTO
                {
                    DivisionId = division.Id,
                    IsClosed = division.DivisionState == "Closed",
                    Division = division.DivisionTemplate!.Name,
                    Subject = division.DivisionTemplate.Subject!.Name,
                    SchoolYear = division.SchoolYear!.SchoolYearNumber,
                    Career = division.DivisionTemplate.Subject.Curriculum!.Career!.Name,
                    Curriculum = division.DivisionTemplate.Subject.Curriculum.Resolution,
                    Teacher = bbdd.TeacherDivisions
                        .Where(assignment => assignment.state && assignment.DivisionId == division.DivisionTemplateId)
                        .OrderBy(assignment => assignment.TeacherStatus)
                        .Select(assignment => assignment.Teacher.Lastname + ", " + assignment.Teacher.Firstname)
                        .FirstOrDefault()
                })
                .ToListAsync();

            return new ResponseDTO<List<AttendanceCourseDTO>>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Cursos disponibles para asistencia.",
                Object = courses
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error al obtener los cursos para asistencia: {ex.Message}");
            return new ResponseDTO<List<AttendanceCourseDTO>>
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al obtener los cursos para asistencia.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<bool>> GetAttendanceCourseStatus(long divisionId)
    {
        try
        {
            var isClosed = await bbdd.Divisions.AsNoTracking()
                .Where(division => division.Id == divisionId && division.state)
                .Select(division => (bool?)(division.DivisionState == "Closed"))
                .FirstOrDefaultAsync();

            if (!isClosed.HasValue)
                throw new Exception("NotFound");

            return new ResponseDTO<bool>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Estado del curso cargado.",
                Object = isClosed.Value
            };
        }
        catch (Exception ex)
        {
            if (ex.Message == "NotFound")
                return new ResponseDTO<bool>
                {
                    StatusCode = HttpStatusCode.NotFound,
                    Message = "No se encontró el curso.",
                    Object = false
                };

            Console.WriteLine($"Error al obtener el estado del curso: {ex.Message}");
            return new ResponseDTO<bool>
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al obtener el estado del curso.",
                Object = false
            };
        }
    }

    public async Task<ResponseDTO<List<CourseStudentDTO>>> GetStudentsByDivisionId(long divisionId, long teacherId)
    {
        try
        {
            var division = await bbdd.Divisions.AsNoTracking()
                .Where(item => item.Id == divisionId && item.state)
                .Select(item => new { item.Id, item.DivisionTemplateId })
                .FirstOrDefaultAsync();

            if (division == null)
                throw new Exception("NotFound");

            var isAssignedTeacher = await bbdd.TeacherDivisions.AnyAsync(item =>
                item.TeacherId == teacherId && item.DivisionId == division.DivisionTemplateId && item.state);
            if (!isAssignedTeacher)
                throw new Exception("BadRequest");

            var enrollments = await bbdd.FileDivisions.AsNoTracking()
                .Where(item => item.state
                    && item.DivisionId == divisionId
                    && item.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado
                    && item.FileCurriculum.state
                    && item.FileCurriculum.File.state)
                .Select(item => new
                {
                    item.Id,
                    PersonId = item.FileCurriculum.File.Student.Id,
                    FileCode = item.FileCurriculum.File.Code,
                    StudentName = item.FileCurriculum.File.Student.Lastname + ", " + item.FileCurriculum.File.Student.Firstname,
                    Status = item.StudentFileSubjectStatus
                })
                .ToListAsync();

            var evaluations = await bbdd.DivisionExams.AsNoTracking()
                .Where(evaluation => evaluation.DivisionId == divisionId && evaluation.state)
                .ToListAsync();
            var evaluationIds = evaluations.Select(evaluation => evaluation.Id).ToList();
            var enrollmentIds = enrollments.Select(enrollment => enrollment.Id).ToList();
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

            var students = new List<CourseStudentDTO>();
            foreach (var enrollment in enrollments)
            {
                var grades = CourseStatusCalculator.GetEffectiveGrades(
                    enrollment.Id, evaluations, courseGrades, recoveryStudents)
                    .Select(grade => (double)grade)
                    .ToList();

                var attendance = courseAttendance
                    .Where(item => item.FileDivisionId == enrollment.Id)
                    .Select(item => item.Status)
                    .ToList();
                students.Add(new CourseStudentDTO
                {
                    FileDivisionId = enrollment.Id,
                    PersonId = enrollment.PersonId,
                    FileCode = enrollment.FileCode,
                    StudentName = enrollment.StudentName,
                    Status = enrollment.Status.ToString(),
                    Average = grades.Count == 0 ? null : Math.Round(grades.Average(), 2),
                    AttendancePercentage = attendance.Count == 0 ? null
                        : Math.Round(attendance.Count(status => status == DTO.ENUM.EnumAttendanceStatus.Presente) * 100d / attendance.Count, 2)
                });
            }

            return new ResponseDTO<List<CourseStudentDTO>>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Estudiantes del curso obtenidos con éxito.",
                Object = students
            };
        }
        catch (Exception e)
        {

            if (e.Message == "NotFound")
                return new ResponseDTO<List<CourseStudentDTO>>
                {
                    StatusCode = HttpStatusCode.BadRequest,
                    Message = "No se encontró el curso seleccionado.",
                    Object = null
                };
            if (e.Message == "BadRequest")
                return new ResponseDTO<List<CourseStudentDTO>>
                {
                    StatusCode = HttpStatusCode.BadRequest,
                    Message = "No estás asignado a este curso.",
                    Object = null
                };

            Console.WriteLine($"Error al obtener estudiantes del curso ({divisionId}): {e}");
            return new ResponseDTO<List<CourseStudentDTO>>
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "No se pudieron obtener los estudiantes del curso.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<FileDivisionObservationReadDTO>> GetFileDivisionObservation(long fileDivisionId, long teacherId)
    {
        try
        {
            var enrollment = await bbdd.FileDivisions.AsNoTracking()
                .Where(item => item.Id == fileDivisionId && item.state
                    && item.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado
                    && item.Division != null && item.Division.state)
                .Select(item => new
                {
                    item.Id,
                    item.FileDivisionObservations,
                    item.Division!.DivisionTemplateId
                })
                .FirstOrDefaultAsync();

            if (enrollment == null)
                throw new Exception("NotFound");

            var isAssignedTeacher = await bbdd.TeacherDivisions.AnyAsync(item =>
                item.TeacherId == teacherId && item.DivisionId == enrollment.DivisionTemplateId && item.state);
            if (!isAssignedTeacher)
                throw new Exception("BadRequest");

            return new ResponseDTO<FileDivisionObservationReadDTO>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Observación del cursado obtenida con éxito.",
                Object = new FileDivisionObservationReadDTO
                {
                    FileDivisionId = enrollment.Id,
                    Observation = enrollment.FileDivisionObservations
                }
            };

        }
        catch (Exception ex)
        {

            if (ex.Message == "NotFound")
                return new ResponseDTO<FileDivisionObservationReadDTO>
                {
                    StatusCode = HttpStatusCode.BadRequest,
                    Message = "No se encontró la inscripción del estudiante.",
                    Object = null
                };
            if (ex.Message == "BadRequest")
                return new ResponseDTO<FileDivisionObservationReadDTO>
                {
                    StatusCode = HttpStatusCode.BadRequest,
                    Message = "No estás asignado a este curso.",
                    Object = null
                };

            return new ResponseDTO<FileDivisionObservationReadDTO>
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<string>> UpdateFileDivisionObservation(FileDivisionObservationPostDTO observation, long teacherId)
    {
        using var transaction = await bbdd.Database.BeginTransactionAsync();
        try
        {
            var enrollment = await bbdd.FileDivisions
                .Include(item => item.Division)
                .FirstOrDefaultAsync(item => item.Id == observation.FileDivisionId && item.state
                    && item.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado
                    && item.Division != null && item.Division.state);

            if (enrollment == null)
                throw new Exception("NotFound");

            var isAssignedTeacher = await bbdd.TeacherDivisions.AnyAsync(item =>
                item.TeacherId == teacherId && item.DivisionId == enrollment.Division!.DivisionTemplateId && item.state);
            if (!isAssignedTeacher)
                throw new Exception("BadRequest");

            enrollment.FileDivisionObservations = observation.Observation;
            await bbdd.SaveChangesAsync();
            await transaction.CommitAsync();

            return new ResponseDTO<string>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Observación del cursado actualizada con éxito.",
                Object = "Observación guardada."
            };

        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            if (ex.Message == "NotFound")
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.BadRequest,
                    Message = "No se encontró la inscripción del estudiante.",
                    Object = null
                };
            if (ex.Message == "BadRequest")
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.BadRequest,
                    Message = "No estás asignado a este curso.",
                    Object = null
                };

            return new ResponseDTO<string>
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }

    }

    public async Task<ResponseDTO<string>> CloseDivision(long divisionId, long teacherId)
    {
        using var transaction = await bbdd.Database.BeginTransactionAsync();
        try
        {
            var division = await bbdd.Divisions.FirstOrDefaultAsync(d => d.Id == divisionId);
            if (division == null) throw new Exception("NotFound");
            if (!await bbdd.TeacherDivisions.AnyAsync(td => td.DivisionId == division.DivisionTemplateId && td.TeacherId == teacherId))
                throw new Exception("BadRequest");
            if (division.DivisionState == "Closed")
                throw new Exception("Closed");

            var enrollments = await bbdd.FileDivisions
                .Where(fd => fd.DivisionId == divisionId && fd.state && fd.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado)
                .ToListAsync();
            var subjectId = await bbdd.DivisionTemplates
                .Where(template => template.Id == division.DivisionTemplateId)
                .Select(template => template.SubjectId)
                .FirstAsync();
            var isPractical = await bbdd.Correlatives
                .AnyAsync(correlative => correlative.SubjectId == subjectId && correlative.IsMandatory);
            var exams = await bbdd.DivisionExams.Where(e => e.DivisionId == divisionId && e.state).ToListAsync();
            var examIds = exams.Select(exam => exam.Id).ToList();
            var enrollmentIds = enrollments.Select(fd => fd.Id).ToList();

            var grades = await bbdd.Grades
                .Where(grade => grade.state && enrollmentIds.Contains(grade.FileDivisionId))
                .ToListAsync();
            var attendance = await bbdd.Attendances
                .Where(a => a.state && a.AttendanceDay.state && enrollmentIds.Contains(a.FileDivisionId)
                    && a.Status != DTO.ENUM.EnumAttendanceStatus.Pendiente)
                .ToListAsync();
            var recoveryStudents = await bbdd.DivisionExamRecoveryStudents
                .Where(item => examIds.Contains(item.DivisionExamId)
                    && enrollmentIds.Contains(item.FileDivisionId))
                .ToListAsync();
            var expirationDate = DateTime.Today.AddMonths(isPractical ? 6 : 24);

            foreach (var enrollment in enrollments)
            {
                if (enrollment.StudentFileSubjectStatus == DTO.ENUM.EnumStudentFileSubjectStatus.Aprobado)
                    continue;

                var calculatedStatus = CourseStatusCalculator.Calculate(
                    enrollment.Id, exams, grades, recoveryStudents, attendance, isPractical);
                enrollment.StudentFileSubjectStatus = calculatedStatus == DTO.ENUM.EnumStudentFileSubjectStatus.SinCursar
                    ? DTO.ENUM.EnumStudentFileSubjectStatus.Libre
                    : calculatedStatus;
                enrollment.StudentSubjectDateExpiration = enrollment.StudentFileSubjectStatus == DTO.ENUM.EnumStudentFileSubjectStatus.Regular
                    || (!isPractical && enrollment.StudentFileSubjectStatus == DTO.ENUM.EnumStudentFileSubjectStatus.Promocional)
                    ? expirationDate
                    : null;
            }

            var promotedEnrollmentIds = enrollments
                .Where(enrollment => enrollment.StudentFileSubjectStatus == DTO.ENUM.EnumStudentFileSubjectStatus.Promocional)
                .Select(enrollment => enrollment.Id)
                .ToList();

            var iefi = await bbdd.IEFIs.FirstOrDefaultAsync(item => item.DivisionId == divisionId && item.state);
            if (promotedEnrollmentIds.Count > 0 && iefi == null)
            {
                iefi = new IEFI { DivisionId = divisionId, Date = DateTime.Today, Time = TimeOnly.MinValue };
                bbdd.IEFIs.Add(iefi);
                await bbdd.SaveChangesAsync();
            }

            if (iefi != null)
            {
                iefi.IsFinalized = false;
                var currentIEFIGrades = await bbdd.IEFIGrades
                    .Where(grade => grade.IEFIId == iefi.Id)
                    .ToListAsync();
                var promotedIds = promotedEnrollmentIds.ToHashSet();

                var pendingRegistrationsToRemove = currentIEFIGrades
                    .Where(grade => !promotedIds.Contains(grade.FileDivisionId)
                        && !grade.Grade.HasValue
                        && (grade.GradeState == null || grade.GradeState == DTO.ENUM.EnumFinalGradeForIEFIandFExam.Pendiente))
                    .ToList();
                bbdd.IEFIGrades.RemoveRange(pendingRegistrationsToRemove);

                var alreadyRegisteredIds = currentIEFIGrades
                    .Where(grade => promotedIds.Contains(grade.FileDivisionId)
                        && !pendingRegistrationsToRemove.Contains(grade))
                    .Select(grade => grade.FileDivisionId)
                    .ToHashSet();
                bbdd.IEFIGrades.AddRange(promotedEnrollmentIds
                    .Where(fileDivisionId => !alreadyRegisteredIds.Contains(fileDivisionId))
                    .Select(fileDivisionId => new IEFIGrade
                    {
                        IEFIId = iefi.Id,
                        FileDivisionId = fileDivisionId,
                        GradeState = DTO.ENUM.EnumFinalGradeForIEFIandFExam.Pendiente
                    }));
            }

            division.DivisionState = "Closed";
            await bbdd.SaveChangesAsync();
            await transaction.CommitAsync();

            return new()
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Curso cerrado y regularidades calculadas.",
                Object = "Curso cerrado."
            };

        }
        catch (Exception ex)
        {

            await transaction.RollbackAsync();
            if (ex.Message == "NotFound")
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.BadRequest,
                    Message = "No se encontró el curso.",
                    Object = null
                };
            if (ex.Message == "BadRequest")
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.BadRequest,
                    Message = "No estás asignado a este curso.",
                    Object = null
                };
            if (ex.Message == "Closed")
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.BadRequest,
                    Message = "El curso ya está cerrado.",
                    Object = null
                };

            return new ResponseDTO<string>
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<List<ScheduleDTO>>> GetScheduleByDivisionId(long id)
    {
        try
        {
            return new ResponseDTO<List<ScheduleDTO>>
            {
                Message = "¡Horarios de la divisón obtenidos con éxito!",
                Object = await bbdd.Schedules.Where(s => s.DivisionId == id).Select(s => new ScheduleDTO
                {
                    Day = s.Day,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime
                }).ToListAsync(),
                StatusCode = HttpStatusCode.OK
            };
        }
        catch (Exception e)
        {
            Console.WriteLine($"Error al intentar obtener el horario de la división: " + e.Message);

            return new ResponseDTO<List<ScheduleDTO>>()
            {
                Message = "¡Error al intentar obtener el horario de la división!",
                Object = null,
                StatusCode = HttpStatusCode.InternalServerError
            };
        }
    }
}
