using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace PaymentApproval.Api.Services;

/// <summary>
/// Camunda Tasklist REST API (v1) istemcisi.
///
/// Neden gerekli? Zeebe çalışma zamanında sorgulanabilen bir veritabanı değildir;
/// bekleyen user task'ler Elasticsearch'e aktarılır ve Tasklist API'si üzerinden okunur.
/// Bu sınıf sayesinde Tasklist arayüzüne girmeden kendi ekranımızdan onay listesini
/// gösterip görevi tamamlayabiliriz.
/// </summary>
public class TasklistClient : CamundaCookieClient
{
    /// <summary>BPMN'deki manuel onay user task'inin id'si.</summary>
    public const string ManualApprovalTaskId = "Activity_manual";

    private readonly CamundaOptions _options;

    public TasklistClient(HttpClient http, IOptions<CamundaOptions> options, ILogger<TasklistClient> logger)
        : base(http, options.Value, logger)
    {
        _options = options.Value;
    }

    protected override string ComponentName => "Tasklist";

    /// <summary>Manuel onay görevlerini arar.</summary>
    /// <param name="state">CREATED (bekleyen), COMPLETED (tamamlanmış) veya null (hepsi).</param>
    /// <param name="processInstanceKey">Yalnızca tek bir süreç örneğinin görevleri.</param>
    public async Task<List<TasklistTask>> SearchApprovalTasksAsync(
        string? state = null,
        string? processInstanceKey = null,
        CancellationToken cancellationToken = default)
    {
        var request = new TaskSearchRequest
        {
            State = state,
            TaskDefinitionId = ManualApprovalTaskId,
            ProcessInstanceKey = processInstanceKey,
            // Onay ekranında göstereceğimiz süreç değişkenleri.
            IncludeVariables =
            {
                new IncludeVariable("amount"),
                new IncludeVariable("customerId"),
                new IncludeVariable("approved"),
                new IncludeVariable("decisionReason")
            }
        };

        using var response = await SendWithLoginAsync(
            () => new HttpRequestMessage(HttpMethod.Post, "/v1/tasks/search")
            {
                Content = JsonContent.Create(request, options: JsonOptions)
            },
            cancellationToken);

        await EnsureSuccessAsync(response, "görev arama", cancellationToken);

        var tasks = await response.Content.ReadFromJsonAsync<List<TasklistTask>>(JsonOptions, cancellationToken);
        return tasks ?? new List<TasklistTask>();
    }

    /// <summary>Tek bir görevi getirir; yoksa null döner.</summary>
    public async Task<TasklistTask?> GetTaskAsync(string taskId, CancellationToken cancellationToken = default)
    {
        using var response = await SendWithLoginAsync(
            () => new HttpRequestMessage(HttpMethod.Get, $"/v1/tasks/{taskId}"),
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        await EnsureSuccessAsync(response, "görev sorgulama", cancellationToken);

        return await response.Content.ReadFromJsonAsync<TasklistTask>(JsonOptions, cancellationToken);
    }

    /// <summary>
    /// Görevi tamamlar. Tasklist bir görevi yalnızca giriş yapmış kullanıcıya
    /// atanmışsa tamamlattığı için önce atama (assign) yapılır.
    /// </summary>
    /// <exception cref="TaskNoLongerPendingException">
    /// Görev artık beklemiyorsa (ör. başka bir onaylayan aynı anda karar verdiyse).
    /// </exception>
    public async Task CompleteTaskAsync(
        string taskId,
        IEnumerable<TasklistVariableInput> variables,
        CancellationToken cancellationToken = default)
    {
        await AssignTaskAsync(taskId, cancellationToken);

        using var response = await SendWithLoginAsync(
            () => new HttpRequestMessage(HttpMethod.Patch, $"/v1/tasks/{taskId}/complete")
            {
                Content = JsonContent.Create(new { variables }, options: JsonOptions)
            },
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            // Aynı görev iki kez tamamlanmaya çalışıldığında (iki onaylayan, çift tık,
            // eski liste) Tasklist genel bir 500 döndürür. Hatayı olduğu gibi yansıtmak
            // yerine görevin gerçekten hâlâ bekleyip beklemediğine bakıp anlamlı bir
            // sonuç üretiriz.
            var task = await GetTaskAsync(taskId, cancellationToken);
            if (task is null || task.TaskState != "CREATED")
                throw new TaskNoLongerPendingException(taskId, task?.TaskState);

            await EnsureSuccessAsync(response, "görev tamamlama", cancellationToken);
        }

        Logger.LogInformation("[Tasklist] Görev tamamlandı. taskId={TaskId}", taskId);
    }

    /// <summary>
    /// Görevi yapılandırmadaki kullanıcıya atar. Görev Tasklist arayüzünden zaten
    /// atanmışsa atama hata dönebilir; bu durumda akışı kesmeyip tamamlamayı deneriz
    /// (görev başkasındaysa asıl hatayı complete çağrısı net biçimde bildirir).
    /// </summary>
    private async Task AssignTaskAsync(string taskId, CancellationToken cancellationToken)
    {
        using var response = await SendWithLoginAsync(
            () => new HttpRequestMessage(HttpMethod.Patch, $"/v1/tasks/{taskId}/assign")
            {
                Content = JsonContent.Create(
                    new { assignee = _options.Assignee, allowOverrideAssignment = true },
                    options: JsonOptions)
            },
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            Logger.LogWarning(
                "[Tasklist] Görev {TaskId} atanamadı ({Status}), tamamlama yine de denenecek: {Body}",
                taskId, (int)response.StatusCode, body);
            return;
        }

        Logger.LogInformation(
            "[Tasklist] Görev {TaskId} kullanıcıya atandı: {Assignee}", taskId, _options.Assignee);
    }
}

/// <summary>
/// Görev artık onay beklemiyor: başka bir onaylayan aynı anda karar vermiş,
/// görev Tasklist arayüzünden tamamlanmış ya da süreç iptal edilmiş olabilir.
/// </summary>
public class TaskNoLongerPendingException : Exception
{
    public TaskNoLongerPendingException(string taskId, string? taskState)
        : base($"Görev artık onay beklemiyor (taskId={taskId}, durum={taskState ?? "bulunamadı"}). " +
               "Bu ödeme için başka bir onaylayan karar vermiş olabilir.")
    {
        TaskId = taskId;
        TaskState = taskState;
    }

    public string TaskId { get; }

    public string? TaskState { get; }
}
