using System;
using System.Collections.Generic;
using System.Text;

namespace DTO.DTOs.CareerDTO
{
    public class DivisionTemplateReadDTO
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool State { get; set; }
    }
}
