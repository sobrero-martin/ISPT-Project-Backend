using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace BD.Entities
{
    [Index(nameof(Name), IsUnique = true)]
    public class Career : BaseEntity
    {
        public required string Name { get; set; }

        public required string Title { get; set; }
    }
}
