using System.Security.Cryptography;
using System.Text;

namespace webhook_service.src.Services;

/// <summary>
/// Xác thực chữ ký HMAC-SHA256 từ Facebook để đảm bảo request hợp lệ.
/// Facebook gửi header X-Hub-Signature-256: sha256=&lt;hex&gt;
/// </summary>
public interface ISignatureVerifier
{
    bool Verify(string payload, string signature);
}

public class FacebookSignatureVerifier : ISignatureVerifier
{
    private readonly string _appSecret;

    public FacebookSignatureVerifier(IConfiguration config)
    {
        _appSecret = config["Facebook:AppSecret"] ?? string.Empty;
    }

    public bool Verify(string payload, string signature)
    {
        if (string.IsNullOrEmpty(_appSecret)) return true; // skip in dev if not configured

        if (!signature.StartsWith("sha256=")) return false;

        var expectedHash = signature["sha256=".Length..];
        var keyBytes = Encoding.UTF8.GetBytes(_appSecret);
        var payloadBytes = Encoding.UTF8.GetBytes(payload);

        using var hmac = new HMACSHA256(keyBytes);
        var hash = hmac.ComputeHash(payloadBytes);
        var computedHash = Convert.ToHexStringLower(hash);

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(computedHash),
            Encoding.UTF8.GetBytes(expectedHash));
    }
}
