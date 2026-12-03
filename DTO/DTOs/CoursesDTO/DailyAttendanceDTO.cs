namespace DTO.DTOs.CoursesDTO;

public class DailyAttendanceDTO
{
    public long FileDivisionId { get; set; }
    public string FileCode { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string Status { get; set; } = "Pendiente";
}
