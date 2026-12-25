using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace RestAPI.Models;

public partial class Organization
{
    public string Number { get; set; } = "";

    public int SiteId { get; set; }

    [Required, RegularExpression("^[A-Za-z]{2}$")]
    public string Country { get; set; } = "";

    [Required, MaxLength(100)]
    public string City { get; set; } = "";

    [Required, MaxLength(250)]
    public string Address { get; set; } = "";

    [Required, MaxLength(50)]
    public string Phone { get; set; } = "";

    [Required, EmailAddress, MaxLength(254)]
    public string Email { get; set; } = "";

    [MaxLength(250)]
    public string? Website { get; set; }

    [JsonIgnore]
    public virtual Delivery? Delivery { get; set; }
}
