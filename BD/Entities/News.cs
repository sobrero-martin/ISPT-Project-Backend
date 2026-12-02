using System.ComponentModel.DataAnnotations;

namespace BD.Entidades;

public class News : BaseEntity
{
    [Required, MaxLength(120)]
    public string Title { get; set; } = string.Empty;

    [Required, MaxLength(4000)]
    public string Content { get; set; } = string.Empty;

    public long? AuthorPersonId { get; set; }
    public Person? AuthorPerson { get; set; }

    public DateTime? ExpiresAt { get; set; }
}
