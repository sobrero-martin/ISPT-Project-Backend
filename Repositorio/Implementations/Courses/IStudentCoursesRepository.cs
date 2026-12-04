using DTO.DTOs.CoursesDTO;
using DTO.DTOs.CoursesDTO.InscriptionForm;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.SchoolYearDTO;
using DTO.DTOs.StudentsDTO;

namespace Repositorio.Implementations.Students;

public interface IStudentCoursesRepository
{
    Task<ResponseDTO<List<CareerInscriptionDTO>>> GetAllAvailableCareerInscription(long studentId);
    Task<ResponseDTO<InscriptionFormDTO>> GetAllSubjectsFromCareer(long curriculumId, int schoolYear, long studentId);
    Task<ResponseDTO<string>> Inscription(StudentInscriptionDTO inscription, long studentId);
    Task<ResponseDTO<List<ScheduleInscriptionDTO>>> GetAllDivisionSchedules(List<long> divisionIds);
    Task<ResponseDTO<List<DTO.DTOs.StudentsDTO.StudentSubjectDTO>>> GetCoursesByStudentId(long fileId);
    Task<ResponseDTO<List<StudentSubjectDTO>>> GetStudentSubjects(long personId);
    Task<ResponseDTO<List<StudentEvaluationDTO>>> GetStudentEvaluations(long personId, long fileDivisionId);
    Task<ResponseDTO<List<StudentAttendanceDTO>>> GetStudentAttendance(long personId, long fileDivisionId);
    Task<ResponseDTO<string>> ExtendRegularity(long fileDivisionId, DateTime newExpirationDate);
}
