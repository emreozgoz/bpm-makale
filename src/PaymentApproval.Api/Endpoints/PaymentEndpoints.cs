using System.Text.Json;
using PaymentApproval.Api.Models;
using PaymentApproval.Api.Services;
using Zeebe.Client;

namespace PaymentApproval.Api.Endpoints;

/// <summary>
/// Ödeme süreciyle ilgili HTTP uç noktaları.
/// </summary>
public static class PaymentEndpoints
{
    public static void MapPaymentEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/payments").WithTags("Payments");

        // Yeni bir ödeme onay süreci başlatır (process instance oluşturur).
        group.MapPost("/", async (PaymentRequest request, IZeebeClient zeebe, ILogger<Program> logger) =>
        {
            // Süreç değişkenleri JSON olarak Zeebe'ye verilir.
            var variables = JsonSerializer.Serialize(new
            {
                amount = request.Amount,
                customerId = request.CustomerId
            });

            var response = await zeebe.NewCreateProcessInstanceCommand()
                .BpmnProcessId("payment-approval") // BPMN dosyasındaki process id
                .LatestVersion()                   // en son deploy edilen sürüm
                .Variables(variables)
                .Send();

            logger.LogInformation(
                "Ödeme süreci başlatıldı. processInstanceKey={Key}", response.ProcessInstanceKey);

            return Results.Accepted($"/api/payments/{response.ProcessInstanceKey}", new
            {
                processInstanceKey = response.ProcessInstanceKey,
                processDefinitionKey = response.ProcessDefinitionKey,
                version = response.Version,
                message = "Süreç başlatıldı. İzleme için Operate (http://localhost:8081) kullanın."
            });
        })
        .WithName("CreatePayment")
        .WithSummary("Yeni ödeme onay süreci başlatır");

        // Ödemenin güncel durumu. Zeebe çalışma zamanında sorgulanamadığı için bilgi
        // Tasklist (bekleyen/tamamlanmış onay görevi) ve Operate (süreç durumu)
        // API'lerinden birleştirilir. Talep eden ekranı burayı yoklayarak
        // "onayda bekliyor" bilgisini gösterir.
        group.MapGet("/{key}", async (
            long key,
            PaymentStatusService statusService,
            CancellationToken cancellationToken) =>
        {
            var status = await statusService.GetStatusAsync(key, cancellationToken);
            return Results.Ok(status);
        })
        .WithName("GetPayment")
        .WithSummary("Ödemenin güncel durumunu döndürür (onayda bekliyor / onaylandı / ...)");
    }
}
