
namespace PatientDoctor.Infrastructure.Repositories.GoogleLogin;
public class GoogleLoginRepository : IGoogleTokenValidator
{
    private readonly IConfiguration _config;

    public GoogleLoginRepository(IConfiguration config)
    {
        _config = config;
    }
    public async Task<GoogleJsonWebSignature.Payload?> ValidateAsync(string idToken)
    {
        var settings = new GoogleJsonWebSignature.ValidationSettings
        {
            Audience = new[] { _config["GoogleAuth:ClientId"] }
        };
        try
        {
            return await GoogleJsonWebSignature.ValidateAsync(idToken, settings);
        }
        catch (InvalidJwtException)
        {
            // Malformed / expired / wrong-audience token: a client error, not a server fault.
            // The handler turns null into 401 Unauthorized.
            return null;
        }
        catch (Newtonsoft.Json.JsonException)
        {
            // Token is not valid base64 / JSON (garbage input) - same treatment.
            return null;
        }
    }
}

