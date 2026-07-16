using System.Text.Json;

namespace PaymentApproval.Api.Services;

/// <summary>
/// Tasklist değişkenlerini okumak için yardımcılar.
///
/// Tasklist değişken değerlerini <b>ham JSON metni</b> olarak döndürür:
/// sayı → "5000", metin → "\"C2\"" (tırnaklar dahil), boolean → "true".
/// Bu yüzden değeri kullanmadan önce JSON olarak çözmek gerekir.
/// </summary>
public static class TasklistVariableExtensions
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Değişkeni istenen tipe çözer; yoksa/çözülemezse default döner.</summary>
    public static T? GetValue<T>(this IEnumerable<TasklistVariable> variables, string name)
    {
        var raw = variables.FirstOrDefault(v => v.Name == name)?.Value;

        if (string.IsNullOrWhiteSpace(raw) || raw == "null")
            return default;

        try
        {
            return JsonSerializer.Deserialize<T>(raw, JsonOptions);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    /// <summary>C# değerini Tasklist'in beklediği JSON metnine çevirir.</summary>
    public static string ToJsonValue<T>(T value) => JsonSerializer.Serialize(value, JsonOptions);
}
