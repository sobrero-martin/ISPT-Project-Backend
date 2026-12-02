namespace DTO.DTOs.CoursesDTO;

public class RecoveryStudentDTO
{
    public long FileDivisionId { get; set; }
    public string FileCode { get; set; } = "";
    public string StudentName { get; set; } = "";
    public short? OriginalGrade { get; set; }
    public bool Selected { get; set; }
}

public class RecoveryStudentsUpdateDTO
{
    public List<long> FileDivisionIds { get; set; } = new();
}
