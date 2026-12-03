using DTO.ENUM;
using System;
using System.Collections.Generic;
using System.Text;

namespace BD.Entities
{
    public class FinalExamGrade : BaseEntityWithoutId
    {
        public long FinalExamId { get; set; }
        public FinalExam? FinalExam { get; set; }

        public long FileDivisionId { get; set; }
        public FileDivision? FileDivision { get; set; }

        public int? Grade { get; set; }

        public EnumFinalGradeForIEFIandFExam GradeState { get; set; }
    }
}
