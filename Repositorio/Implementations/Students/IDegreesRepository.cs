using DTO.DTOs.DTO_Response;
using DTO.DTOs.StudentsDTO;

namespace Repositorio.Implementations.Students;

public interface IDegreesRepository
{
    public Task<ResponseDTO<List<DegreeReadDTO>>> GetDegreesByPersonId(long id);
    public Task<ResponseDTO<string>> createDegree(DegreePostDTO degreeDTO);
    public Task<ResponseDTO<string>> deleteDegree(long id);
}
