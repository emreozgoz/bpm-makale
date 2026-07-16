namespace PaymentApproval.Api.Models;

/// <summary>Onay bekleyen bir ödeme (GET /api/approvals yanıtı).</summary>
public record ApprovalTask(
    string TaskId,
    string? ProcessInstanceKey,
    decimal? Amount,
    string? CustomerId,
    string? CreationDate,
    string? Assignee);

/// <summary>Onaylayanın kararı (POST /api/approvals/{taskId}/complete gövdesi).</summary>
public record ApprovalDecision(bool Approved, string? DecisionReason);

/// <summary>
/// Bir ödemenin güncel durumu (GET /api/payments/{key} yanıtı).
/// Talep eden ekranı bu uca sorarak "onayda bekliyor" bilgisini görür.
/// </summary>
public record PaymentStatus(
    long ProcessInstanceKey,
    PaymentStatusCode Status,
    string Description,
    decimal? Amount = null,
    string? CustomerId = null,
    bool? Approved = null,
    string? DecisionReason = null,
    string? TaskId = null);

/// <summary>Ödemenin süreç içindeki durumu.</summary>
public enum PaymentStatusCode
{
    /// <summary>Süreç çalışıyor, henüz manuel onaya düşmedi (ya da otomatik yolda ilerliyor).</summary>
    Processing,

    /// <summary>Manuel onay görevi oluştu ve bir onaylayanı bekliyor.</summary>
    PendingApproval,

    /// <summary>Limit altında kaldığı için manuel onaya düşmeden otomatik onaylandı.</summary>
    AutoApproved,

    /// <summary>Manuel onaylandı.</summary>
    Approved,

    /// <summary>Manuel onayda reddedildi.</summary>
    Rejected,

    /// <summary>Süreç iptal edildi.</summary>
    Canceled,

    /// <summary>Süreçte incident var (ör. worker hatası).</summary>
    Incident,

    /// <summary>Bu anahtarla bir süreç bulunamadı.</summary>
    Unknown
}
