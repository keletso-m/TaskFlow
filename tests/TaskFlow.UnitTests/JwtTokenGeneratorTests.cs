using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TaskFlow.Infrastructure.Auth;

namespace TaskFlow.UnitTests;

public class JwtTokenGeneratorTests
{
    private static readonly JwtOptions Options = new()
    {
        Key = new string('k', 48), Issuer = "TaskFlow", Audience = "TaskFlow.Clients", ExpiryMinutes = 30
    };

    [Fact]
    public void Generate_ContainsUserClaims()
    {
        var id = Guid.NewGuid();
        var (token, _) = new JwtTokenGenerator(Options).Generate(id, "alice@test.com", "Alice");

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);

        Assert.Equal(id.ToString(), jwt.Subject);
        Assert.Equal("alice@test.com", jwt.GetClaim("email").Value);
        Assert.Equal("Alice", jwt.GetClaim("name").Value);
    }

    [Fact]
    public void Generate_ExpiresAfterConfiguredMinutes()
    {
        var (_, expires) = new JwtTokenGenerator(Options).Generate(Guid.NewGuid(), "a@b.com", "A");

        Assert.InRange(expires, DateTime.UtcNow.AddMinutes(29), DateTime.UtcNow.AddMinutes(31));
    }

    [Fact]
    public async Task Token_IsValidWithCorrectKey_AndInvalidWithWrongKey()
    {
        var (token, _) = new JwtTokenGenerator(Options).Generate(Guid.NewGuid(), "a@b.com", "A");
        var handler = new JsonWebTokenHandler();

        TokenValidationParameters Params(string key) => new()
        {
            ValidIssuer = Options.Issuer,
            ValidAudience = Options.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key))
        };

        Assert.True((await handler.ValidateTokenAsync(token, Params(Options.Key))).IsValid);
        Assert.False((await handler.ValidateTokenAsync(token, Params(new string('x', 48)))).IsValid);
    }
}
