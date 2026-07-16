namespace PaymentApproval.Api.Models;

/// <summary>
/// Web API'ye gelen ödeme talebi (POST /api/payments gövdesi).
/// </summary>
public record PaymentRequest(decimal Amount, string CustomerId);

/// <summary>
/// Süreç (process) değişkenleri. Hem worker'lara giriş olarak okunur
/// hem de worker çıktısı olarak Zeebe'ye geri yazılır.
/// JSON alan adları camelCase olur: amount, customerId, approved, decisionReason.
/// </summary>
public class PaymentVariables
{
    public decimal Amount { get; set; }
    public string CustomerId { get; set; } = string.Empty;
    public bool Validated { get; set; }
    public bool Approved { get; set; }
    public string? DecisionReason { get; set; }
}
