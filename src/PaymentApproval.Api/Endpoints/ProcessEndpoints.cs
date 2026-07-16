using System.Text;
using Zeebe.Client;

namespace PaymentApproval.Api.Endpoints;

/// <summary>
/// BPMN modelini okuma ve (frontend modeler'dan gelen) güncel modeli Camunda'ya
/// yeniden deploy etme uçları. Frontend bunları kullanarak akışı düzenleyip dağıtır.
/// </summary>
public static class ProcessEndpoints
{
    private const string BpmnFileName = "payment-approval.bpmn";

    public static void MapProcessEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/process").WithTags("Process");

        // Diskteki güncel BPMN XML'ini döndürür (frontend modeler bunu yükler).
        group.MapGet("/bpmn", async (IWebHostEnvironment env) =>
        {
            var path = Path.Combine(env.ContentRootPath, "Resources", BpmnFileName);
            if (!File.Exists(path))
                return Results.NotFound(new { message = $"{BpmnFileName} bulunamadı." });

            var xml = await File.ReadAllTextAsync(path, Encoding.UTF8);
            return Results.Text(xml, "application/xml", Encoding.UTF8);
        })
        .WithName("GetBpmn")
        .WithSummary("Güncel BPMN modelini (XML) döndürür");

        // Frontend modeler'dan gelen BPMN XML'ini diske kaydeder ve Camunda'ya deploy eder.
        // Gövde: ham XML (Content-Type: application/xml veya text/xml).
        group.MapPost("/deploy", async (HttpRequest request, IZeebeClient zeebe, IWebHostEnvironment env,
            ILogger<Program> logger) =>
        {
            using var reader = new StreamReader(request.Body, Encoding.UTF8);
            var xml = await reader.ReadToEndAsync();

            if (string.IsNullOrWhiteSpace(xml))
                return Results.BadRequest(new { message = "Boş BPMN gövdesi." });

            // 1) Diske kaydet (düzenlemeler kalıcı olsun, uygulama yeniden başlasa da korunsun).
            var path = Path.Combine(env.ContentRootPath, "Resources", BpmnFileName);
            await File.WriteAllTextAsync(path, xml, new UTF8Encoding(false));

            // 2) Camunda'ya (Zeebe) deploy et.
            var response = await zeebe.NewDeployCommand()
                .AddResourceStringUtf8(xml, BpmnFileName)
                .Send();

            var deployed = response.Processes
                .Select(p => new
                {
                    bpmnProcessId = p.BpmnProcessId,
                    version = p.Version,
                    processDefinitionKey = p.ProcessDefinitionKey
                })
                .ToArray();

            logger.LogInformation("BPMN yeniden deploy edildi. Süreçler: {Count}", deployed.Length);

            return Results.Ok(new { deploymentKey = response.Key, processes = deployed });
        })
        .WithName("DeployBpmn")
        .WithSummary("Düzenlenmiş BPMN'i kaydeder ve Camunda'ya deploy eder")
        .Accepts<string>("application/xml")
        .DisableAntiforgery();
    }
}
