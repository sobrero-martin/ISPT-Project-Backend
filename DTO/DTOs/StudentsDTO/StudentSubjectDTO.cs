namespace DTO.DTOs.StudentsDTO;

public class StudentSubjectDTO
{

    public long FileDivisionId { get; set; }
    public long DivisionId { get; set; }
    public bool IsClosed { get; set; }
    public long SubjectId { get; set; }
    public bool CanViewIEFI { get; set; }
    public string Subject { get; set; } = string.Empty;
    public int SchoolYear { get; set; }
    public string Division { get; set; } = string.Empty;
    public double? Average { get; set; }
    public double? AttendancePercentage { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? RegularityExpirationDate { get; set; }
    public bool HasFinalExamRegistration { get; set; }
    public DateTime? RegisteredFinalExamDate { get; set; }
    public TimeOnly? RegisteredFinalExamTime { get; set; }
    public StudentLastFinalExamDTO? LastFinalExam { get; set; }
}