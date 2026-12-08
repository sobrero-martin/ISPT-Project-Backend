using BD;
using BD.Entities;
using DTO.DTOs.CareerDTO;
using DTO.DTOs.DTO_Response;
using DTO.ENUM;
using Microsoft.EntityFrameworkCore;
using Repositorio.Implementations.Careers;
using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace Repositorio.Repository.Careers
{
    public class ScheduleTemplateRepository : IScheduleTemplateRepository
    {
        private readonly AppDbContext bbdd;
        public ScheduleTemplateRepository(AppDbContext bbdd)
        {
            this.bbdd = bbdd;
        }

        public async Task<ResponseDTO<List<ScheduleTemplateReadDTO>>> GetByDivisionTemplateId(long divisionTemplateId)
        {
            try
            {
                var divisionTemplate = await bbdd.Set<DivisionTemplate>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == divisionTemplateId);

                if (divisionTemplate == null)
                {
                    throw new Exception("NotFound");
                }

                var scheduleTemplates = await bbdd.Set<ScheduleTemplate>()
                    .AsNoTracking()
                    .Where(s => s.DivisionTemplateId == divisionTemplateId)
                    .Select(s => new ScheduleTemplateReadDTO
                    {
                        Id = s.Id,
                        StartTime = s.StartTime,
                        EndTime = s.EndTime,
                        Day = s.Day
                    })
                    .ToListAsync();

                return new ResponseDTO<List<ScheduleTemplateReadDTO>>
                {
                    StatusCode = HttpStatusCode.OK,
                    Object = scheduleTemplates,
                    Message = "Plantillas de división obtenidas exitosamente."
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "NotFound")
                    return new ResponseDTO<List<ScheduleTemplateReadDTO>>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Plantilla de división no encontrada.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener divisiones por espacio curricular: {ex.Message}");

                return new ResponseDTO<List<ScheduleTemplateReadDTO>>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al obtener las plantillas de división."
                };
            }
        }

        public async Task<ResponseDTO<ScheduleTemplateReadDTO>> GetById(long id)
        {
            try
            {
                var scheduleTemplate = await bbdd.Set<ScheduleTemplate>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == id);
                if (scheduleTemplate == null)
                {
                    throw new Exception("NotFound");
                }
                var scheduleTemplateDTO = new ScheduleTemplateReadDTO
                {
                    Id = scheduleTemplate.Id,
                    StartTime = scheduleTemplate.StartTime,
                    EndTime = scheduleTemplate.EndTime,
                    Day = scheduleTemplate.Day
                };
                return new ResponseDTO<ScheduleTemplateReadDTO>
                {
                    StatusCode = HttpStatusCode.OK,
                    Object = scheduleTemplateDTO,
                    Message = "Plantilla de horario obtenida exitosamente."
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "NotFound")
                    return new ResponseDTO<ScheduleTemplateReadDTO>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Plantilla de horario no encontrada.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener la plantilla de horario por ID: {ex.Message}");
                return new ResponseDTO<ScheduleTemplateReadDTO>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al obtener la plantilla de horario."
                };
            }
        }

        public async Task<ResponseDTO<string>> Post(long divisionTemplateId, ScheduleTemplatePostDTO scheduleTemplateDTO)
        {
            string? conflictMessage = null;
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                if (scheduleTemplateDTO.EndTime < scheduleTemplateDTO.StartTime)
                {
                    throw new Exception("InvalidScheduleTime");
                }

                conflictMessage = await GetActiveTitularScheduleConflict(
                    divisionTemplateId,
                    scheduleTemplateDTO.Day,
                    scheduleTemplateDTO.StartTime,
                    scheduleTemplateDTO.EndTime);
                conflictMessage ??= await GetSamePlanDivisionScheduleConflict(
                    divisionTemplateId,
                    scheduleTemplateDTO.Day,
                    scheduleTemplateDTO.StartTime,
                    scheduleTemplateDTO.EndTime);
                if (conflictMessage != null)
                {
                    throw new Exception("ScheduleConflict");
                }

                var scheduleTemplateEntity = new ScheduleTemplate
                {
                    Id = scheduleTemplateDTO.Id,
                    StartTime = scheduleTemplateDTO.StartTime,
                    EndTime = scheduleTemplateDTO.EndTime,
                    Day = scheduleTemplateDTO.Day,
                    DivisionTemplateId = divisionTemplateId
                };

                await bbdd.Set<ScheduleTemplate>().AddAsync(scheduleTemplateEntity);
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.Created,
                    Message = "Operación exitosa.",
                    Object = "¡Plantilla de horario creada con éxito!"
                };
            }
            catch (Exception ex)
            {

                await transaction.RollbackAsync();
                if (ex.Message == "InvalidScheduleTime")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "La hora de fin no puede ser anterior a la hora de inicio.",
                        Object = null
                    };
                if (ex.Message == "ScheduleConflict")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.Conflict,
                        Message = conflictMessage ?? "El horario se superpone con el de otro docente titular.",
                        Object = null
                    };

                Console.WriteLine($"Error al crear la plantilla de horario: {ex.Message}");

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al crear la plantilla de horario.",
                    Object = null
                };
            }

        }
        public async Task<ResponseDTO<string>> Update(long scheduleTemplateId, ScheduleTemplatePostDTO scheduleTemplateDTO)
        {
            string? conflictMessage = null;
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var existingScheduleTemplate = await bbdd.Set<ScheduleTemplate>()
                    .FirstOrDefaultAsync(s => s.Id == scheduleTemplateId);

                if (existingScheduleTemplate == null) throw new Exception("NotFound");

                if (scheduleTemplateDTO.EndTime < scheduleTemplateDTO.StartTime)
                {
                    throw new Exception("InvalidScheduleTime");
                }
                

                conflictMessage = await GetActiveTitularScheduleConflict(
                    existingScheduleTemplate.DivisionTemplateId,
                    scheduleTemplateDTO.Day,
                    scheduleTemplateDTO.StartTime,
                    scheduleTemplateDTO.EndTime,
                    scheduleTemplateId);
                conflictMessage ??= await GetSamePlanDivisionScheduleConflict(
                    existingScheduleTemplate.DivisionTemplateId,
                    scheduleTemplateDTO.Day,
                    scheduleTemplateDTO.StartTime,
                    scheduleTemplateDTO.EndTime,
                    scheduleTemplateId);
                if (conflictMessage != null) throw new Exception("ScheduleConflict");
                

                existingScheduleTemplate.StartTime = scheduleTemplateDTO.StartTime;
                existingScheduleTemplate.EndTime = scheduleTemplateDTO.EndTime;
                existingScheduleTemplate.Day = scheduleTemplateDTO.Day ?? string.Empty;
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Operación exitosa.",
                    Object = "¡Plantilla de horario actualizada con éxito!"
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                if (ex.Message == "InvalidScheduleTime")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "La hora de fin no puede ser anterior a la hora de inicio.",
                        Object = null
                    };
                if (ex.Message == "NotFound")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.NotFound,
                        Message = "Plantilla de horario no encontrada.",
                        Object = null
                    };
                if (ex.Message == "ScheduleConflict")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.Conflict,
                        Message = conflictMessage ?? "El horario se superpone con el de otro docente titular.",
                        Object = null
                    };

                Console.WriteLine($"Error al actualizar la plantilla de horario: {ex.Message}");

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al actualizar la plantilla de horario.",
                    Object = null
                };
            }

        }

        private async Task<string?> GetActiveTitularScheduleConflict(
            long divisionTemplateId,
            string? day,
            TimeOnly startTime,
            TimeOnly endTime,
            long? excludedScheduleTemplateId = null)
        {
            var conflict = await bbdd.TeacherDivisions
                .AsNoTracking()
                .Where(targetAssignment => targetAssignment.state
                    && targetAssignment.DivisionId == divisionTemplateId
                    && targetAssignment.TeacherStatus == EnumTeacherStatus.Titular
                    && targetAssignment.EndDate == null)
                .Join(
                    bbdd.TeacherDivisions
                        .AsNoTracking()
                        .Where(assignment => assignment.state
                            && assignment.TeacherStatus == EnumTeacherStatus.Titular
                            && assignment.EndDate == null),
                    targetAssignment => targetAssignment.TeacherId,
                    assignment => assignment.TeacherId,
                    (targetAssignment, assignment) => new { targetAssignment, assignment })
                .Join(
                    bbdd.Set<ScheduleTemplate>()
                        .AsNoTracking()
                        .Where(existingSchedule => existingSchedule.state
                            && existingSchedule.DivisionTemplateId != divisionTemplateId
                            && existingSchedule.Day == day
                            && existingSchedule.StartTime < endTime
                            && existingSchedule.EndTime > startTime
                            && (!excludedScheduleTemplateId.HasValue || existingSchedule.Id != excludedScheduleTemplateId.Value)),
                    assignmentPair => assignmentPair.assignment.DivisionId,
                    existingSchedule => existingSchedule.DivisionTemplateId,
                    (assignmentPair, existingSchedule) => new { assignmentPair.targetAssignment, assignmentPair.assignment, existingSchedule })
                .Where(item => item.assignment.DivisionId != divisionTemplateId
                    && (item.assignment.Division.Subject!.Curriculum!.CareerId
                            != item.targetAssignment.Division.Subject!.Curriculum!.CareerId
                        || item.assignment.Division.Subject.CurriculumId
                            == item.targetAssignment.Division.Subject.CurriculumId))
                .Select(item => new
                {
                    TeacherName = item.assignment.Teacher.Firstname + " " + item.assignment.Teacher.Lastname,
                    SubjectName = item.assignment.Division.Subject!.Name,
                    DivisionName = item.assignment.Division.Name,
                    CareerName = item.assignment.Division.Subject.Curriculum!.Career!.Name
                })
                .FirstOrDefaultAsync();

            if (conflict == null) return null;

            return $"El horario se superpone con el de {conflict.TeacherName} en {conflict.SubjectName} ({conflict.DivisionName}) de la carrera {conflict.CareerName}.";
        }

        private async Task<string?> GetSamePlanDivisionScheduleConflict(
            long divisionTemplateId,
            string? day,
            TimeOnly startTime,
            TimeOnly endTime,
            long? excludedScheduleTemplateId = null)
        {
            var targetDivision = await bbdd.Set<DivisionTemplate>()
                .AsNoTracking()
                .Where(division => division.Id == divisionTemplateId)
                .Select(division => new
                {
                    division.Name,
                    division.Subject!.CurriculumId,
                    SubjectYear = division.Subject.Year
                })
                .FirstOrDefaultAsync();

            if (targetDivision == null) return null;

            var conflict = await bbdd.Set<ScheduleTemplate>()
                .AsNoTracking()
                .Where(schedule => schedule.state
                    && schedule.DivisionTemplateId != divisionTemplateId
                    && schedule.Day == day
                    && schedule.StartTime < endTime
                    && schedule.EndTime > startTime
                    && (!excludedScheduleTemplateId.HasValue || schedule.Id != excludedScheduleTemplateId.Value)
                    && schedule.DivisionTemplate!.Name == targetDivision.Name
                    && schedule.DivisionTemplate.Subject!.CurriculumId == targetDivision.CurriculumId
                    && schedule.DivisionTemplate.Subject.Year == targetDivision.SubjectYear)
                .Select(schedule => new
                {
                    SubjectName = schedule.DivisionTemplate!.Subject!.Name,
                    DivisionName = schedule.DivisionTemplate.Name
                })
                .FirstOrDefaultAsync();

            if (conflict == null) return null;

            return $"El horario se superpone con la división {conflict.DivisionName} de la materia {conflict.SubjectName} del mismo año dentro del plan de estudio.";
        }
    }
}
