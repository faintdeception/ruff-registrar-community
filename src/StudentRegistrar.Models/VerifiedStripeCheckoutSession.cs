using System.ComponentModel.DataAnnotations;

namespace StudentRegistrar.Models;

public class VerifiedStripeCheckoutSession
{
    [Key]
    [MaxLength(255)]
    public string SessionId { get; set; } = string.Empty;

    [Required]
    [MaxLength(63)]
    public string Subdomain { get; set; } = string.Empty;

    [Required]
    [MaxLength(32)]
    public string Action { get; set; } = string.Empty;

    public DateTime VerifiedAtUtc { get; set; } = DateTime.UtcNow;
}
