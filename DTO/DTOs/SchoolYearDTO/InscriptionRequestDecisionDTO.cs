using DTO.ENUM;

namespace DTO.DTOs.SchoolYearDTO;

public class InscriptionRequestDecisionDTO
{
    public long FileDivisionId { get; set; }
    public EnumFileDivisionAdmitedStatus Status { get; set; }
}
