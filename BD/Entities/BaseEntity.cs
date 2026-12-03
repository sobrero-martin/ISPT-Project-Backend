using System;
using System.ComponentModel.DataAnnotations;

namespace BD.Entities
{
    public abstract class BaseEntity : BaseEntityWithoutId
    {
        [Key]
        public long Id { get; set; }
    }
}
