using WebhookFortress.Models;

namespace WebhookFortress.Abstractions;

public interface ISignatureValidator
{

    bool ValidateSignature(WebhookRequest webhookRequest, string secret, string signatureHeader);

    string AlgorithmName { get; }
}

public class HmacSha256SignatureValidator : ISignatureValidator
{
    public string AlgorithmName => "sha256";

    public bool ValidateSignature(WebhookRequest webhookRequest, string secret, string signatureHeader)
    {
        if (string.IsNullOrEmpty(signatureHeader) || string.IsNullOrEmpty(secret))
        {
            return false;
        }

        try
        {
            var expectedSignature = signatureHeader.ToLowerInvariant();

            if (expectedSignature.StartsWith("sha256="))
            {
                expectedSignature = expectedSignature.Substring(7);
            }

            using var hmac = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes(secret));
            var computedHash = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(webhookRequest.Body));
            var computedSignature = Convert.ToHexString(computedHash).ToLowerInvariant();

            return CryptographicEquals(expectedSignature, computedSignature);
        }
        catch
        {
            return false;
        }
    }

 
    private static bool CryptographicEquals(string a, string b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        var result = 0;
        for (int i = 0; i < a.Length; i++)
        {
            result |= a[i] ^ b[i];
        }

        return result == 0;
    }
}