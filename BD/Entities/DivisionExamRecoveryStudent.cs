using BD.Entities;

namespace BD.Entities;

public class DivisionExamRecoveryStudent : BaseEntityWithoutId
{
    public long DivisionExamId { get; set; }
    public DivisionExam? DivisionExam { get; set; }

    public long FileDivisionId { get; set; }
    public FileDivision? FileDivision { get; set; }
}
