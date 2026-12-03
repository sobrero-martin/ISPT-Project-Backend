using BD.Entities;
using DTO.DTOs.CareerDTO;
using DTO.DTOs.DTO_Response;
using System;
using System.Collections.Generic;
using System.Text;

namespace Repositorio.Implementations.Careers
{
    public interface ICareerRepository
    {
        Task<ResponseDTO<List<CareerReadDTO>>> GetFull();
        Task<ResponseDTO<CareerReadDTO>> GetById(long id);
        Task<ResponseDTO<string>> Put(long id, CareerPostDTO careerPostDTO);
        Task<ResponseDTO<string>> Post(CareerPostDTO careerPostDTO);
    }
}
