using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Bank.IntegrationTests;

/// <summary>
/// Signs tokens with a local test key. The API's real JWT validation runs unchanged;
/// only the trusted issuer and key are swapped (no "dev auth bypass" in production code).
/// </summary>
public static class TestTokens
{
    public const string Issuer = "https://test-issuer.local";
    public const string Audience = "api://bank-tests";
    public const string Scope = "access_as_user";

    public static readonly SymmetricSecurityKey Key =
        new(Encoding.UTF8.GetBytes("integration-tests-only-signing-key-0123456789"));

    public static string Create(string oid, string name, string scope = Scope) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Expires = DateTime.UtcNow.AddHours(1),
            Claims = new Dictionary<string, object> { ["oid"] = oid, ["name"] = name, ["scp"] = scope },
            SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256),
        });
}
