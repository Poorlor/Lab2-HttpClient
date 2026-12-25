using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace RestAPI.Models;

public partial class Employee
{
    [Range(1, int.MaxValue)]
    public int Id { get; set; }

    [Range(1, int.MaxValue)]
    public int Department { get; set; }

    [Required, MaxLength(160)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(120)]
    public string Position { get; set; } = "";

    public decimal Salary { get; set; }

    public decimal Bonus { get; set; }

    [Required]
    public string Month { get; set; } = "";

    [JsonIgnore]
    public virtual ICollection<Delivery> Deliveries { get; set; } = new List<Delivery>();
}
