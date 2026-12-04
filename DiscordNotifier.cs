using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace KeyboardMouseLocker;

/// <summary>Discord Webhook への送信。Slack と同じ文面を content に入れる。</summary>
public sealed class DiscordNotifier
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly string _webhookUrl;

    public DiscordNotifier(string webhookUrl)
    {
        _webhookUrl = webhookUrl ?? string.Empty;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_webhookUrl);

    public async Task<(bool Ok, string Detail)> SendAsync(string text)
    {
        if (!IsConfigured)
        {
            return (false, "Webhook URLが未設定です");
        }

        try
        {
            // Discord は text ではなく content を使う
            string json = JsonSerializer.Serialize(new { content = text });
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using HttpResponseMessage response = await Http.PostAsync(_webhookUrl, content).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return (true, $"HTTP {(int)response.StatusCode}");
            }

            return (false, $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}");
        }
        catch (TaskCanceledException ex)
        {
            return (false, "タイムアウト: " + ex.Message);
        }
        catch (HttpRequestException ex)
        {
            return (false, "通信エラー: " + ex.Message);
        }
        catch (Exception ex)
        {
            return (false, "送信エラー: " + ex.Message);
        }
    }
}
