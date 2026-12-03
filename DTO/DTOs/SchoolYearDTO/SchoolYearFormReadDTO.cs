namespace DTO.DTOs.SchoolYearDTO;

public class SchoolYearFormReadDTO
{
    public long Id { get; set; }
    public long CurriculumId { get; set; }
    public int SchoolYearNumber { get; set; }
    public List<int> Years { get; set; } = [];
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}