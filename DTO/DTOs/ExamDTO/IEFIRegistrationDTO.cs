namespace DTO.DTOs.ExamDTO;

public class IEFIRegistrationDTO
{
    public List<IEFIBatchGradeDTO> Grades { get; set; } = new();
    public int? RecordBook { get; set; }
    public int? PageNumber { get; set; }
}
