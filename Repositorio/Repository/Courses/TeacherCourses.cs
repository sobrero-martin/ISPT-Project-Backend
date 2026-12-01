using BD;
using BD.Entidades;
using BD.Entities;
using DTO.DTOs.CoursesDTO;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.SchoolYearDTO;
using Microsoft.EntityFrameworkCore;
using Repositorio.Repository.Courses;
using System.Net;

namespace Repositorio.Repository;

public class TeacherCourses : ITeacherCourses
{
    private readonly AppDbContext bbdd;

    public TeacherCourses(AppDbContext bbdd)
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
                    Division = d.DivisionTemplate!.Name,
                    Subject = d.DivisionTemplate.Subject!.Name,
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

    public async Task<ResponseDTO<List<CourseStudentDTO>>> GetStudentsByDivisionId(long divisionId, long teacherId)
    {
        try
        {
            var division = await bbdd.Divisions.AsNoTracking()
                .Where(item => item.Id == divisionId && item.state)
                .Select(item => new { item.Id, item.DivisionTemplateId })
                .FirstOrDefaultAsync();

            if (division == null)
                return new ResponseDTO<List<CourseStudentDTO>>
                {
                    StatusCode = HttpStatusCode.NotFound,
                    Message = "No se encontró el curso seleccionado.",
                    Object = null
                };

            var isAssignedTeacher = await bbdd.TeacherDivisions.AnyAsync(item =>
                item.TeacherId == teacherId && item.DivisionId == division.DivisionTemplateId && item.state);
            if (!isAssignedTeacher)
                return new ResponseDTO<List<CourseStudentDTO>>
                {
                    StatusCode = HttpStatusCode.Forbidden,
                    Message = "No estás asignado a este curso.",
                    Object = null
                };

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

            var evaluationIds = await bbdd.DivisionExams.AsNoTracking()
                .Where(evaluation => evaluation.DivisionId == divisionId && evaluation.state)
                .Select(evaluation => evaluation.Id)
                .ToListAsync();
            var enrollmentIds = enrollments.Select(enrollment => enrollment.Id).ToList();
            var courseGrades = await bbdd.Grades.AsNoTracking()
                .Where(grade => grade.state && enrollmentIds.Contains(grade.FileDivisionId)
                    && evaluationIds.Contains(grade.DivisionExamId))
                .ToListAsync();
            var courseAttendance = await bbdd.Attendances.AsNoTracking()
                .Where(item => item.state && item.AttendanceDay.state
                    && enrollmentIds.Contains(item.FileDivisionId)
                    && item.Status != DTO.ENUM.EnumAttendanceStatus.Pendiente)
                .ToListAsync();

            var students = new List<CourseStudentDTO>();
            foreach (var enrollment in enrollments)
            {
                var grades = courseGrades
                    .Where(grade => grade.FileDivisionId == enrollment.Id)
                    .Select(grade => (double)grade.GradeNumber)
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
            Console.WriteLine($"Error al obtener estudiantes del curso ({divisionId}): {e}");
            return new ResponseDTO<List<CourseStudentDTO>>
            {
                StatusCode = HttpStatusCode.InternalServerError,
                Message = "No se pudieron obtener los estudiantes del curso.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<FileDivisionObservationDTO>> GetFileDivisionObservation(long fileDivisionId, long teacherId)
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
            return new ResponseDTO<FileDivisionObservationDTO>
            {
                StatusCode = HttpStatusCode.NotFound,
                Message = "No se encontró la inscripción del estudiante.",
                Object = null
            };

        var isAssignedTeacher = await bbdd.TeacherDivisions.AnyAsync(item =>
            item.TeacherId == teacherId && item.DivisionId == enrollment.DivisionTemplateId && item.state);
        if (!isAssignedTeacher)
            return new ResponseDTO<FileDivisionObservationDTO>
            {
                StatusCode = HttpStatusCode.Forbidden,
                Message = "No estás asignado a este curso.",
                Object = null
            };

        return new ResponseDTO<FileDivisionObservationDTO>
        {
            StatusCode = HttpStatusCode.OK,
            Message = "Observación del cursado obtenida con éxito.",
            Object = new FileDivisionObservationDTO
            {
                FileDivisionId = enrollment.Id,
                Observation = enrollment.FileDivisionObservations
            }
        };
    }

    public async Task<ResponseDTO<string>> UpdateFileDivisionObservation(FileDivisionObservationDTO observation, long teacherId)
    {
        var enrollment = await bbdd.FileDivisions
            .Include(item => item.Division)
            .FirstOrDefaultAsync(item => item.Id == observation.FileDivisionId && item.state
                && item.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado
                && item.Division != null && item.Division.state);

        if (enrollment == null)
            return new ResponseDTO<string>
            {
                StatusCode = HttpStatusCode.NotFound,
                Message = "No se encontró la inscripción del estudiante.",
                Object = null
            };

        var isAssignedTeacher = await bbdd.TeacherDivisions.AnyAsync(item =>
            item.TeacherId == teacherId && item.DivisionId == enrollment.Division!.DivisionTemplateId && item.state);
        if (!isAssignedTeacher)
            return new ResponseDTO<string>
            {
                StatusCode = HttpStatusCode.Forbidden,
                Message = "No estás asignado a este curso.",
                Object = null
            };

        enrollment.FileDivisionObservations = observation.Observation;
        if (observation.UpdatedById.HasValue) enrollment.UpdatedBy = observation.UpdatedById.Value;
        await bbdd.SaveChangesAsync();

        return new ResponseDTO<string>
        {
            StatusCode = HttpStatusCode.OK,
            Message = "Observación del cursado actualizada con éxito.",
            Object = "Observación guardada."
        };
    }

    public async Task<ResponseDTO<string>> CloseDivision(long divisionId, long teacherId)
    {
        await using var transaction = await bbdd.Database.BeginTransactionAsync();
        var division = await bbdd.Divisions.FirstOrDefaultAsync(d => d.Id == divisionId);
        if (division == null) return new() { StatusCode = HttpStatusCode.NotFound, Message = "No se encontró el curso." };
        if (!await bbdd.TeacherDivisions.AnyAsync(td => td.DivisionId == division.DivisionTemplateId && td.TeacherId == teacherId))
            return new() { StatusCode = HttpStatusCode.Forbidden, Message = "No estás asignado a este curso." };
        if (division.DivisionState == "Closed")
            return new() { StatusCode = HttpStatusCode.Conflict, Message = "El curso ya está cerrado." };

        var enrollments = await bbdd.FileDivisions
            .Where(fd => fd.DivisionId == divisionId && fd.state && fd.FileDivisionAdmitedStatus == DTO.ENUM.EnumFileDivisionAdmitedStatus.Aceptado)
            .ToListAsync();
        var exams = await bbdd.DivisionExams.Where(e => e.DivisionId == divisionId && e.state).Select(e => e.Id).ToListAsync();
        var grades = await bbdd.Grades.Where(g => g.state && exams.Contains(g.DivisionExamId)).ToListAsync();
        var enrollmentIds = enrollments.Select(fd => fd.Id).ToList();
        var attendance = await bbdd.Attendances
            .Where(a => a.state && a.AttendanceDay.state && enrollmentIds.Contains(a.FileDivisionId)
                && a.Status != DTO.ENUM.EnumAttendanceStatus.Pendiente)
            .ToListAsync();
        var expirationDate = DateTime.Today.AddYears(2);

        foreach (var enrollment in enrollments)
        {
            var calculatedStatus = CourseStatusCalculator.Calculate(
                enrollment.Id, exams, grades, attendance);
            enrollment.StudentFileSubjectStatus = calculatedStatus == DTO.ENUM.EnumStudentFileSubjectStatus.SinCursar
                ? DTO.ENUM.EnumStudentFileSubjectStatus.Libre
                : calculatedStatus;
            enrollment.StudentSubjectDateExpiration = enrollment.StudentFileSubjectStatus is DTO.ENUM.EnumStudentFileSubjectStatus.Regular
                or DTO.ENUM.EnumStudentFileSubjectStatus.Promocional
                ? expirationDate
                : null;
        }

        var promotedEnrollmentIds = enrollments
            .Where(enrollment => enrollment.StudentFileSubjectStatus == DTO.ENUM.EnumStudentFileSubjectStatus.Promocional)
            .Select(enrollment => enrollment.Id)
            .ToList();

        if (promotedEnrollmentIds.Count > 0)
        {
            var iefi = await bbdd.IEFIs.FirstOrDefaultAsync(item => item.DivisionId == divisionId && item.state);
            if (iefi == null)
            {
                iefi = new IEFI { DivisionId = divisionId, Date = DateTime.Today, Time = TimeOnly.MinValue };
                bbdd.IEFIs.Add(iefi);
                await bbdd.SaveChangesAsync();
            }

            var alreadyRegisteredIds = await bbdd.IEFIGrades
                .Where(grade => grade.IEFIId == iefi.Id && promotedEnrollmentIds.Contains(grade.FileDivisionId))
                .Select(grade => grade.FileDivisionId)
                .ToListAsync();
            bbdd.IEFIGrades.AddRange(promotedEnrollmentIds
                .Except(alreadyRegisteredIds)
                .Select(fileDivisionId => new IEFIGrade { IEFIId = iefi.Id, FileDivisionId = fileDivisionId }));
        }

        division.DivisionState = "Closed";
        await bbdd.SaveChangesAsync();
        await transaction.CommitAsync();
        return new() { StatusCode = HttpStatusCode.OK, Message = "Curso cerrado y regularidades calculadas.", Object = "Curso cerrado." };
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
        catch(Exception e)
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
