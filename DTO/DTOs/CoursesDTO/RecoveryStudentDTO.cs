namespace DTO.DTOs.CoursesDTO;

public class RecoveryStudentDTO
{
    public long FileDivisionId { get; set; }
    public string FileCode { get; set; } = "";
    public string StudentName { get; set; } = "";
    public int? OriginalGrade { get; set; }
    public bool Selected { get; set; }
}
