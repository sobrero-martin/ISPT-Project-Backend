using System;
using System.Collections.Generic;
using System.Text;
using DTO.ENUM;

namespace BD.Entities
{
    public class Attendance : BaseEntityWithoutId
    {
        public long FileDivisionId { get; set; }
        public FileDivision FileDivision { get; set; }
        
        public long AttendanceDayId { get; set; }
        public AttendanceDay AttendanceDay { get; set; }
        
        public EnumAttendanceStatus Status { get; set; } = EnumAttendanceStatus.Pendiente;
    }
}
