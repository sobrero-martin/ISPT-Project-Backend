namespace DTO.DTOs.ExamDTO;

public class FinalExamStudentGradeDTO
{
    public long FileDivisionId { get; set; }
    public string FileCode { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string Condition { get; set; } = string.Empty;
    public int? Grade { get; set; }
    public string Result { get; set; } = string.Empty;
    public bool CanEditGrade { get; set; }
}
