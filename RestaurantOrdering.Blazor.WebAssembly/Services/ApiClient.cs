using RestaurantOrdering.Shared.DTOs;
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

    public Task<bool> PostNoContentAsync(string path, string? token = null)
        => SendAsync<bool>(HttpMethod.Post, path, null, token, static _ => Task.FromResult(true));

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
                throw new HttpRequestException(await ReadErrorAsync(response), null, response.StatusCode);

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
        catch (NotSupportedException exception)
        {
            throw new HttpRequestException("A szerver válasza nem feldolgozható.", exception);
        }
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.NotFound)
        {
            try
            {
                var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
                var message = error?.Message switch
                {
                    "The table has no open session." => "Az asztal nincs megnyitva.",
                    "The current table session has changed." => "Az asztal munkamenete megváltozott.",
                    "The table cannot be closed because some orders are still pending." => "Az asztalnak még vannak befejezetlen rendelései.",
                    "The menu item has changed. Reload it before editing." => "Az ételtételt időközben módosították. Töltsd be újra.",
                    "The order contains one or more unavailable or deleted menu items." => "A kosárban már nem rendelhető étel szerepel.",
                    "A table with this name already exists." => "Már van ilyen nevű asztal.",
                    "The order cannot transition to this status." => "A rendelés állapota már nem teszi lehetővé ezt a műveletet.",
                    "The table already has an active waiter call." => "Az asztalhoz már tartozik aktív pincérhívás.",
                    "The waiter call is no longer active." => "A pincérhívás már nem aktív.",
                    "A waiter call reason is required." => "Add meg a pincérhívás okát.",
                    "The session is already closed." => "Az asztal munkamenete lezárult.",
                    "A rejection reason is required." => "Az elutasításhoz indoklás szükséges.",
                    "Quantity must be between 1 and 20." => "A mennyiség 1 és 20 közötti lehet.",
                    "The note must not exceed 500 characters." => "A megjegyzés legfeljebb 500 karakter lehet.",
                    _ => null
                };
                if (message is not null) return message;
            }
            catch (JsonException) { return GetErrorMessage(response.StatusCode); }
            catch (NotSupportedException) { return GetErrorMessage(response.StatusCode); }
        }
        return GetErrorMessage(response.StatusCode);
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
