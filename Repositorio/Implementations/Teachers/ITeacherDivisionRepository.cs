using DTO.DTOs.DTO_Response;
using DTO.DTOs.TeachersDTO;

namespace Repositorio.Repository;

public interface ITeacherDivisionRepository
{
    Task<ResponseDTO<List<TeacherDivisionReadDTO>>> GetAllTeachersByDivisionId(long divisionId);
    Task<ResponseDTO<TeacherDivisionDetailReadDTO>> GetTeacherDivision(long teacherDivisionId);
    public Task<ResponseDTO<TeacherDivisionObservationReadDTO>> GetObservationByTeacherDivisionId(long id);
    Task<ResponseDTO<string>> AsignTeacherIntoDivision(TeacherDivisionPostDTO teacherDivisionPostDTO);
    Task<ResponseDTO<string>> UpdateAsignationInDivision(TeacherDivisionPostDTO teacherDivisionPutDTO);
    public Task<ResponseDTO<string>> EditObservation(TeacherDivisionObservationPostDTO observationDTO);
}
