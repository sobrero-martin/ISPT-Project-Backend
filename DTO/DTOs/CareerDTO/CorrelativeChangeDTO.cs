using System;
using System.Collections.Generic;
using System.Text;

namespace DTO.DTOs.CareerDTO
{
    public class CorrelativeChangeDTO
    {
        public long SubjectCorrelativeId { get; set; }
        public bool IsCorrelative { get; set; }
        public bool IsMandatory { get; set; }
    }
}
