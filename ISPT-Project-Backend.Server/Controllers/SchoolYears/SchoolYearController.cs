using BD.Entities;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.SchoolYearDTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositorio.Implementations.SchoolYears;

namespace ISPT_Project_Backend.Server.Controllers
{
    [ApiController]
    [Route("api-v1/schoolyears")]
    public class SchoolYearController : ControllerBase
    {
        private readonly ISchoolYearRepository schoolYearRepository;

        public SchoolYearController(ISchoolYearRepository schoolYearRepository)
        {
            this.schoolYearRepository = schoolYearRepository;
        }

        [HttpGet]
        [Authorize(Roles = "Directivo, Preceptor")]
        public async Task<ActionResult<ResponseDTO<List<SchoolYearReadDTO>>>> GetFull()
        {
            var response = await schoolYearRepository.GetFull();
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpGet("raw")]
        [Authorize(Roles = "Directivo, Preceptor")]
        public async Task<ActionResult<ResponseDTO<List<SchoolYearFormReadDTO>>>> GetRaw()
        {
            var response = await schoolYearRepository.GetRaw();
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpGet("{id:long}")]
        [Authorize(Roles = "Directivo, Preceptor")]
        public async Task<ActionResult<ResponseDTO<SchoolYearFormReadDTO>>> GetById(long id)
        {
            var response = await schoolYearRepository.GetById(id);

            return StatusCode((int)response.StatusCode, response);
        }

        [HttpPost]
        [Authorize(Roles = "Directivo")]
        public async Task<ActionResult<ResponseDTO<SchoolYearPostDTO>>> Post(SchoolYearPostDTO schoolYear)
        {
            var response = await schoolYearRepository.Post(schoolYear);

            return StatusCode((int)response.StatusCode, response);
        }

        [HttpPut("{id:long}/registration-dates")]
        [Authorize(Roles = "Directivo")]
        public async Task<ActionResult<ResponseDTO<string>>> UpdateRegistrationDates(long id, [FromBody] UpdateSchoolYearRegistrationDatesDTO dates)
        {
            var response = await schoolYearRepository.UpdateRegistrationDates(id, dates);
            return StatusCode((int)response.StatusCode, response);
        }

    }
}
