using Microsoft.EntityFrameworkCore;
using DTO.ENUM;

namespace BD.Entities;

[Index(nameof(FileId), nameof(CurriculumId), IsUnique = true)]
public class FileCurriculum : BaseEntity
{
    public long FileId { get; set; }
    public File File { get; set; }
    public long CurriculumId { get; set; }
    public Curriculum Curriculum { get; set; }
    public EnumStudentRiskFollowUpStatus DocumentationRiskFollowUpStatus { get; set; } = EnumStudentRiskFollowUpStatus.PorAvisar;
}
