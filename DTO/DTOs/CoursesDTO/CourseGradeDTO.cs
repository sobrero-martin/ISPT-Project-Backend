namespace DTO.DTOs.CoursesDTO;

public class CourseGradeDTO
{
    public long FileDivisionId { get; set; }
    public string FileCode { get; set; } = "";
    public string StudentName { get; set; } = "";
    public int? Grade { get; set; }
    public int? OriginalGrade { get; set; }
    public bool IsRecovery { get; set; }
}
