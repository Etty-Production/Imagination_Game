using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Test_LR1.Tests;

public sealed partial class AuthenticationHttpTests : IClassFixture<RiderWebApplicationFactory>
{
    private const string ValidPassword = "Password1!";
    private readonly RiderWebApplicationFactory _factory;

    public AuthenticationHttpTests(RiderWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Home_Unauthenticated_ShowsLoginLanding()
    {
        // Arrange
        using HttpClient client = _factory.CreateHttpsClient();

        // Act
        HttpResponseMessage response = await client.GetAsync("/");
        string html = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("RIDER", html);
        Assert.Contains("Войти", html);
    }

    [Fact]
    public async Task LoginPage_ContainsAntiforgeryToken()
    {
        // Arrange
        using HttpClient client = _factory.CreateHttpsClient();

        // Act
        HttpResponseMessage response = await client.GetAsync("/Registration/Login");
        string html = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(ExtractAntiforgeryToken(html)));
    }

    [Fact]
    public async Task Register_ValidData_CreatesUserAndSignsIn()
    {
        // Arrange
        using HttpClient client = _factory.CreateHttpsClient();
        string userName = UniqueName("register");
        string html = await client.GetStringAsync("/Registration/Register");
        string token = ExtractAntiforgeryToken(html);

        using FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = $"{userName}@example.test",
            ["DisplayName"] = userName,
            ["Password"] = ValidPassword,
            ["ConfirmPassword"] = ValidPassword
        });

        // Act
        HttpResponseMessage registerResponse = await client.PostAsync("/Registration/Register", form);
        HttpResponseMessage homeResponse = await client.GetAsync("/");
        string homeHtml = await homeResponse.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, registerResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, homeResponse.StatusCode);
        Assert.Contains("Трассы", homeHtml);

        using IServiceScope scope = _factory.Services.CreateScope();
        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        Assert.NotNull(await userManager.FindByNameAsync(userName));
    }

    [Fact]
    public async Task Register_InvalidData_ReturnsValidationErrors()
    {
        // Arrange
        using HttpClient client = _factory.CreateHttpsClient();
        string html = await client.GetStringAsync("/Registration/Register");
        string token = ExtractAntiforgeryToken(html);

        using FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = "not-an-email",
            ["DisplayName"] = "",
            ["Password"] = "short",
            ["ConfirmPassword"] = "different"
        });

        // Act
        HttpResponseMessage response = await client.PostAsync("/Registration/Register", form);
        string responseHtml = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Регистрация", responseHtml);
        Assert.DoesNotContain("Трассы", responseHtml);
    }

    [Fact]
    public async Task Login_ValidCredentials_SignsIn()
    {
        // Arrange
        string userName = UniqueName("login");
        await _factory.CreateUserAsync(userName, ValidPassword);
        using HttpClient client = _factory.CreateHttpsClient();
        string html = await client.GetStringAsync("/Registration/Login");
        string token = ExtractAntiforgeryToken(html);

        using FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Name"] = userName,
            ["Password"] = ValidPassword,
            ["RememberMe"] = "false"
        });

        // Act
        HttpResponseMessage loginResponse = await client.PostAsync("/Registration/Login", form);
        HttpResponseMessage homeResponse = await client.GetAsync("/");

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, homeResponse.StatusCode);
        Assert.Contains("Трассы", await homeResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_WrongPassword_ShowsIdentityError()
    {
        // Arrange
        string userName = UniqueName("badlogin");
        await _factory.CreateUserAsync(userName, ValidPassword);
        using HttpClient client = _factory.CreateHttpsClient();
        string html = await client.GetStringAsync("/Registration/Login");
        string token = ExtractAntiforgeryToken(html);

        using FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Name"] = userName,
            ["Password"] = "WrongPassword1!",
            ["RememberMe"] = "false"
        });

        // Act
        HttpResponseMessage response = await client.PostAsync("/Registration/Login", form);
        string homeHtml = await client.GetStringAsync("/");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Войти", homeHtml);
        Assert.DoesNotContain("Трассы", homeHtml);
    }

    [Fact]
    public async Task Register_WeakPassword_IsRejectedByIdentityPolicy()
    {
        // Arrange
        using HttpClient client = _factory.CreateHttpsClient();
        string userName = UniqueName("weak");
        string html = await client.GetStringAsync("/Registration/Register");
        string token = ExtractAntiforgeryToken(html);

        using FormUrlEncodedContent form = new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = $"{userName}@example.test",
            ["DisplayName"] = userName,
            ["Password"] = "password",
            ["ConfirmPassword"] = "password"
        });

        // Act
        HttpResponseMessage response = await client.PostAsync("/Registration/Register", form);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using IServiceScope scope = _factory.Services.CreateScope();
        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        Assert.Null(await userManager.FindByNameAsync(userName));
    }

    [Fact]
    public async Task PrivacyPage_ReturnsContent()
    {
        // Arrange
        using HttpClient client = _factory.CreateHttpsClient();

        // Act
        HttpResponseMessage response = await client.GetAsync("/Home/Privacy");
        string html = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Privacy", html);
    }

    private static string UniqueName(string prefix)
        => $"{prefix}_{Guid.NewGuid():N}"[..20];

    [GeneratedRegex(
        "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
        RegexOptions.CultureInvariant)]
    private static partial Regex AntiforgeryTokenRegex();

    private static string ExtractAntiforgeryToken(string html)
    {
        Match match = AntiforgeryTokenRegex().Match(html);

        if (!match.Success)
        {
            throw new InvalidOperationException("Antiforgery token was not found in the HTML response.");
        }

        return match.Groups[1].Value;
    }
}
