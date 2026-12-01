namespace DTO.DTOs.StudentsDTO;

public class UpdateStudentRiskStatusDTO
{
    public long? FileDivisionId { get; set; }
    public long? FileCurriculumId { get; set; }
    public string Status { get; set; } = string.Empty;
}
