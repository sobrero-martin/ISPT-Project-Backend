using BD.Entidades;

namespace BD.Entities;

public class DivisionExamRecoveryStudent : IAuditableEntity
{
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid? UpdatedBy { get; set; }

    public long DivisionExamId { get; set; }
    public DivisionExam? DivisionExam { get; set; }

    public long FileDivisionId { get; set; }
    public FileDivision? FileDivision { get; set; }
}
