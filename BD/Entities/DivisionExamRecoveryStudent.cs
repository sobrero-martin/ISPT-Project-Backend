using BD.Entidades;

namespace BD.Entities;

public class DivisionExamRecoveryStudent
{
    public long DivisionExamId { get; set; }
    public DivisionExam? DivisionExam { get; set; }

    public long FileDivisionId { get; set; }
    public FileDivision? FileDivision { get; set; }
}
