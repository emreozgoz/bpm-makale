using PaymentApproval.Api.Models;
using Zeebe.Client.Accelerator.Abstractions;
using Zeebe.Client.Accelerator.Attributes;

namespace PaymentApproval.Api.Workers;

/// <summary>
/// BPMN'deki "Tutar Doğrulama" service task'ını işler (job type: validate-payment).
/// Temel doğrulamayı yapar ve süreç değişkenlerini normalize eder.
/// </summary>
[JobType("validate-payment")]
public class ValidatePaymentWorker : IAsyncZeebeWorker<PaymentVariables, ValidatePaymentWorker.Output>
{
    private readonly ILogger<ValidatePaymentWorker> _logger;

    public ValidatePaymentWorker(ILogger<ValidatePaymentWorker> logger) => _logger = logger;

    public Task<Output> HandleJob(ZeebeJob<PaymentVariables> job, CancellationToken cancellationToken)
    {
        var v = job.getVariables();
        _logger.LogInformation(
            "[validate-payment] Müşteri {CustomerId} için {Amount} tutarlı ödeme doğrulanıyor",
            v.CustomerId, v.Amount);

        if (v.Amount <= 0)
        {
            // İş kuralı hatası: süreç bir BPMN error'a yönlendirilebilir.
            // Basitlik için burada exception fırlatıyoruz; Zeebe job'u retry/incident'a düşürür.
            throw new InvalidOperationException($"Geçersiz tutar: {v.Amount}");
        }

        // Doğrulama başarılı → süreç değişkenine yaz.
        return Task.FromResult(new Output { Validated = true });
    }

    /// <summary>Service task tamamlandığında Zeebe'ye yazılacak değişkenler.</summary>
    public class Output
    {
        public bool Validated { get; set; }
    }
}
