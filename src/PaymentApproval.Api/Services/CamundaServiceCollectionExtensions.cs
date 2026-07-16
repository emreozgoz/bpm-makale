using System.Net;
using Microsoft.Extensions.Options;

namespace PaymentApproval.Api.Services;

/// <summary>Camunda REST API istemcilerinin DI kaydı.</summary>
public static class CamundaServiceCollectionExtensions
{
    /// <summary>
    /// Tasklist + Operate istemcilerini ve ödeme durumu servisini kaydeder.
    ///
    /// İstemciler neden singleton? Oturum çerezi ve "giriş yapıldı" bilgisi istemci
    /// nesnesinde tutulur; typed client'lar varsayılan olarak transient olduğu için her
    /// HTTP isteğinde yeniden giriş yapmak gerekirdi. Aynı sebeple handler ömrü de
    /// sonsuza alınır — çerez, handler yenilendiğinde kaybolmasın (yerel demo; adres
    /// sabit olduğu için DNS tazeleme sorunu oluşmaz).
    /// </summary>
    public static IServiceCollection AddCamundaClients(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CamundaOptions>(configuration.GetSection(CamundaOptions.SectionName));

        var options = configuration.GetSection(CamundaOptions.SectionName).Get<CamundaOptions>() ?? new CamundaOptions();

        // --- Tasklist: bekleyen onay görevleri ---
        services.AddCookieHttpClient(nameof(TasklistClient), options.TasklistAddress);
        services.AddSingleton(sp => new TasklistClient(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(TasklistClient)),
            sp.GetRequiredService<IOptions<CamundaOptions>>(),
            sp.GetRequiredService<ILogger<TasklistClient>>()));

        // --- Operate: süreç örneğinin durumu ---
        services.AddCookieHttpClient(nameof(OperateClient), options.OperateAddress);
        services.AddSingleton(sp => new OperateClient(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(OperateClient)),
            sp.GetRequiredService<IOptions<CamundaOptions>>(),
            sp.GetRequiredService<ILogger<OperateClient>>()));

        services.AddSingleton<PaymentStatusService>();

        return services;
    }

    /// <summary>Çerezleri saklayan, ömrü sonsuz bir HttpClient tanımlar.</summary>
    private static void AddCookieHttpClient(this IServiceCollection services, string name, string baseAddress)
    {
        services.AddHttpClient(name, client => client.BaseAddress = new Uri(baseAddress))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                // Oturum çerezi burada saklanır ve sonraki isteklerde otomatik gönderilir.
                CookieContainer = new CookieContainer(),
                UseCookies = true
            })
            .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
    }
}
