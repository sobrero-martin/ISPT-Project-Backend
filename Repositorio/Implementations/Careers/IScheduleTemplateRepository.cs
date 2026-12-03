using DTO.DTOs.CareerDTO;
using DTO.DTOs.DTO_Response;
using System;
using System.Collections.Generic;
using System.Text;

namespace Repositorio.Implementations.Careers
{
    public interface IScheduleTemplateRepository
    {
        Task<ResponseDTO<List<ScheduleTemplateReadDTO>>> GetByDivisionTemplateId(long divisionTemplateId);
        Task<ResponseDTO<string>> Post(long divisionTemplateId, ScheduleTemplatePostDTO scheduleTemplateDTO);
        Task<ResponseDTO<ScheduleTemplateReadDTO>> GetById(long scheduleTemplateId);
        Task<ResponseDTO<string>> Update(long scheduleTemplateId, ScheduleTemplatePostDTO scheduleTemplateDTO);
    }
}
