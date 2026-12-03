using System;
using System.Collections.Generic;
using System.Text;

namespace BD.Entities
{
    public class Correlative : BaseEntityWithoutId
    {
        public long SubjectId { get; set; }
        public Subject? Subject { get; set; }

        public long SubjectCorrelativeId { get; set; }
        public Subject? SubjectCorrelative { get; set; }

        public bool IsMandatory { get; set; }
    }
}
