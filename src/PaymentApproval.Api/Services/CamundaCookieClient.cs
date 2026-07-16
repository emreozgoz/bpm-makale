using System.Net;
using System.Text.Json;

namespace PaymentApproval.Api.Services;

/// <summary>
/// Tasklist ve Operate REST API'lerinin ortak tabanı.
///
/// Her iki bileşen de yerel kurulumda aynı çerez tabanlı girişi kullanır:
/// POST /api/login?username=...&amp;password=... çağrısı bir oturum çerezi döndürür,
/// sonraki isteklerde bu çerez gönderilir. (docker-compose'ta ilgili bileşenin
/// CSRFPREVENTIONENABLED=false olması gerekir.)
/// </summary>
public abstract class CamundaCookieClient
{
    protected static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly SemaphoreSlim _loginLock = new(1, 1);
    private readonly string _username;
    private readonly string _password;
    private bool _loggedIn;

    protected CamundaCookieClient(HttpClient http, CamundaOptions options, ILogger logger)
    {
        Http = http;
        Logger = logger;
        _username = options.Username;
        _password = options.Password;
    }

    protected HttpClient Http { get; }

    protected ILogger Logger { get; }

    /// <summary>Günlüklerde görünecek bileşen adı (Tasklist / Operate).</summary>
    protected abstract string ComponentName { get; }

    /// <summary>
    /// İsteği gönderir; oturum yoksa veya süresi dolmuşsa (401/403) giriş yapıp bir kez daha dener.
    /// HttpRequestMessage tekrar gönderilemediği için istek bir fabrika ile üretilir.
    /// </summary>
    protected async Task<HttpResponseMessage> SendWithLoginAsync(
        Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        if (!_loggedIn)
            await LoginAsync(cancellationToken);

        var response = await Http.SendAsync(requestFactory(), cancellationToken);

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            Logger.LogInformation("[{Component}] Oturum geçersiz, yeniden giriş yapılıyor.", ComponentName);
            response.Dispose();
            _loggedIn = false;
            await LoginAsync(cancellationToken);
            response = await Http.SendAsync(requestFactory(), cancellationToken);
        }

        return response;
    }

    /// <summary>Çerez tabanlı oturum açar; çerez HttpClient'in CookieContainer'ında saklanır.</summary>
    private async Task LoginAsync(CancellationToken cancellationToken)
    {
        await _loginLock.WaitAsync(cancellationToken);
        try
        {
            if (_loggedIn)
                return;

            // Kimlik bilgileri form gövdesinde gönderilir (URL'de taşınmaz).
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["username"] = _username,
                ["password"] = _password
            });

            using var response = await Http.PostAsync("/api/login", content, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new CamundaApiException(
                    $"{ComponentName} girişi başarısız ({(int)response.StatusCode}). " +
                    $"Adres: {Http.BaseAddress}. Yanıt: {body}");
            }

            _loggedIn = true;
            Logger.LogInformation(
                "[{Component}] Giriş yapıldı: {User}@{Address}", ComponentName, _username, Http.BaseAddress);
        }
        finally
        {
            _loginLock.Release();
        }
    }

    protected async Task EnsureSuccessAsync(
        HttpResponseMessage response, string operation, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new CamundaApiException($"{ComponentName} {operation} hatası ({(int)response.StatusCode}): {body}");
    }
}

/// <summary>Camunda REST API çağrılarında oluşan hatalar.</summary>
public class CamundaApiException : Exception
{
    public CamundaApiException(string message) : base(message) { }
}
