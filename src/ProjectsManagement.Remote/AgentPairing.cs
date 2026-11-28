using System.Net;
using System.Net.Http.Json;

namespace ProjectsManagement.Remote;

/// <summary>The pairing code was wrong, expired or used too many times.</summary>
public sealed class PairingRejectedException() : Exception("The pairing code was not accepted.");

public sealed record PairingResult(string MachineName, string CertificateThumbprint, string Token);

/// <summary>Client side of pairing: exchanges the code shown on the other computer for an access token.</summary>
public static class AgentPairing
{
    /// <remarks>
    /// The agent's self-signed certificate is accepted here without checks and its fingerprint is
    /// remembered ("trust on first use"). From then on only that certificate is accepted.
    /// Pair on a network you trust.
    /// </remarks>
    public static async Task<PairingResult> PairAsync(Uri baseUrl, string code, string deviceName)
    {
        string? thumbprint = null;
        using var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, certificate, _, _) =>
            {
                thumbprint = certificate is null ? null : AgentProtocol.Thumbprint(certificate);
                return certificate is not null;
            },
        };
        using var http = new HttpClient(handler) { BaseAddress = baseUrl, Timeout = TimeSpan.FromSeconds(10) };

        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync("api/pair", new PairRequest(code, deviceName), AgentProtocol.JsonOptions);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new MachineUnreachableException(baseUrl.Host, ex);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                throw new PairingRejectedException();
            }

            response.EnsureSuccessStatusCode();
            var pairing = (await response.Content.ReadFromJsonAsync<PairResponse>(AgentProtocol.JsonOptions))!;
            return new PairingResult(pairing.MachineName, thumbprint!, pairing.Token);
        }
    }
}
