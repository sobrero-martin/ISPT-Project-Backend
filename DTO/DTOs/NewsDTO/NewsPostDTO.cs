using System.ComponentModel.DataAnnotations;

namespace DTO.DTOs.NewsDTO;

public class NewsPostDTO
{
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public int? ExpirationHours { get; set; }
}
