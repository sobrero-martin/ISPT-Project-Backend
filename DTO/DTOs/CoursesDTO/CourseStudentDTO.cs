namespace DTO.DTOs.CoursesDTO;

public class CourseStudentDTO
{
    public long FileDivisionId { get; set; }
    public long PersonId { get; set; }
    public string FileCode { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string Status { get; set; } = "";
    public double? AttendancePercentage { get; set; }
    public double? Average { get; set; }
}
