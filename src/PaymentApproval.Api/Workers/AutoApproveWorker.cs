using PaymentApproval.Api.Models;
using Zeebe.Client.Accelerator.Abstractions;
using Zeebe.Client.Accelerator.Attributes;

namespace PaymentApproval.Api.Workers;

/// <summary>
/// BPMN'deki "Otomatik Onay" service task'ını işler (job type: auto-approve).
/// Limit altındaki ödemeler manuel onaya gerek kalmadan otomatik onaylanır.
/// </summary>
[JobType("auto-approve")]
public class AutoApproveWorker : IAsyncZeebeWorker<PaymentVariables, AutoApproveWorker.Output>
{
    private readonly ILogger<AutoApproveWorker> _logger;

    public AutoApproveWorker(ILogger<AutoApproveWorker> logger) => _logger = logger;

    public Task<Output> HandleJob(ZeebeJob<PaymentVariables> job, CancellationToken cancellationToken)
    {
        var v = job.getVariables();
        _logger.LogInformation(
            "[auto-approve] {Amount} tutarlı ödeme limit altında, otomatik onaylanıyor", v.Amount);

        return Task.FromResult(new Output
        {
            Approved = true,
            DecisionReason = "Otomatik onay (limit altı)"
        });
    }

    public class Output
    {
        public bool Approved { get; set; }
        public string DecisionReason { get; set; } = string.Empty;
    }
}
