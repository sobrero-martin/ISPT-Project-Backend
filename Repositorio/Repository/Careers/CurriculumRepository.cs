using BD;
using BD.Entities;
using DTO.DTOs.CareerDTO;
using DTO.DTOs.DTO_Response;
using Microsoft.EntityFrameworkCore;
using Repositorio.Implementations.Careers;
using System;
using System.Collections.Generic;
using System.Text;

namespace Repositorio.Repository.Careers
{
    public class CurriculumRepository : ICurriculumRepository
    {
        private readonly AppDbContext bbdd;

        public CurriculumRepository(AppDbContext bbdd)
        {
            this.bbdd = bbdd;
        }

        public async Task<ResponseDTO<List<CurriculumReadDTO>>> GetByCareer(long careerId)
        {
            try
            {
                var career = await bbdd.Set<Career>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == careerId);

                if (career == null) throw new Exception("NotFound");

                var curriculum = await bbdd.Set<Curriculum>()
                    .AsNoTracking()
                    .Where(c => c.CareerId == careerId)
                    .Select(c => new CurriculumReadDTO
                    {
                        Id = c.Id,
                        Resolution = c.Resolution,
                        Duration = c.Duration,
                        VigencyDate = c.VigencyDate,
                        EndDate = c.EndDate ?? DateTime.MinValue
                    })
                    .ToListAsync();

                return new ResponseDTO<List<CurriculumReadDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.OK,
                    Object = curriculum,
                    Message = "Planes de estudio obtenidos exitosamente",
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "NotFound")
                    return new ResponseDTO<List<CurriculumReadDTO>>
                    {
                        StatusCode = System.Net.HttpStatusCode.NotFound,
                        Message = "Carrera no encontrada.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener los planes de estudio para la carrera con ID {careerId}: {ex.Message}");
                return new ResponseDTO<List<CurriculumReadDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = $"Ocurrió un error al obtener los planes de estudio"
                };


            }
        }

        public async Task<ResponseDTO<CurriculumReadDTO>> GetById(long id)
        {
            try
            {
                var curriculum = await bbdd.Set<Curriculum>()
                    .AsNoTracking()
                    .Where(c => c.Id == id)
                    .Select(c => new CurriculumReadDTO
                    {
                        Id = c.Id,
                        Resolution = c.Resolution,
                        Duration = c.Duration,
                        VigencyDate = c.VigencyDate,
                        EndDate = c.EndDate ?? DateTime.MinValue
                    })
                    .FirstOrDefaultAsync();

                if (curriculum == null) throw new Exception("NotFound");

                return new ResponseDTO<CurriculumReadDTO>
                {
                    StatusCode = System.Net.HttpStatusCode.OK,
                    Message = "Plan de estudio obtenido exitosamente",
                    Object = curriculum
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "NotFound")
                    return new ResponseDTO<CurriculumReadDTO>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "Plan de estudio no encontrado",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener el plan de estudio: {ex.Message}");
                return new ResponseDTO<CurriculumReadDTO>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al obtener el plan de estudio"
                };
            }

        }

        public async Task<ResponseDTO<string>> Post(CurriculumPostDTO curriculumPostDTO)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var curriculumEntity = new Curriculum
                {
                    Resolution = curriculumPostDTO.Resolution,
                    Duration = curriculumPostDTO.Duration,
                    VigencyDate = curriculumPostDTO.VigencyDate,
                    EndDate = curriculumPostDTO.EndDate,
                    CareerId = curriculumPostDTO.CareerId
                };
                await bbdd.Set<Curriculum>().AddAsync(curriculumEntity);
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.Created,
                    Object = $"Plan de estudio {curriculumEntity.Resolution} creado exitosamente",
                    Message = "Operación exitosa."
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                Console.WriteLine($"Error al crear el plan de estudio: {ex.Message}");

                if (ex.InnerException != null && ex.InnerException.Message.Contains("Duplicate entry"))
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.Conflict,
                        Object = null,
                        Message = "La resolución ya está registrada para esta carrera."
                    };
                }

                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al crear el plan de estudio"
                };
            }

        }

        public async Task<ResponseDTO<string>> Put(long id, CurriculumPostDTO curriculumPostDTO)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                if (id != curriculumPostDTO.Id)
                {
                    throw new Exception("idMismatch");
                }

                var existingCurriculum = await bbdd.Set<Curriculum>().FirstOrDefaultAsync(c => c.Id == id);

                if (existingCurriculum == null)
                {
                    throw new Exception("curriculumNotFound");
                }

                if (bbdd.Curriculums.Any(x => x.Id != curriculumPostDTO.Id &&
                                                 x.Resolution == curriculumPostDTO.Resolution && x.CareerId == curriculumPostDTO.CareerId))
                    throw new Exception("Duplicate entry");

                existingCurriculum.Resolution = curriculumPostDTO.Resolution;
                existingCurriculum.Duration = curriculumPostDTO.Duration;
                existingCurriculum.VigencyDate = curriculumPostDTO.VigencyDate;
                if (curriculumPostDTO.EndDate != null) existingCurriculum.EndDate = (DateTime)curriculumPostDTO.EndDate;

                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.OK,
                    Object = $"Plan de estudio {existingCurriculum.Resolution} actualizado exitosamente",
                    Message = "Operación exitosa."
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                Console.WriteLine($"Error al actualizar el plan de estudio: {ex.Message}");

                if (ex.Message.Contains("Duplicate entry"))
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.Conflict,
                        Object = null,
                        Message = "La resolución ya está registrada para esta carrera."
                    };
                }

                if (ex.Message == "idMismatch")
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Object = null,
                        Message = "El ID del plan de estudio no coincide con el ID proporcionado"
                    };
                }

                if (ex.Message == "curriculumNotFound")
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.NotFound,
                        Object = null,
                        Message = "Plan de estudio no encontrado"
                    };
                }

                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al actualizar el plan de estudio"
                };
            }


        }
    }

}
