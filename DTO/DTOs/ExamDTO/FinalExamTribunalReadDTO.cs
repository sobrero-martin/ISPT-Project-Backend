namespace DTO.DTOs.ExamDTO;

public class FinalExamTribunalReadDTO
{
    public long PresidentId { get; set; }
    public string PresidentName { get; set; } = string.Empty;
    public long? Vocal1Id { get; set; }
    public string? Vocal1Name { get; set; }
    public long? Vocal2Id { get; set; }
    public string? Vocal2Name { get; set; }
}
