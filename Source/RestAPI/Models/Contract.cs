using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace RestAPI.Models;

public partial class Contract
{
    [Required, RegularExpression(@"^[\p{L}\p{N}_.-]{1,40}$")]
    public string Number { get; set; } = "";

    [Required, MaxLength(200)]
    public string Company { get; set; } = "";

    public DateOnly Signed { get; set; }

    public DateOnly? Due { get; set; }

    [Required]
    public virtual Delivery Delivery { get; set; } = null!;
}
