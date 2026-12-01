using DTO.ENUM;

namespace DTO.DTOs.StudentsDTO;

public class StudentInDangerDTO
{
    public long? FileDivisionId { get; set; }
    public long? FileCurriculumId { get; set; }
    public long PersonId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string CareerName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public string Risk { get; set; } = "Bajo";
    public string Causes { get; set; } = "Sin indicadores de riesgo detectados";
    public string Status { get; set; } = EnumStudentRiskFollowUpStatus.PorAvisar.ToString();
}
