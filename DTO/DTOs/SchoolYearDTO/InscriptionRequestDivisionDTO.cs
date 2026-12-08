using DTO.ENUM;

namespace DTO.DTOs.SchoolYearDTO;

public class InscriptionRequestDivisionDTO
{
    public long FileDivisionId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public string DivisionName { get; set; } = string.Empty;
    public EnumFileDivisionAdmitedStatus Status { get; set; }
    public bool IsSubjectApproved { get; set; }
}
