using PaymentApproval.Api.Models;
using Zeebe.Client.Accelerator.Abstractions;
using Zeebe.Client.Accelerator.Attributes;

namespace PaymentApproval.Api.Workers;

/// <summary>
/// BPMN'deki "Sonuç Bildirimi" service task'ını işler (job type: notify-result).
/// Hem otomatik hem manuel onay yolundan sonra çalışır ve nihai kararı bildirir
/// (gerçek dünyada e-posta/SMS/webhook olabilir; burada loglanır).
/// </summary>
[JobType("notify-result")]
public class NotifyResultWorker : IAsyncZeebeWorker<PaymentVariables>
{
    private readonly ILogger<NotifyResultWorker> _logger;

    public NotifyResultWorker(ILogger<NotifyResultWorker> logger) => _logger = logger;

    public Task HandleJob(ZeebeJob<PaymentVariables> job, CancellationToken cancellationToken)
    {
        var v = job.getVariables();
        var sonuc = v.Approved ? "ONAYLANDI" : "REDDEDİLDİ";
        _logger.LogInformation(
            "[notify-result] Müşteri {CustomerId} | Tutar {Amount} | Sonuç: {Sonuc} | Gerekçe: {Reason}",
            v.CustomerId, v.Amount, sonuc, v.DecisionReason ?? "-");

        return Task.CompletedTask;
    }
}
