using PaymentApproval.Api.Models;
using PaymentApproval.Api.Services;

namespace PaymentApproval.Api.Endpoints;

/// <summary>
/// Onaylayan kullanıcının uçları: bekleyen ödemeleri listele ve karar ver.
/// Camunda Tasklist arayüzüne girmeden kendi ekranımızdan onay akışını yürütür.
/// </summary>
public static class ApprovalEndpoints
{
    public static void MapApprovalEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/approvals").WithTags("Approvals");

        // Onay bekleyen ödemeler (BPMN'deki "Manuel Onay" görevleri).
        group.MapGet("/", async (TasklistClient tasklist, CancellationToken cancellationToken) =>
        {
            var tasks = await tasklist.SearchApprovalTasksAsync(
                state: "CREATED", cancellationToken: cancellationToken);

            var approvals = tasks
                .Select(t => new ApprovalTask(
                    TaskId: t.Id,
                    ProcessInstanceKey: t.ProcessInstanceKey,
                    Amount: t.Variables.GetValue<decimal?>("amount"),
                    CustomerId: t.Variables.GetValue<string>("customerId"),
                    CreationDate: t.CreationDate,
                    Assignee: t.Assignee))
                .OrderBy(a => a.CreationDate)
                .ToArray();

            return Results.Ok(approvals);
        })
        .WithName("GetPendingApprovals")
        .WithSummary("Onay bekleyen ödemeleri listeler");

        // Onaylayanın kararı: görevi süreç değişkenleriyle tamamlar.
        // Bu çağrıdan sonra süreç "Sonuç Bildirimi" adımına ilerler.
        group.MapPost("/{taskId}/complete", async (
            string taskId,
            ApprovalDecision decision,
            TasklistClient tasklist,
            ILogger<Program> logger,
            CancellationToken cancellationToken) =>
        {
            var reason = string.IsNullOrWhiteSpace(decision.DecisionReason)
                ? (decision.Approved ? "Manuel onay" : "Manuel ret")
                : decision.DecisionReason;

            // Değerler JSON metni olarak gönderilir: true / "gerekçe".
            var variables = new[]
            {
                new TasklistVariableInput("approved", TasklistVariableExtensions.ToJsonValue(decision.Approved)),
                new TasklistVariableInput("decisionReason", TasklistVariableExtensions.ToJsonValue(reason))
            };

            await tasklist.CompleteTaskAsync(taskId, variables, cancellationToken);

            logger.LogInformation(
                "Manuel karar verildi. taskId={TaskId} approved={Approved}", taskId, decision.Approved);

            return Results.Ok(new
            {
                taskId,
                approved = decision.Approved,
                decisionReason = reason,
                message = decision.Approved ? "Ödeme onaylandı." : "Ödeme reddedildi."
            });
        })
        .WithName("CompleteApproval")
        .WithSummary("Bekleyen bir ödemeyi onaylar veya reddeder");
    }
}
