using BD.Entities;
using DTO.DTOs.CareerDTO;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.SchoolYearDTO;
using System;
using System.Collections.Generic;
using System.Text;

namespace Repositorio.Implementations.SchoolYears
{
    public interface ISchoolYearRepository
    {
        Task<ResponseDTO<List<SchoolYearReadDTO>>> GetFull();
        Task<ResponseDTO<List<SchoolYearFormReadDTO>>> GetRaw();
        Task<ResponseDTO<SchoolYearFormReadDTO>> GetById(long id);
        Task<ResponseDTO<SchoolYearPostDTO>> Post(SchoolYearPostDTO schoolYear);
        Task<ResponseDTO<string>> UpdateRegistrationDates(long id, UpdateSchoolYearRegistrationDatesDTO dates);
    }
}
