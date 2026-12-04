using DTO.DTOs.CoursesDTO;
using DTO.DTOs.CoursesDTO.InscriptionForm;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.SchoolYearDTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Repositorio.Implementations.Students;
using DTO.DTOs.StudentsDTO;
using System.Security.Claims;

namespace ISPT_Project_Backend.Server.Controllers.CoursesControllers
{
    [Route("api-v1/student-courses")]
    [ApiController]
    public class StudentCoursesController : ControllerBase
    {
        private readonly IStudentCoursesRepository studentCourses;

        public StudentCoursesController(IStudentCoursesRepository studentCourses)
        {
            this.studentCourses = studentCourses;
        }

        [HttpGet("student-files/{fileId:long}/courses")]
        [Authorize(Roles = "Directivo,Preceptor")]
        public async Task<ActionResult<ResponseDTO<List<StudentSubjectDTO>>>> GetCoursesByStudentFileId(long fileId)
        {
            var res = await studentCourses.GetCoursesByStudentId(fileId);
            return StatusCode((int)res.StatusCode, res);
        }

        [HttpPut("file-divisions/{fileDivisionId:long}/regularity")]
        [Authorize(Roles = "Directivo")]
        public async Task<ActionResult<ResponseDTO<string>>> ExtendRegularity(long fileDivisionId, ExtendRegularityDTO request)
        {
            var response = await studentCourses.ExtendRegularity(fileDivisionId, request.NewExpirationDate);
            return StatusCode((int)response.StatusCode, response);
        }

        // INSCRIPTIONS
        [HttpGet("get-careers")]
        [Authorize(Roles = "Estudiante")]
        public async Task<ActionResult<ResponseDTO<List<CareerInscriptionDTO>>>> GetCareersForInscription()
        {
            var personId = User.FindFirst("PersonId")?.Value;
            if (!long.TryParse(personId, out var studentId)) return Unauthorized();

            var res = await studentCourses.GetAllAvailableCareerInscription(studentId);
            return StatusCode((int)res.StatusCode, res);
        }

        [HttpGet("{curriculumId:long}/get-subjects/{schoolYear:int}")]
        [Authorize(Roles = "Estudiante")]
        public async Task<ActionResult<ResponseDTO<List<InscriptionFormDTO>>>> GetAllSubjectsFromCareer(long curriculumId, int schoolYear)
        {
            var personId = User.FindFirst("PersonId")?.Value;
            if (!long.TryParse(personId, out var studentId)) return Unauthorized();

            var res = await studentCourses.GetAllSubjectsFromCareer(curriculumId, schoolYear, studentId);
            return StatusCode((int)res.StatusCode, res);
        }

        [HttpPost("get-subjects/schedules")]
        [Authorize(Roles = "Estudiante")]
        public async Task<ActionResult<ResponseDTO<List<ScheduleInscriptionDTO>>>> GetAllDivisionSchedules(List<long> divisionIds)
        {
            var res = await studentCourses.GetAllDivisionSchedules(divisionIds);
            return StatusCode((int)res.StatusCode, res);
        }

        [HttpPost("inscriptions")]
        [Authorize(Roles = "Estudiante")]
        public async Task<ActionResult<ResponseDTO<string>>> SendInscription(StudentInscriptionDTO inscription)
        {
            var personId = User.FindFirst("PersonId")?.Value;
            if (!long.TryParse(personId, out var studentId)) return Unauthorized();
            if (inscription == null) return BadRequest();

            var response = await studentCourses.Inscription(inscription, studentId);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpGet("my-subjects")]
        [Authorize(Roles = "Estudiante")]
        public async Task<ActionResult<ResponseDTO<List<StudentSubjectDTO>>>> GetMySubjects()
        {
            if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var personId)) return Unauthorized();

            var response = await studentCourses.GetStudentSubjects(personId);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpGet("my-subjects/{fileDivisionId:long}/evaluations")]
        [Authorize(Roles = "Estudiante")]
        public async Task<ActionResult<ResponseDTO<List<StudentEvaluationDTO>>>> GetMySubjectEvaluations(long fileDivisionId)
        {
            if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var personId)) return Unauthorized();

            var response = await studentCourses.GetStudentEvaluations(personId, fileDivisionId);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpGet("my-subjects/{fileDivisionId:long}/attendance")]
        [Authorize(Roles = "Estudiante")]
        public async Task<ActionResult<ResponseDTO<List<StudentAttendanceDTO>>>> GetMySubjectAttendance(long fileDivisionId)
        {
            if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var personId)) return Unauthorized();

            var response = await studentCourses.GetStudentAttendance(personId, fileDivisionId);
            return StatusCode((int)response.StatusCode, response);
        }
    }
}