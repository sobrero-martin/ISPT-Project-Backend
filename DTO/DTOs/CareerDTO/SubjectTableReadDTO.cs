namespace DTO.DTOs.CareerDTO;

public class SubjectTableReadDTO
{
    public long Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public int Year { get; set; }
    public required string Format { get; set; }
    public int DivisionCount { get; set; }
}
