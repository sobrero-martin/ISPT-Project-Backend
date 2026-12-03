using System.Text.Json.Serialization;

namespace BD.Entities;

public abstract class BaseEntityWithoutId
{
    [JsonIgnore]
    public bool state { get; set; } = true;

    [JsonIgnore]
    public DateTime CreatedAt { get; set; }

    [JsonIgnore]
    public DateTime? UpdatedAt { get; set; }

    [JsonIgnore]
    public Guid CreatedBy { get; set; }

    [JsonIgnore]
    public Guid? UpdatedBy { get; set; }
}
