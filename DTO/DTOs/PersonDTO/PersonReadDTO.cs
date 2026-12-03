namespace DTO.DTOs.PersonDTO;

public class PersonReadDTO
{
    public long? Id { get; set; }
    public required string Firstname { get; set; }
    public required string Lastname { get; set; }
    public required string Gender { get; set; }
    public required string CUIL { get; set; }
    public required string TypeDocument { get; set; }
    public required string DocumentNumber { get; set; }
    public required DateTime Birthdate { get; set; }
    public string? PracticePlace { get; set; }
    public string? Observations { get; set; }
    public ContactReadDTO ContactDTO { get; set; }
    public required LocationDTO LocationDTO { get; set; }
    public string? RoleName { get; set; }
}
