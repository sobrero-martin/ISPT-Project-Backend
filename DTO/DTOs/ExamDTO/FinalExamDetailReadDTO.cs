namespace DTO.DTOs.ExamDTO;

public class FinalExamDetailReadDTO
{
    public long Id { get; set; }
    public long SubjectId { get; set; }
    public DateTime Date { get; set; }
    public TimeOnly Time { get; set; }
    public int? RecordBook { get; set; }
    public int? PageNumber { get; set; }
    public TribunalExamDTO Tribunal { get; set; } = new();
}
