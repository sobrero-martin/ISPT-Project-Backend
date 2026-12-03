using BD;
using BD.Entities;
using DTO.DTOs.CareerDTO;
using DTO.DTOs.DTO_Response;
using Microsoft.EntityFrameworkCore;
using Repositorio.Implementations.Careers;
using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace Repositorio.Repository
{
    public class CareerRepository : ICareerRepository
    {
        private readonly AppDbContext bbdd;

        public CareerRepository(AppDbContext bbdd)
        {
            this.bbdd = bbdd;
        }

        public async Task<ResponseDTO<List<CareerReadDTO>>> GetFull()
        {
            try
            {
                var careers = await bbdd.Set<Career>()
                    .AsNoTracking()
                    .Select(c => new CareerReadDTO
                    {
                        Id = c.Id,
                        Name = c.Name,
                        Title = c.Title
                    })
                    .ToListAsync();

                return new ResponseDTO<List<CareerReadDTO>>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Listado de carreras obtenido exitosamente.",
                    Object = careers
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener el listado de carreras: {ex.Message}");

                return new ResponseDTO<List<CareerReadDTO>>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al obtener el listado de carreras.",
                    Object = null
                };
            }

        }

        public async Task<ResponseDTO<CareerReadDTO>> GetById(long id)
        {
            try
            {
                var career = await bbdd.Set<Career>()
                    .AsNoTracking()
                    .Where(c => c.Id == id)
                    .Select(c => new CareerReadDTO
                    {
                        Id = c.Id,
                        Name = c.Name,
                        Title = c.Title
                    })
                    .FirstOrDefaultAsync();

                if (career == null)
                {
                    throw new Exception("CareerNotFound");
                }

                return new ResponseDTO<CareerReadDTO>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Carrera obtenida exitosamente.",
                    Object = career
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener la carrera: {ex.Message}");

                if (ex.Message == "CareerNotFound")
                {
                    return new ResponseDTO<CareerReadDTO>
                    {
                        StatusCode = HttpStatusCode.NotFound,
                        Message = "Carrera no encontrada.",
                        Object = null
                    };
                }

                return new ResponseDTO<CareerReadDTO>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al obtener la carrera.",
                    Object = null
                };
            }

        }

        public async Task<ResponseDTO<string>> Post(CareerPostDTO careerPostDTO)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var careerEntity = new Career
                {
                    Id = careerPostDTO.Id,
                    Name = careerPostDTO.Name,
                    Title = careerPostDTO.Title
                };

                await bbdd.Set<Career>().AddAsync(careerEntity);
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.Created,
                    Message = "Operación exitosa.",
                    Object = $"¡Carrera:{careerPostDTO.Name} creada con éxito!"
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                Console.WriteLine($"Error al crear la carrera: {ex.Message}");

                if (IsDuplicateCareerName(ex))
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.Conflict,
                        Message = "El nombre de la carrera ya está registrado.",
                        Object = null
                    };
                }

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al crear la carrera.",
                    Object = null
                };
            }

        }

        public async Task<ResponseDTO<string>> Put(long id, CareerPostDTO careerPostDTO)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                if (id != careerPostDTO.Id)
                {
                    throw new Exception("IdMismatch");
                }

                var existingCareer = await bbdd.Set<Career>().FirstOrDefaultAsync(c => c.Id == id);

                if (existingCareer == null)
                {
                    throw new Exception("careerNotFound");
                }

                existingCareer.Name = careerPostDTO.Name;
                existingCareer.Title = careerPostDTO.Title;
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Operación exitosa.",
                    Object = $"Carrera:{careerPostDTO.Name} actualizada con éxito"
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                Console.WriteLine($"Error al actualizar la carrera: {ex.Message}");

                if (ex.Message == "IdMismatch")
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "El ID proporcionado no coincide con el ID de la carrera",
                        Object = $"ID proporcionado: {careerPostDTO.Id}, ID de la carrera: {id}."
                    };
                }

                if (ex.Message == "careerNotFound")
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.NotFound,
                        Message = "Carrera no encontrada.",
                        Object = null
                    };
                }

                if (IsDuplicateCareerName(ex))
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.Conflict,
                        Message = "El nombre de la carrera ya está registrado.",
                        Object = null
                    };
                }

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Ocurrió un error al actualizar la carrera.",
                    Object = null
                };
            }
        }

        private static bool IsDuplicateCareerName(Exception exception)
        {
            var details = exception.ToString();
            return details.Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase)
                || details.Contains("IX_Careers_Name", StringComparison.OrdinalIgnoreCase)
                || details.Contains("IX_Career_Name", StringComparison.OrdinalIgnoreCase);
        }
    }
}
