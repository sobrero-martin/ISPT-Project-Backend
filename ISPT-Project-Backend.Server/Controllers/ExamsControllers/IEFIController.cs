using DTO.DTOs.DTO_Response;
using DTO.DTOs.ExamDTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositorio.Implementations.Exams;

namespace ISPT_Project_Backend.Server.Controllers
{
    [ApiController]
    [Route("api-v1/iefis")]
    public class IEFIController : ControllerBase
    {
        private readonly IIEFIRepository iefiRepository;

        public IEFIController(IIEFIRepository iefiRepository)
        {
            this.iefiRepository = iefiRepository;
        }

        [HttpGet]
        [Authorize(Roles = "Directivo,Preceptor,Docente")]
        public async Task<ActionResult<ResponseDTO<List<IEFIReadDTO>>>> GetFull()
        {
            var response = await iefiRepository.GetFull();
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpGet("{id:long}")]
        [Authorize(Roles = "Directivo,Preceptor,Docente")]
        public async Task<ActionResult<ResponseDTO<IEFIReadDTO>>> GetIEFIById(long id)
        {
            var response = await iefiRepository.GetIEFIById(id);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpPost]
        [Authorize(Roles = "Directivo")]
        public async Task<ActionResult<ResponseDTO<string>>> Post(IEFIPostDTO iefi)
        {
            var response = await iefiRepository.Post(iefi);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpPut]
        [Authorize(Roles = "Directivo")]
        public async Task<ActionResult<ResponseDTO<string>>> Put(IEFIPostDTO iefi)
        {
            var response = await iefiRepository.Edit(iefi);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpDelete("{id:long}")]
        [Authorize(Roles = "Directivo")]
        public async Task<ActionResult<ResponseDTO<string>>> Delete(long id)
        {
            var response = await iefiRepository.Delete(id);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpGet("division/{divisionId:long}/students")]
        [Authorize(Roles = "Directivo,Preceptor,Docente,Estudiante")]
        public async Task<ActionResult<ResponseDTO<List<IEFIDivisionStudentDTO>>>> GetStudents(long divisionId)
        {
            if (User.IsInRole("Estudiante"))
            {
                var personId = User.FindFirst("PersonId")?.Value;
                if (!long.TryParse(personId, out var parsed)) return Unauthorized();
                var studentResponse = await iefiRepository.GetStudents(divisionId, parsed);
                studentResponse.Object = (studentResponse.Object as IEnumerable<IEFIDivisionStudentDTO>)?.Where(x => x.Registered).ToList();
                return StatusCode((int)studentResponse.StatusCode, studentResponse);
            }
            if (User.IsInRole("Docente"))
            {
                if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var teacherId)) return Unauthorized();
                var teacherResponse = await iefiRepository.GetStudents(divisionId, teacherId: teacherId);
                return StatusCode((int)teacherResponse.StatusCode, teacherResponse);
            }
            var response = await iefiRepository.GetStudents(divisionId);
            response.Object = (response.Object as IEnumerable<IEFIDivisionStudentDTO>)?.Where(x => x.Registered).ToList();
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpPut("division/{divisionId:long}/grades")]
        [Authorize(Roles = "Docente")]
        public async Task<ActionResult<ResponseDTO<string>>> SaveGrades(long divisionId, [FromBody] IEFIRegistrationDTO registration)
        {
            if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var teacherId)) return Unauthorized();
            var response = await iefiRepository.SaveGrades(divisionId, registration, teacherId);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpPut("division/{divisionId:long}/registration-data")]
        [Authorize(Roles = "Docente")]
        public async Task<ActionResult<ResponseDTO<string>>> UpdateRegistrationData(long divisionId, [FromBody] IEFIRegistrationDTO registration)
        {
            if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var teacherId)) return Unauthorized();
            var response = await iefiRepository.UpdateRegistrationData(divisionId, registration, teacherId);
            return StatusCode((int)response.StatusCode, response);
        }
    }
}
