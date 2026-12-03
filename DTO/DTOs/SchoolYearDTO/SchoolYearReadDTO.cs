using System;
using System.Collections.Generic;
using System.Text;

namespace DTO.DTOs.SchoolYearDTO
{
    public class SchoolYearReadDTO
    {
        public long Id { get; set; }
        public string CareerName { get; set; }
        public string Resolution { get; set; }
        public int SchoolYearNumber { get; set; }
        public string YearsFormatted { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsRegistrationClosed { get; set; }
    }
}