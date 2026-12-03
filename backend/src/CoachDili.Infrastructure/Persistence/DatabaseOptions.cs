using System.ComponentModel.DataAnnotations;

namespace CoachDili.Infrastructure.Persistence;

internal sealed class DatabaseOptions
{
    [Required(ErrorMessage = "ConnectionStrings:Database is not configured.")]
    public string ConnectionString { get; set; } = string.Empty;
}
