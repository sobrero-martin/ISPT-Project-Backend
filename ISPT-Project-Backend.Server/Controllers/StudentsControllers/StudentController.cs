using BD.Entities;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.PersonDTO;
using DTO.DTOs.StudentsDTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositorio.Repository;
using System.Net;
using Repositorio.Implementations.Students;

namespace ISPT_Project_Backend.Server.Controllers;

[ApiController]
[Route("api-v1/students")]
public class StudentController : ControllerBase
{
    private readonly IStudentRepository studentRepository;

    public StudentController(IStudentRepository studentRepository)
    {
        this.studentRepository = studentRepository;
    }

    [HttpGet]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<IActionResult> GetAllStudents()
    {
        var res = await studentRepository.GetAllStudents();
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpGet("in-danger")]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<IActionResult> GetStudentsInDanger()
    {
        var res = await studentRepository.GetStudentsInDanger();
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpPut("in-danger/status")]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<IActionResult> UpdateStudentRiskStatus(UpdateStudentRiskStatusDTO request)
    {
        var res = await studentRepository.UpdateStudentRiskStatus(request);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpGet("{id:long}")]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<IActionResult> GetStudentById(long id)
    {
        var res = await studentRepository.GetPerson(id);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpGet("contact/{personId:long}")]
    [Authorize(Roles = "Directivo,Preceptor,Preceptor_Auxiliar,Docente")]
    public async Task<IActionResult> GetContactByPersonId(long personId)
    {
        var res = await studentRepository.GetContactByPersonId(personId);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpGet("observation/{personId:long}")]
    [Authorize(Roles = "Directivo,Preceptor,Preceptor_Auxiliar,Docente")]
    public async Task<IActionResult> GetObservationByPersonId(long personId)
    {
        var res = await studentRepository.GetObservationByPersonId(personId);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpPost]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<IActionResult> CreateStudent(PersonPostDTO personDTO)
    {
        var res = await studentRepository.AddPerson(personDTO);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpPost("add-with-cuil")]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<IActionResult> AddPersonInStudent(PersonWithCUIL personWithCUIL)
    {
        personWithCUIL.RoleName = string.Empty;
        var res = await studentRepository.AddRoleToPerson(personWithCUIL);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpPut]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<IActionResult> UpdateStudent(PersonPostDTO personDTO)
    {
        var res = await studentRepository.EditPerson(personDTO);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpPut("contact")]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<IActionResult> UpdateContact(ContactPostDTO contactDTO)
    {
        var res = await studentRepository.EditContact(contactDTO);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpPut("observation")]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<IActionResult> UpdateObservation(ObservationPostDTO observationDTO)
    {
        var res = await studentRepository.EditObservation(observationDTO);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpGet("school-year/{schoolYearId:long}")]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<IActionResult> GetStudentsBySchoolYearId(long schoolYearId)
    {
        var res = await studentRepository.GetStudentsBySchoolYearId(schoolYearId);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpGet("my-subjects")]
    [Authorize(Roles = "Estudiante")]
    public async Task<IActionResult> GetMySubjects()
    {
        var personId = User.FindFirst("PersonId")?.Value;
        if (!long.TryParse(personId, out var parsedPersonId)) return Unauthorized();

        var res = await studentRepository.GetStudentSubjects(parsedPersonId);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpGet("my-subjects/{fileDivisionId:long}/evaluations")]
    [Authorize(Roles = "Estudiante")]
    public async Task<IActionResult> GetMySubjectEvaluations(long fileDivisionId)
    {
        var personId = User.FindFirst("PersonId")?.Value;
        if (!long.TryParse(personId, out var parsedPersonId)) return Unauthorized();

        var res = await studentRepository.GetStudentEvaluations(parsedPersonId, fileDivisionId);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpGet("my-subjects/{fileDivisionId:long}/attendance")]
    [Authorize(Roles = "Estudiante")]
    public async Task<IActionResult> GetMySubjectAttendance(long fileDivisionId)
    {
        var personId = User.FindFirst("PersonId")?.Value;
        if (!long.TryParse(personId, out var parsedPersonId)) return Unauthorized();

        var res = await studentRepository.GetStudentAttendance(parsedPersonId, fileDivisionId);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpPost("import-excel")]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<IActionResult> ImportExcel(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new ResponseDTO<int?>
            {
                StatusCode = HttpStatusCode.BadRequest,
                Message = "Por favor, seleccione un archivo válido.",
                Object = null
            });
        }

        var extension = Path.GetExtension(file.FileName).ToLower();
        if (extension != ".xlsx" && extension != ".xls")
        {
            return BadRequest(new ResponseDTO<int?>
            {
                StatusCode = HttpStatusCode.BadRequest,
                Message = "Formato no soportado. El archivo debe ser .xlsx o .xls",
                Object = null
            });
        }

        using (var memoryStream = new MemoryStream())
        {
            await file.CopyToAsync(memoryStream);
            memoryStream.Position = 0; 

            var result = await studentRepository.ImportStudentsFromExcel(memoryStream);
            return StatusCode((int)result.StatusCode, result);
        }
    }

}
