namespace DTO.DTOs.CoursesDTO;

public class TeacherCoursesDTO
{
    public string Career { get; set; }
    public string Curriculum { get; set; }
    public string Subject { get; set; }
    public int ContactHour { get; set; }
    public int SchoolYear { get; set; }
    public string Division { get; set; }
    public long DivisionId { get; set; }
    public bool IsClosed { get; set; }
    public bool IsPractical { get; set; }
}
