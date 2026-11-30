using DTO.DTOs.CoursesDTO;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.SchoolYearDTO;

namespace Repositorio.Repository;

public interface ITeacherCourses
{
    Task<ResponseDTO<List<TeacherCoursesDTO>>> GetCoursesByTeacherId(long teacherId);
    Task<ResponseDTO<List<CourseStudentDTO>>> GetStudentsByDivisionId(long divisionId, long teacherId);
    Task<ResponseDTO<FileDivisionObservationDTO>> GetFileDivisionObservation(long fileDivisionId, long teacherId);
    Task<ResponseDTO<string>> UpdateFileDivisionObservation(FileDivisionObservationDTO observation, long teacherId);
    Task<ResponseDTO<List<ScheduleDTO>>> GetScheduleByDivisionId(long id);
    Task<ResponseDTO<string>> CloseDivision(long divisionId, long teacherId);
}
