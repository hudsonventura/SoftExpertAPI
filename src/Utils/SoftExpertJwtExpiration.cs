using System;
using System.Text;
using System.Text.Json;

namespace SoftExpertAPI;

internal static class SoftExpertJwtExpiration
{
    /// <summary>
    /// Obtém a expiração do payload JWT (claim <c>exp</c>, Unix timestamp em segundos).
    /// </summary>
    public static DateTime? TryGetExpirationLocal(string jwt)
    {
        if (string.IsNullOrWhiteSpace(jwt))
        {
            return null;
        }

        ReadOnlySpan<char> token = jwt.AsSpan().Trim();
        int firstDot = token.IndexOf('.');
        int secondDot = firstDot < 0 ? -1 : token.Slice(firstDot + 1).IndexOf('.');
        if (firstDot < 0 || secondDot < 0)
        {
            return null;
        }

        ReadOnlySpan<char> payloadSegment = token.Slice(firstDot + 1, secondDot);
        if (payloadSegment.IsEmpty)
        {
            return null;
        }

        string base64 = payloadSegment.ToString().Replace('-', '+').Replace('_', '/');
        switch (base64.Length % 4)
        {
            case 2: base64 += "=="; break;
            case 3: base64 += "="; break;
        }

        try
        {
            byte[] payloadBytes = Convert.FromBase64String(base64);
            using JsonDocument document = JsonDocument.Parse(payloadBytes);
            if (!document.RootElement.TryGetProperty("exp", out JsonElement expElement))
            {
                return null;
            }

            long expSeconds = expElement.ValueKind switch
            {
                JsonValueKind.Number => expElement.GetInt64(),
                JsonValueKind.String when long.TryParse(expElement.GetString(), out long parsed) => parsed,
                _ => 0,
            };

            if (expSeconds <= 0)
            {
                return null;
            }

            return DateTimeOffset.FromUnixTimeSeconds(expSeconds).LocalDateTime;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}