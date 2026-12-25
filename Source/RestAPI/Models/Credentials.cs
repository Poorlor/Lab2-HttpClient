using System.ComponentModel.DataAnnotations;

namespace RestAPI.Models;

public partial class Credentials
{
    [Required]
    public string Login { get; set; } = null!;

    [Required]
    public string Password { get; set; } = null!;
}
