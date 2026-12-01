namespace DTO.DTOs.ExamDTO;

public class StudentFinalExamOptionDTO
{
    public long Id { get; set; }
    public long SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public TimeOnly Time { get; set; }
    public string StudentCondition { get; set; } = string.Empty;
    public bool IsRegistered { get; set; }
    public long? RegisteredFileDivisionId { get; set; }
    public bool IsRegistrationClosed { get; set; }
    public bool IsBlockedByAnotherTurn { get; set; }
    public string? RegistrationBlockMessage { get; set; }
    public List<StudentFinalExamTribunalDTO> Tribunal { get; set; } = [];
}

public class StudentFinalExamTribunalDTO
{
    public string Position { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
}
