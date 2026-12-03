namespace DTO.DTOs.Documentation;

public class FileDocumentationReadDTO
{
    public long FileId { get; set; }
    public bool DNI { get; set; }
    public bool Picture { get; set; }
    public bool BirthdateDocument { get; set; }
    public List<FileDocumentationRowReadDTO> Rows { get; set; } = [];
}
