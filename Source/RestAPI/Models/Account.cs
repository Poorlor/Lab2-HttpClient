using System.Text.Json.Serialization;

namespace RestAPI.Models;

public partial class Account
{
    public string Login { get; set; } = null!;

    [JsonIgnore]
    public string PasswordHash { get; set; } = null!;
}
