using BD.Entities;
using DTO.DTOs.CareerDTO;
using DTO.DTOs.DTO_Response;
using System;
using System.Collections.Generic;
using System.Text;

namespace Repositorio.Implementations.Careers
{
    public interface ISubjectRepository
    {
        Task<ResponseDTO<List<SubjectTableReadDTO>>> GetAll();
        Task<ResponseDTO<List<SubjectTableReadDTO>>> GetByCurriculum(long curriculumId);
        Task<ResponseDTO<SubjectReadDTO>> GetById(long id);
        Task<ResponseDTO<string>> Put(long id, SubjectPostDTO subject);
        Task<ResponseDTO<string>> Post(SubjectPostDTO subject);
        Task<ResponseDTO<List<SubjectCorrelativesDTO>>> GetPossibleCorrelatives(long curriculumId, long subjectId);
        Task<ResponseDTO<List<SubjectTableReadDTO>>> GetBySchoolYear(long schoolYearId);
    }
}
