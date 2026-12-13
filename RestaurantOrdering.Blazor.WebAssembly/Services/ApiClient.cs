using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace RestaurantOrdering.Blazor.WebAssembly.Services;

public class ApiClient(HttpClient httpClient)
{
    public Task<T> GetAsync<T>(string path, string? token = null)
        => SendAsync<T>(HttpMethod.Get, path, null, token);

    public Task<T> PostAsync<T>(string path, object? body, string? token = null)
        => SendAsync<T>(HttpMethod.Post, path, body, token);

    public Task<T> PutAsync<T>(string path, object body, string? token = null)
        => SendAsync<T>(HttpMethod.Put, path, body, token);

    public Task<T> PatchAsync<T>(string path, object body, string? token = null)
        => SendAsync<T>(HttpMethod.Patch, path, body, token);

    public Task<bool> DeleteAsync(string path, string? token = null)
        => SendAsync<bool>(HttpMethod.Delete, path, null, token, static _ => Task.FromResult(true));

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, string? token,
        Func<HttpResponseMessage, Task<T>>? readResponse = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        try
        {
            using var response = await httpClient.SendAsync(request);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(GetErrorMessage(response.StatusCode), null, response.StatusCode);

            if (readResponse is not null)
                return await readResponse(response);

            var result = await response.Content.ReadFromJsonAsync<T>();
            return result is null
                ? throw new HttpRequestException("A szerver üres választ adott.")
                : result;
        }
        catch (HttpRequestException exception) when (exception.StatusCode is null)
        {
            throw new HttpRequestException("A szerver nem érhető el, vagy nem adott megfelelő választ.", exception);
        }
        catch (TaskCanceledException exception)
        {
            throw new HttpRequestException("A szerver nem válaszolt időben.", exception);
        }
        catch (JsonException exception)
        {
            throw new HttpRequestException("A szerver válasza nem feldolgozható.", exception);
        }
    }

    private static string GetErrorMessage(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.BadRequest => "A megadott adatok érvénytelenek.",
        HttpStatusCode.Unauthorized => "A bejelentkezés sikertelen, vagy a munkamenet lejárt.",
        HttpStatusCode.Forbidden => "Nincs jogosultságod ehhez a művelethez.",
        HttpStatusCode.NotFound => "A keresett adat nem található.",
        HttpStatusCode.Conflict => "A művelet a jelenlegi állapotban nem hajtható végre.",
        _ => "A szerver hibát jelzett. Próbáld újra később."
    };
}
