using BD;
using BD.Entities;
using DTO.DTOs.CareerDTO;
using DTO.DTOs.DTO_Response;
using DTO.ENUM;
using Microsoft.EntityFrameworkCore;
using Repositorio.Implementations.Careers;
using System;
using System.Collections.Generic;
using System.Text;

namespace Repositorio.Repository.Careers
{
    public class DivisionRepository : IDivisionRepository
    {
        private readonly AppDbContext bbdd;

        public DivisionRepository(AppDbContext bbdd)
        {
            this.bbdd = bbdd;
        }
        public async Task<ResponseDTO<List<DivisionReadDTO>>> GetBySchoolYearSubject(long schoolYearId, long subjectId)
        {
            try
            {
                var baseSchoolYear = await bbdd.Set<SchoolYear>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(sy => sy.Id == schoolYearId);

                if (baseSchoolYear == null) throw new Exception("NotFoundSchoolYear");
  
                var subject = await bbdd.Set<Subject>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == subjectId);

                if (subject == null)
                {
                    throw new Exception("NotFoundSubject");
                }

                var targetSchoolYearId = await bbdd.Set<SchoolYear>()
                    .Where(sy => sy.CurriculumId == baseSchoolYear.CurriculumId &&
                                 sy.SchoolYearNumber == baseSchoolYear.SchoolYearNumber &&
                                 sy.YearNumber == subject.Year)
                    .Select(sy => sy.Id)
                    .FirstOrDefaultAsync();

                var divisionTemplates = await bbdd.Set<DivisionTemplate>()
                    .Where(dt => dt.SubjectId == subjectId)
                    .ToListAsync();
                var today = DateTime.Today;

                var divisions = await bbdd.Set<Division>()
                    .Where(d => d.SchoolYearId == targetSchoolYearId && divisionTemplates.Select(dt => dt.Id).Contains(d.DivisionTemplateId))
                    .Select(d => new DivisionReadDTO
                    {
                        Id = d.Id,
                        Name = d.DivisionTemplate!.Name,
                        TeacherName = bbdd.Set<TeacherDivision>()
                            .Where(td => td.DivisionId == d.DivisionTemplateId &&
                                         td.state &&
                                         td.TeacherStatus == EnumTeacherStatus.Titular &&
                                         td.StartDate <= today &&
                                         (td.EndDate == null || td.EndDate >= today))
                            .OrderByDescending(td => td.StartDate)
                            .Select(td => td.Teacher.Firstname + " " + td.Teacher.Lastname)
                            .FirstOrDefault() ?? "Sin docente titular",
                        StudentCount = bbdd.Set<FileDivision>()
                            .Count(fd => fd.DivisionId == d.Id &&
                                         fd.state &&
                                         fd.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado),
                        IsClosed = d.DivisionState == "Closed",
                    })
                    .ToListAsync();

                return new ResponseDTO<List<DivisionReadDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.OK,
                    Object = divisions,
                    Message = "Divisiones obtenidas correctamente."
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "NotFoundSchoolYear")
                    return new ResponseDTO<List<DivisionReadDTO>>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "Ciclo lectivo no encontrado.",
                        Object = null
                    };
                if (ex.Message == "NotFoundSubject")
                    return new ResponseDTO<List<DivisionReadDTO>>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "Espacio curricular no encontrado.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener las divisiones: {ex.Message}");
                return new ResponseDTO<List<DivisionReadDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al obtener las divisiones."
                };
            }
        }

        public async Task<ResponseDTO<string>> Unlock(long divisionId)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var division = await bbdd.Set<Division>().FirstOrDefaultAsync(d => d.Id == divisionId);
                if (division == null) throw new Exception("NotFound");
                
                if (division.DivisionState != "Closed")
                {
                    throw new Exception("Unlocked");
                }

                division.DivisionState = "Active";
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.OK,
                    Message = "Cursado desbloqueado correctamente.",
                    Object = "El docente ya puede volver a modificar notas y asistencias."
                };

            }
            catch (Exception ex)
            {

                await transaction.RollbackAsync();
                if (ex.Message == "NotFound")
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "No se encontró el cursado.",
                        Object = null
                    };
                if (ex.Message == "Unlocked")
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "El cursado ya está desbloqueado.",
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
