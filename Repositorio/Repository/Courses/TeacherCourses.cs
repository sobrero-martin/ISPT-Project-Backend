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
        var exams = await bbdd.DivisionExams.Where(e => e.DivisionId == divisionId && e.state).ToListAsync();
        var examIds = exams.Select(exam => exam.Id).ToList();
        var enrollmentIds = enrollments.Select(fd => fd.Id).ToList();
        // Incluir todas las notas activas del cursado para que una instancia marcada inactiva
        // no oculte una calificación menor a 7 al determinar la promoción para IEFI.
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
        var expirationDate = DateTime.Today.AddYears(2);

        foreach (var enrollment in enrollments)
        {
            // Una aprobación obtenida en IEFI o mesa de examen no se revierte al volver a cerrar el cursado.
            if (enrollment.StudentFileSubjectStatus == DTO.ENUM.EnumStudentFileSubjectStatus.Aprobado)
                continue;

            var calculatedStatus = CourseStatusCalculator.Calculate(
                enrollment.Id, exams, grades, recoveryStudents, attendance);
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

        var iefi = await bbdd.IEFIs.FirstOrDefaultAsync(item => item.DivisionId == divisionId && item.state);
        if (promotedEnrollmentIds.Count > 0 && iefi == null)
        {
            iefi = new IEFI { DivisionId = divisionId, Date = DateTime.Today, Time = TimeOnly.MinValue };
            bbdd.IEFIs.Add(iefi);
            await bbdd.SaveChangesAsync();
        }

        if (iefi != null)
        {
            // El nuevo cierre abre una instancia de edición de IEFI; solo el guardado del docente vuelve a bloquearla.
            iefi.IsFinalized = false;
            var currentIEFIGrades = await bbdd.IEFIGrades
                .Where(grade => grade.IEFIId == iefi.Id)
                .ToListAsync();
            var promotedIds = promotedEnrollmentIds.ToHashSet();

            // Si el estudiante dejó de cumplir la condición de promoción, se quita su inscripción pendiente.
            // Los resultados ya cargados se conservan como historial.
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
