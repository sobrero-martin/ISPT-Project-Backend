namespace DTO.DTOs.NewsDTO;

public class NewsDTO
{
    public long Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public string? AuthorName { get; set; }
}
