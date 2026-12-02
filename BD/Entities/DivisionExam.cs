using DTO.ENUM;
using BD.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace BD.Entidades
{
    public class DivisionExam : BaseEntity
    {
        public long DivisionId { get; set; }
        public Division? Division { get; set; }

        public DateTime Date { get; set; }

        public EnumExamTypes Type { get; set; }

        public int Number { get; set; }

        public long? RecoveredEvaluationId { get; set; }
        public DivisionExam? RecoveredEvaluation { get; set; }
        public ICollection<DivisionExamRecoveryStudent> RecoveryStudents { get; set; } = new List<DivisionExamRecoveryStudent>();
    }
}
