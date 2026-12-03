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
    public class SubjectRepository : ISubjectRepository
    {
        private readonly AppDbContext bbdd;

        public SubjectRepository(AppDbContext bbdd)
        {
            this.bbdd = bbdd;
        }
        public async Task<ResponseDTO<List<SubjectTableReadDTO>>> GetAll()
        {
            try
            {
                var subjects = await bbdd.Set<Subject>()
                    .AsNoTracking()
                    .Select(s => new SubjectTableReadDTO()
                    {
                        Id = s.Id,
                        Code = s.Code,
                        Name = s.Name,
                        Year = s.Year,
                        Format = s.Format,
                    })
                    .ToListAsync();
                return new ResponseDTO<List<SubjectTableReadDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.OK,
                    Object = subjects,
                    Message = "Espacios curriculares obtenidos exitosamente."
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener espacios curriculares: {ex.Message}");
                return new ResponseDTO<List<SubjectTableReadDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al obtener los espacios curriculares."
                };
            }
        }

        public async Task<ResponseDTO<List<SubjectTableReadDTO>>> GetByCurriculum(long curriculumId)
        {
            try
            {
                var curriculum = await bbdd.Set<Curriculum>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == curriculumId);

                if (curriculum == null) throw new Exception("NotFound");         

                var subjects = await bbdd.Set<Subject>()
                    .AsNoTracking()
                    .Where(s => s.CurriculumId == curriculumId)
                    .Select(s => new SubjectTableReadDTO()
                    {
                        Id = s.Id,
                        Code = s.Code,
                        Name = s.Name,
                        Year = s.Year,
                        Format = s.Format,
                    })
                    .ToListAsync();

                return new ResponseDTO<List<SubjectTableReadDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.OK,
                    Object = subjects,
                    Message = "Espacios curriculares obtenidos exitosamente."
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "NotFound")
                    return new ResponseDTO<List<SubjectTableReadDTO>>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "Plan de estudio no encontrado.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener espacio curricular por plan de estudio: {ex.Message}");

                return new ResponseDTO<List<SubjectTableReadDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al obtener los espacios curriculares."
                };
            }
        }

        public async Task<ResponseDTO<SubjectReadDTO>> GetById(long id)
        {
            try
            {
                var subject = await bbdd.Set<Subject>()
                    .AsNoTracking()
                    .Where(s => s.Id == id)
                    .Select(s => new SubjectReadDTO
                    {
                        Id = s.Id,
                        Code = s.Code,
                        Name = s.Name,
                        Year = s.Year,
                        Format = s.Format,
                        Type = s.Type,
                        ContactHour = s.ContactHour
                    })
                    .FirstOrDefaultAsync(x => x.Id == id);

                if (subject == null)
                {
                    throw new Exception("NotFound");
                }

                return new ResponseDTO<SubjectReadDTO>
                {
                    StatusCode = System.Net.HttpStatusCode.OK,
                    Object = subject,
                    Message = "Espacio curricular obtenido exitosamente."
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "NotFound")
                    return new ResponseDTO<SubjectReadDTO>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "Espacio curricular no encontrado.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener materia por ID: {ex.Message}");

                return new ResponseDTO<SubjectReadDTO>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al obtener el espacio curricular."
                };
            }
        }

        public async Task<ResponseDTO<string>> Post(SubjectPostDTO subject)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var newSubject = new Subject
                {
                    CurriculumId = subject.CurriculumId,
                    Code = subject.Code,
                    Name = subject.Name,
                    Year = subject.Year,
                    Format = subject.Format,
                    Type = subject.Type,
                    ContactHour = subject.ContactHour
                };

                await bbdd.Set<Subject>().AddAsync(newSubject);
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.Created,
                    Object = $"Espacio curricular: {newSubject.Name} creado exitosamente.",
                    Message = "Operación exitosa."
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                Console.WriteLine(ex.StackTrace);
                Console.WriteLine($"Error al crear espacio curricular: {ex.Message}");

                if (ex.Message.Contains("Duplicate entry"))
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.Conflict,
                        Object = null,
                        Message = "El código del espacio curricular ya está registrado."
                    };
                }

                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al crear el espacio curricular."
                };
            }

        }

        public async Task<ResponseDTO<string>> Put(long id, SubjectPostDTO subject)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                if (id != subject.Id)
                {
                    throw new Exception("idMismatch");
                }

                var existingSubject = await bbdd.Set<Subject>().FirstOrDefaultAsync(x => x.Id == id);

                if (existingSubject == null)
                {
                    throw new Exception("subjectNotFound");
                }

                if (bbdd.Subjects.Any(x => x.Id != subject.Id && x.Code == subject.Code)) throw new Exception("Duplicate entry");

                existingSubject.Code = subject.Code;
                existingSubject.Name = subject.Name;
                existingSubject.Year = subject.Year;
                existingSubject.Format = subject.Format;
                existingSubject.Type = subject.Type;
                existingSubject.ContactHour = subject.ContactHour;

                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.OK,
                    Object = $"Espacio curricular: {existingSubject.Name} actualizado exitosamente.",
                    Message = "Operación exitosa."
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                Console.WriteLine($"Error al actualizar materia: {ex.Message}");

                if (ex.Message.Contains("Duplicate entry"))
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.Conflict,
                        Object = null,
                        Message = "El código del espacio curricular ya está registrado."
                    };
                }

                if (ex.Message == "idMismatch")
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Object = null,
                        Message = "El ID del espacio curricular no coincide con el ID proporcionado."
                    };
                }

                if (ex.Message == "subjectNotFound")
                {
                    return new ResponseDTO<string>
                    {
                        StatusCode = System.Net.HttpStatusCode.NotFound,
                        Object = null,
                        Message = "Espacio curricular no encontrado."
                    };
                }

                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al actualizar el espacio curricular."
                };
            }

        }

        public async Task<ResponseDTO<List<SubjectCorrelativesDTO>>> GetPossibleCorrelatives(long curriculumId,
            long subjectId)
        {
            try
            {
                var subjectYear = await bbdd.Set<Subject>()
                    .AsNoTracking()
                    .Where(s => s.Id == subjectId)
                    .Select(s => s.Year)
                    .FirstOrDefaultAsync();

                var correlatives = await bbdd.Set<Correlative>()
                    .AsNoTracking()
                    .Where(c => c.SubjectId == subjectId)
                    .Select(c => c.SubjectCorrelativeId)
                    .ToListAsync();

                var correlativesDict = await bbdd.Set<Correlative>()
                    .AsNoTracking()
                    .Where(c => c.SubjectId == subjectId)
                    .ToDictionaryAsync(c => c.SubjectCorrelativeId, c => c.IsMandatory);

                var curriculum = await bbdd.Set<Curriculum>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == curriculumId);

                if (curriculum == null)
                {
                    throw new Exception("NotFound");
                }

                var subjects = await bbdd.Set<Subject>()
                    .AsNoTracking()
                    .Where(s => s.CurriculumId == curriculumId && s.Year < subjectYear)
                    .Select(s => new //SubjectCorrelativesDTO
                    {
                        s.Id,
                        s.Code,
                        s.Name,
                        s.Format
                        /*
                        Id = s.Id,
                        Code = s.Code,
                        Name = s.Name,
                        Format = s.Format,
                        IsCorrelative = correlatives.Contains(s.Id)*/
                    })
                    .ToListAsync();

                var result = subjects.Select(s =>
                {
                    bool isCorrelative = correlativesDict.TryGetValue(s.Id, out bool isMandatory);
                    return new SubjectCorrelativesDTO
                    {
                        Id = s.Id,
                        Code = s.Code,
                        Name = s.Name,
                        Format = s.Format,
                        IsCorrelative = isCorrelative,
                        IsMandatory = isMandatory
                    };
                }).ToList();

                return new ResponseDTO<List<SubjectCorrelativesDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.OK,
                    Object = result,
                    Message = "Espacios curriculares obtenidos exitosamente."
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "NotFound")
                    return new ResponseDTO<List<SubjectCorrelativesDTO>>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "Plan de estudio no encontrado.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener posibles correlativas: {ex.Message}");

                return new ResponseDTO<List<SubjectCorrelativesDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al obtener las posibles correlativas."
                };
            }
        }

        public async Task<ResponseDTO<List<SubjectTableReadDTO>>> GetBySchoolYear(long schoolYearId)
        {
            try
            {
                var schoolYear = await bbdd.Set<SchoolYear>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == schoolYearId);

                if (schoolYear == null)
                {
                    throw new Exception("NotFound");
                }

                var activeYearNumbers = await bbdd.Set<SchoolYear>()
                    .AsNoTracking()
                    .Where(s => s.CurriculumId == schoolYear.CurriculumId &&
                                 s.SchoolYearNumber == schoolYear.SchoolYearNumber)
                    .Select(s => s.YearNumber)
                    .ToListAsync();

                var subjects = await bbdd.Set<Subject>()
                    .AsNoTracking()
                    .Where(s => s.CurriculumId == schoolYear.CurriculumId &&
                                 activeYearNumbers.Contains(s.Year))
                    .Select(s => new SubjectTableReadDTO
                    {
                        Id = s.Id,
                        Code = s.Code,
                        Name = s.Name,
                        Year = s.Year,
                        Format = s.Format,
                        DivisionCount = bbdd.Set<Division>()
                            .Count(d => d.DivisionTemplate!.SubjectId == s.Id &&
                                        d.SchoolYear!.CurriculumId == schoolYear.CurriculumId &&
                                        d.SchoolYear.SchoolYearNumber == schoolYear.SchoolYearNumber &&
                                        d.SchoolYear.YearNumber == s.Year)
                    })
                    .ToListAsync();

                return new ResponseDTO<List<SubjectTableReadDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.OK,
                    Object = subjects,
                    Message = "Espacios curriculares obtenidos exitosamente."
                };
            }
            catch (Exception ex)
            {

                if (ex.Message == "NotFound")
                    return new ResponseDTO<List<SubjectTableReadDTO>>
                    {
                        StatusCode = System.Net.HttpStatusCode.BadRequest,
                        Message = "Ciclo lectivo no encontrado.",
                        Object = null
                    };

                Console.WriteLine($"Error al obtener espacio curricular por año escolar: {ex.Message}");

                return new ResponseDTO<List<SubjectTableReadDTO>>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = null,
                    Message = "Ocurrió un error al obtener los espacios curriculares."
                };
            }
        }
    }
}
