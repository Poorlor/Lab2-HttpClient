using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace RestAPI.Models;

public partial class Delivery
{
    public string Number { get; set; } = "";

    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    [Required, MaxLength(150)]
    public string Equipment { get; set; } = "";

    [MaxLength(2000)]
    public string? Comment { get; set; }

    public decimal Award { get; set; }

    [JsonIgnore]
    public virtual Employee? Employee { get; set; }

    [JsonIgnore]
    public virtual Contract? Contract { get; set; }

    [Required]
    public virtual List<Organization> Organizations { get; set; } = new List<Organization>();
}
