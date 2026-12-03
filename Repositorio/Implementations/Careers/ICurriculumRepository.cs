using BD.Entities;
using DTO.DTOs.CareerDTO;
using DTO.DTOs.DTO_Response;
using System;
using System.Collections.Generic;
using System.Text;

namespace Repositorio.Implementations.Careers
{
    public interface ICurriculumRepository
    {
        Task<ResponseDTO<List<CurriculumReadDTO>>> GetByCareer(long careerId);
        Task<ResponseDTO<CurriculumReadDTO>> GetById(long id);
        Task<ResponseDTO<string>> Put(long id, CurriculumPostDTO curriculumPostDTO);
        Task<ResponseDTO<string>> Post(CurriculumPostDTO curriculumPostDTO);
    }
}
