using DTO.DTOs.DTO_Response;
using DTO.DTOs.ExamDTO;

namespace Repositorio.Implementations.Exams
{
    public interface IIEFIRepository
    {
        Task<ResponseDTO<List<IEFIReadDTO>>> GetFull();
        Task<ResponseDTO<IEFIReadDTO>> GetIEFIById(long id);
        Task<ResponseDTO<string>> Post(IEFIPostDTO iefi);
        Task<ResponseDTO<string>> Edit(IEFIPostDTO iefi);
        Task<ResponseDTO<string>> Delete(long id);
        Task<ResponseDTO<List<IEFIDivisionStudentDTO>>> GetStudents(long divisionId, long? studentPersonId = null, long? teacherId = null);
        Task<ResponseDTO<string>> SaveGrades(long divisionId, IEFIRegistrationDTO registration, long teacherId);
        Task<ResponseDTO<string>> UpdateRegistrationData(long divisionId, IEFIRegistrationDTO registration, long teacherId);
    }
}
