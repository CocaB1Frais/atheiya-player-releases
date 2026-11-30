namespace AtheiyaPlayer.Core.Tests;

public class SsoSessionTests
{
    // Shape observed in docs/spikes/login.md (values invented).
    const string Credentials = """
    {"Servers":[{"DateLastAccessed":1700000000000,"LastConnectionMode":2,"ManualAddress":"https://jellyfin.atheiya.com",
    "manualAddressOnly":true,"Name":"Atheiya","Id":"srv0123","LocalAddress":"http://172.18.0.6:8096",
    "AccessToken":"tok123","UserId":"usr456"}]}
    """;

    [Fact]
    public void TryParse_returns_session_for_valid_credentials_json()
    {
        var s = SsoSession.TryParse(Credentials, "https://jellyfin.atheiya.com", "dev1");

        Assert.Equal(new JellyfinSession("https://jellyfin.atheiya.com", "usr456", "tok123", "dev1"), s);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"Servers":[]}""")]
    [InlineData("""{"Servers":[{"UserId":"usr456"}]}""")]
    public void TryParse_returns_null_for_empty_or_malformed_json(string? json)
    {
        Assert.Null(SsoSession.TryParse(json, "https://jellyfin.atheiya.com", "dev1"));
    }
}
