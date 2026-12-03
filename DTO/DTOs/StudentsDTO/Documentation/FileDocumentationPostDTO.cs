namespace DTO.DTOs.Documentation;

public class FileDocumentationPostDTO
{
    public long FileId { get; set; }
    public bool DNI { get; set; }
    public bool Picture { get; set; }
    public bool BirthdateDocument { get; set; }
    public List<FileDocumentationRowPostDTO> Rows { get; set; } = [];
}
