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
    public class CorrelativeRepository : ICorrelativeRepository
    {
        private readonly AppDbContext bbdd;

        public CorrelativeRepository(AppDbContext bbdd)
        {
            this.bbdd = bbdd;
        }

        public async Task<ResponseDTO<bool>> SaveChanges(long subjectId, List<CorrelativeChangeDTO> changes)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                foreach (var change in changes)
                {
                    var correlativa = await bbdd.Set<Correlative>()
                        .FirstOrDefaultAsync(c => c.SubjectId == subjectId && c.SubjectCorrelativeId == change.SubjectCorrelativeId);

                    if (change.IsCorrelative && correlativa == null)
                    {
                        await bbdd.Set<Correlative>().AddAsync(new Correlative
                        {
                            SubjectId = subjectId,
                            SubjectCorrelativeId = change.SubjectCorrelativeId,
                            IsMandatory = change.IsMandatory
                        });
                    }
                    else if (!change.IsCorrelative && correlativa != null)
                    {
                        bbdd.Set<Correlative>().Remove(correlativa);
                    }

                    if (correlativa != null && correlativa.IsMandatory != change.IsMandatory)
                    {
                        correlativa.IsMandatory = change.IsMandatory;
                    }
                }
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<bool>
                {
                    StatusCode = System.Net.HttpStatusCode.OK,
                    Object = true,
                    Message = "Cambios en correlativas guardados exitosamente"
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                Console.WriteLine($"Error al guardar los cambios en correlativas: {ex.Message}");
                return new ResponseDTO<bool>
                {
                    StatusCode = System.Net.HttpStatusCode.InternalServerError,
                    Object = false,
                    Message = "Ocurrió un error al guardar los cambios en correlativas"
                };
            }

        }

    }
}
