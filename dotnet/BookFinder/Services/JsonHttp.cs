using System.Net.Http.Headers;
using System.Text.Json;

namespace BookFinder.Services;

/// <summary>Error controlado de una fuente; las demás siguen funcionando.</summary>
public sealed class ProviderException(string message) : Exception(message);

/// <summary>Descarga JSON con reintentos, User-Agent y tiempo de espera por petición.</summary>
public sealed class JsonHttp
{
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "BookFinder/1.0 (+https://github.com/BENDER35/book-finder)");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    public static async Task<JsonDocument> GetAsync(string url, TimeSpan timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        var host = new Uri(url).Host;

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var response = await Client.GetAsync(
                    url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                var status = (int)response.StatusCode;

                if (!response.IsSuccessStatusCode)
                {
                    var hint = status == 429 ? " (¿cuota agotada? usa GOOGLE_BOOKS_API_KEY)" : "";
                    if ((status == 429 || status >= 500) && attempt < 2)
                    {
                        await Task.Delay(500 * (1 << attempt));
                        continue;
                    }
                    throw new ProviderException($"HTTP {status} en {host}{hint}");
                }

                var text = await response.Content.ReadAsStringAsync(cts.Token);
                return JsonDocument.Parse(text);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                if (attempt < 2)
                {
                    await Task.Delay(500 * (1 << attempt));
                    continue;
                }
                throw new ProviderException($"tiempo de espera agotado para {host}");
            }
            catch (HttpRequestException ex)
            {
                if (attempt < 2)
                {
                    await Task.Delay(500 * (1 << attempt));
                    continue;
                }
                throw new ProviderException($"sin conexión con {host}: {ex.Message}");
            }
            catch (JsonException ex)
            {
                throw new ProviderException($"respuesta JSON inválida de {host}: {ex.Message}");
            }
        }
    }
}
