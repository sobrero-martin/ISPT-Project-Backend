namespace DTO.DTOs.CoursesDTO;

public class AttendanceDayDTO
{
    public long Id { get; set; }
    public DateTime Date { get; set; }
    public int Present { get; set; }
    public int Total { get; set; }
    public string State { get; set; } = "Pendiente";
}
