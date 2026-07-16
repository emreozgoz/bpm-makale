using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace PaymentApproval.Api.Services;

/// <summary>
/// Camunda Operate REST API (v1) istemcisi.
///
/// Tasklist yalnızca user task'leri bilir; bir sürecin genel durumunu (çalışıyor mu,
/// bitti mi) Operate söyler. Talep eden ekranında "otomatik onaylandı" ile
/// "henüz işleniyor" ayrımını yapabilmek için gereklidir.
/// </summary>
public class OperateClient : CamundaCookieClient
{
    public OperateClient(HttpClient http, IOptions<CamundaOptions> options, ILogger<OperateClient> logger)
        : base(http, options.Value, logger)
    {
    }

    protected override string ComponentName => "Operate";

    /// <summary>
    /// Süreç örneğini getirir. Henüz Elasticsearch'e aktarılmamış ya da hiç var olmayan
    /// bir anahtar için null döner (Operate 404).
    /// </summary>
    public async Task<OperateProcessInstance?> GetProcessInstanceAsync(
        long processInstanceKey,
        CancellationToken cancellationToken = default)
    {
        using var response = await SendWithLoginAsync(
            () => new HttpRequestMessage(HttpMethod.Get, $"/v1/process-instances/{processInstanceKey}"),
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        await EnsureSuccessAsync(response, "süreç örneği sorgulama", cancellationToken);

        return await response.Content.ReadFromJsonAsync<OperateProcessInstance>(JsonOptions, cancellationToken);
    }
}

/// <summary>Operate'in döndürdüğü süreç örneği bilgisi.</summary>
public class OperateProcessInstance
{
    public long Key { get; set; }
    public string? BpmnProcessId { get; set; }
    public int ProcessVersion { get; set; }

    /// <summary>ACTIVE, COMPLETED veya CANCELED.</summary>
    public string? State { get; set; }

    public bool Incident { get; set; }
    public string? StartDate { get; set; }
    public string? EndDate { get; set; }
}
