using DTO.DTOs.ExamDTO;

namespace DTO.DTOs.StudentsDTO;

public class StudentLastFinalExamDTO
{
    public string SubjectName { get; set; } = string.Empty;
    public string Condition { get; set; } = string.Empty;
    public int? Grade { get; set; }
    public string Result { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public TimeOnly Time { get; set; }
    public List<StudentFinalExamTribunalDTO> Tribunal { get; set; } = [];
}
