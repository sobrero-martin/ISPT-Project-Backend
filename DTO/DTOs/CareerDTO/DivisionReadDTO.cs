using System;
using System.Collections.Generic;
using System.Text;

namespace DTO.DTOs.CareerDTO
{
    public class DivisionReadDTO
    {
        public long Id { get; set; }
        public required string Name { get; set; }
        public required string TeacherName { get; set; }
        public int StudentCount { get; set; }
        public bool IsClosed { get; set; }
    }
}
