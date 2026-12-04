using BD.Entities;
using DTO.DTOs.CoursesDTO;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.SchoolYearDTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositorio.Implementations.Courses;
using Repositorio.Repository;
using Repositorio.Implementations.Assistance;

namespace ISPT_Project_Backend.Server.Controllers.CoursesControllers;

[ApiController]
[Route("api-v1/teacher-courses")]
public class TeacherCoursesController : ControllerBase
{
    private readonly ITeacherCoursesRepository teacherCoursesRepository;
    private readonly IDivisionExamRepository divisionExamRepository;
    private readonly IAttendanceRepository attendanceRepository;
    private readonly IGradesRepository gradesRepository;

    public TeacherCoursesController(ITeacherCoursesRepository teacherCoursesRepository, IDivisionExamRepository divisionExamRepository, IAttendanceRepository attendanceRepository, IGradesRepository gradesRepository)
    {
        this.teacherCoursesRepository = teacherCoursesRepository;
        this.divisionExamRepository = divisionExamRepository;
        this.attendanceRepository = attendanceRepository;
        this.gradesRepository = gradesRepository;
    }

    [HttpPost("{divisionId:long}/close")]
    [Authorize(Roles = "Docente")]
    public async Task<IActionResult> CloseDivision(long divisionId)
    {
        if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var teacherId)) return Unauthorized();
        var response = await teacherCoursesRepository.CloseDivision(divisionId, teacherId);
        return StatusCode((int)response.StatusCode, response);
    }

    // COURSES
    [HttpGet("{teacherId:long}")]
    [Authorize(Roles = "Docente,Directivo,Preceptor")]
    public async Task<ActionResult<ResponseDTO<List<TeacherCoursesDTO>>>> GetCoursesByTeacherId(long teacherId)
    {
        var res = await teacherCoursesRepository.GetCoursesByTeacherId(teacherId);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpGet("attendance/courses")]
    [Authorize(Roles = "Preceptor_Auxiliar")]
    public async Task<IActionResult> GetAttendanceCourses()
    {
        var response = await teacherCoursesRepository.GetAttendanceCourses();
        return StatusCode((int)response.StatusCode, response);
    }

    [HttpGet("{divisionId:long}/students")]
    [Authorize(Roles = "Docente")]
    public async Task<IActionResult> GetStudentsByDivisionId(long divisionId)
    {
        if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var teacherId)) return Unauthorized();
        var res = await teacherCoursesRepository.GetStudentsByDivisionId(divisionId, teacherId);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpGet("students/{fileDivisionId:long}/observation")]
    [Authorize(Roles = "Docente")]
    public async Task<IActionResult> GetFileDivisionObservation(long fileDivisionId)
    {
        if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var teacherId)) return Unauthorized();
        var res = await teacherCoursesRepository.GetFileDivisionObservation(fileDivisionId, teacherId);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpPut("students/observation")]
    [Authorize(Roles = "Docente")]
    public async Task<IActionResult> UpdateFileDivisionObservation(FileDivisionObservationPostDTO observation)
    {
        if (!long.TryParse(User.FindFirst("PersonId")?.Value, out var teacherId)) return Unauthorized();
        var res = await teacherCoursesRepository.UpdateFileDivisionObservation(observation, teacherId);
        return StatusCode((int)res.StatusCode, res);
    }

    // EVALUATIONS
    [HttpGet("evaluations/{divisionId:long}")]
    [Authorize(Roles = "Docente")]
    public async Task<ActionResult<ResponseDTO<List<DivisionExamReadDTO>>>> GetAllEvaluationsFromDivisionId(long divisionId)
    {
        var res = await divisionExamRepository.GetAllEvaluations(divisionId);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpPost("evaluations")]
    [Authorize(Roles = "Docente")]
    public async Task<IActionResult> CreateEvaluation(DivisionExamPostDTO divisionExamDTO)
    {
        var res = await divisionExamRepository.CreateEvaluation(divisionExamDTO);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpDelete("evaluations/{evaluationId:long}")]
    [Authorize(Roles = "Docente")]
    public async Task<IActionResult> DeleteEvaluation(long evaluationId)
    {
        var res = await divisionExamRepository.DeleteEvaluation(evaluationId);
        return StatusCode((int)res.StatusCode, res);
    }

    [HttpGet("evaluations/{evaluationId:long}/recovery-students")]
    [Authorize(Roles = "Docente")]
    public async Task<IActionResult> GetRecoveryStudents(long evaluationId)
    {
        var response = await divisionExamRepository.GetRecoveryStudents(evaluationId);
        return StatusCode((int)response.StatusCode, response);
    }

    [HttpPut("evaluations/{evaluationId:long}/recovery-students")]
    [Authorize(Roles = "Docente")]
    public async Task<IActionResult> SaveRecoveryStudents(long evaluationId, RecoveryStudentsUpdateDTO dto)
    {
        var response = await divisionExamRepository.SaveRecoveryStudents(evaluationId, dto.FileDivisionIds);
        return StatusCode((int)response.StatusCode, response);
    }

    // GRADES
    [HttpGet("evaluations/{evaluationId:long}/grades")]
    [Authorize(Roles = "Docente")]
    public async Task<IActionResult> GetEvaluationGrades(long evaluationId)
    {
        var response = await gradesRepository.GetGrades(evaluationId);
        return StatusCode((int)response.StatusCode, response);
    }

    [HttpPut("evaluations/{evaluationId:long}/grades")]
    [Authorize(Roles = "Docente")]
    public async Task<IActionResult> SaveEvaluationGrades(long evaluationId, List<CourseGradeUpdateDTO> grades)
    {
        var response = await gradesRepository.SaveGrades(evaluationId, grades);
        return StatusCode((int)response.StatusCode, response);
    }

    // SCHEDULE
    [HttpGet("schedules/{divisionId:long}")]
    [Authorize(Roles = "Docente,Preceptor_Auxiliar")]
    public async Task<ActionResult<ResponseDTO<ScheduleDTO>>> GetSchedulesByDivisionId(long divisionId)
    {
        var res = await teacherCoursesRepository.GetScheduleByDivisionId(divisionId);
        return StatusCode((int)res.StatusCode, res);
    }

    // ATTENDANCE
    [HttpGet("attendance/{divisionId:long}/status")]
    [Authorize(Roles = "Docente,Preceptor_Auxiliar")]
    public async Task<IActionResult> GetAttendanceCourseStatus(long divisionId)
    {
        var response = await teacherCoursesRepository.GetAttendanceCourseStatus(divisionId);
        return StatusCode((int)response.StatusCode, response);
    }

    [HttpGet("attendance/{divisionId:long}")]
    [Authorize(Roles = "Docente,Preceptor_Auxiliar")]
    public async Task<IActionResult> GetAttendanceDays(long divisionId)
    {
        var response = await attendanceRepository.GetDays(divisionId);
        return StatusCode((int)response.StatusCode, response);
    }

    [HttpPost("attendance/{divisionId:long}/today")]
    [Authorize(Roles = "Docente,Preceptor_Auxiliar")]
    public async Task<IActionResult> CreateAttendanceDay(long divisionId, [FromQuery] DateTime date)
    {
        var response = await attendanceRepository.CreateToday(divisionId, date);
        return StatusCode((int)response.StatusCode, response);
    }

    [HttpDelete("attendance/day/{dayId:long}")]
    [Authorize(Roles = "Docente")]
    public async Task<IActionResult> DeleteAttendanceDay(long dayId)
    {
        var response = await attendanceRepository.DeleteDay(dayId);
        return StatusCode((int)response.StatusCode, response);
    }

    [HttpGet("attendance/day/{dayId:long}")]
    [Authorize(Roles = "Docente,Preceptor_Auxiliar")]
    public async Task<IActionResult> GetDailyAttendance(long dayId)
    {
        var response = await attendanceRepository.GetDaily(dayId);
        return StatusCode((int)response.StatusCode, response);
    }

    [HttpPut("attendance/day/{dayId:long}")]
    [Authorize(Roles = "Docente,Preceptor_Auxiliar")]
    public async Task<IActionResult> UpdateDailyAttendance(long dayId, List<AttendanceUpdateDTO> data)
    {
        var response = await attendanceRepository.UpdateDaily(dayId, data, User.IsInRole("Preceptor_Auxiliar"));
        return StatusCode((int)response.StatusCode, response);
    }

}
