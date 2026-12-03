using DTO.DTOs.DTO_Response;
using DTO.DTOs.ExamDTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositorio.Implementations.Careers;
using Repositorio.Implementations.Exams;

namespace ISPT_Project_Backend.Server.Controllers
{
    [ApiController]
    [Route("api-v1/final-exams")]
    public class FinalExamController : ControllerBase
    {
        private readonly IFinalExamRepository finalExamRepository;

        public FinalExamController(IFinalExamRepository finalExamRepository)
        {
            this.finalExamRepository = finalExamRepository;
        }

        [HttpGet]
        [Authorize(Roles = "Directivo,Preceptor,Docente,Estudiante")]
        public async Task<ActionResult<ResponseDTO<List<FinalExamReadDTO>>>> GetFull()
        {
            long? teacherPersonId = null;
            if (User.IsInRole("Docente"))
            {
                if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var personId)) return Unauthorized();
                teacherPersonId = personId;
            }

            var response = await finalExamRepository.GetFull(teacherPersonId);
            return StatusCode((int)response.StatusCode, response);
        }
        
        [HttpGet("{id:long}")]
        [Authorize(Roles = "Directivo,Preceptor,Docente")]
        public async Task<ActionResult<ResponseDTO<FinalExamDetailReadDTO>>> GetFinalExamById(long id)
        {
            long? teacherPersonId = null;
            if (User.IsInRole("Docente"))
            {
                if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var personId)) return Unauthorized();
                teacherPersonId = personId;
            }

            var response = await finalExamRepository.GetFinalExamById(id, teacherPersonId);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpGet("student/file-division/{fileDivisionId:long}")]
        [Authorize(Roles = "Estudiante")]
        public async Task<ActionResult<ResponseDTO<List<StudentFinalExamOptionDTO>>>> GetStudentOptions(long fileDivisionId)
        {
            if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var studentPersonId)) return Unauthorized();
            var response = await finalExamRepository.GetStudentOptions(fileDivisionId, studentPersonId);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpGet("{id:long}/students")]
        [Authorize(Roles = "Directivo,Preceptor,Docente")]
        public async Task<ActionResult<ResponseDTO<List<FinalExamStudentGradeDTO>>>> GetRegisteredStudents(long id)
        {
            long? teacherPersonId = null;
            if (User.IsInRole("Docente"))
            {
                if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var personId)) return Unauthorized();
                teacherPersonId = personId;
            }

            var response = await finalExamRepository.GetRegisteredStudents(id, teacherPersonId);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpPut("{id:long}/students/{fileDivisionId:long}/grade")]
        [Authorize(Roles = "Docente")]
        public async Task<ActionResult<ResponseDTO<string>>> SaveStudentGrade(long id, long fileDivisionId, [FromBody] IEFIGradeDTO dto)
        {
            if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var teacherPersonId)) return Unauthorized();
            var response = await finalExamRepository.SaveStudentGrade(id, fileDivisionId, dto.Grade, teacherPersonId);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpPost("{id:long}/registrations/file-division/{fileDivisionId:long}")]
        [Authorize(Roles = "Estudiante")]
        public async Task<ActionResult<ResponseDTO<string>>> RegisterStudent(long id, long fileDivisionId)
        {
            if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var studentPersonId)) return Unauthorized();
            var response = await finalExamRepository.RegisterStudent(id, fileDivisionId, studentPersonId);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpDelete("{id:long}/registrations/file-division/{fileDivisionId:long}")]
        [Authorize(Roles = "Estudiante")]
        public async Task<ActionResult<ResponseDTO<string>>> CancelStudentRegistration(long id, long fileDivisionId)
        {
            if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var studentPersonId)) return Unauthorized();
            var response = await finalExamRepository.CancelStudentRegistration(id, fileDivisionId, studentPersonId);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpPost]
        [Authorize(Roles = "Directivo")]
        public async Task<ActionResult<ResponseDTO<string>>> Post(FinalExamPostDTO exam)
        {
            var response = await finalExamRepository.Post(exam);
            return StatusCode((int)response.StatusCode, response);
        }
        
        [HttpPut]
        [Authorize(Roles = "Directivo")]
        public async Task<ActionResult<ResponseDTO<string>>> Put(FinalExamPostDTO exam)
        {
            var response = await finalExamRepository.Edit(exam);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpDelete("{id:long}")]
        [Authorize(Roles = "Directivo")]
        public async Task<ActionResult<ResponseDTO<string>>> Delete(long id)
        {
            var response = await finalExamRepository.Delete(id);
            return StatusCode((int)response.StatusCode, response);
        }
    }
}
