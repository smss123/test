using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace WebApplication2.Controllers;
public class LoginTokenResponse
{
    public string Token { get; set; } = string.Empty;
}
[ApiController]
[Route("api/[controller]")]
public class UserController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly IMemoryCache _memoryCache;
    private static readonly string CacheKey = "ForecastData";
    private readonly HttpClient _httpClient;
    private readonly IHttpClientFactory _clientFactory;
    public UserController(IConfiguration configuration, IMemoryCache memoryCache, HttpClient httpClient, IHttpClientFactory clientFactory)
    {
        _configuration = configuration;
        _memoryCache = memoryCache;
        _httpClient = httpClient;
        _clientFactory = clientFactory;
        _httpClient.BaseAddress = new Uri("https://google.com");
       // _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }
    public string ApiData { get; private set; } = string.Empty;
    public string ErrorMessage { get; private set; } = string.Empty;
    [HttpGet("get-data")]
    [Authorize] 
     public async Task<IActionResult> OnGetAsync()
    {
        // 2. Create the HttpClient instance from the factory pool
        var client = _clientFactory.CreateClient();
        client.BaseAddress = new Uri("http://localhost:5027/");

        try
        {
            // 3. Authenticate and retrieve the raw JWT token string
            string loginUrl = "api/User/login?username=admin&password=password";
            var loginResponse = await client.GetAsync(loginUrl);

            if (!loginResponse.IsSuccessStatusCode)
            {
                ErrorMessage = $"Login failed: {loginResponse.StatusCode}";
               return Ok(ErrorMessage);
            }

            // Deserialize the response object to read the token
            var authResult = await loginResponse.Content.ReadFromJsonAsync<LoginTokenResponse>();
            if (authResult == null || string.IsNullOrEmpty(authResult.Token))
            {
                ErrorMessage = "Token payload returned empty.";
                return Ok(ErrorMessage);
            }

            // 4. Create the secure data request message
            using var request = new HttpRequestMessage(HttpMethod.Delete, "api/User/clear-cache");
            
            // Attach your Bearer authentication token directly to this specific request header
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", authResult.Token);

            // 5. Send the authorized request to your endpoint
            using var response = await client.SendAsync(request);
            
            if (response.IsSuccessStatusCode)
            {
                // Save the raw JSON data to render inside the cshtml markup
                ApiData = await response.Content.ReadAsStringAsync();
                return Ok(ApiData);
            }
            else
            {
                ErrorMessage = $"Data fetch failed: {response.StatusCode}";
                return Ok(ErrorMessage);
                
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"An error occurred: {ex.Message}";
            return Ok(ErrorMessage);
        }

      
    }




[HttpDelete("clear-cache")]
    [Authorize] // Endpoint to manually clear/evict cached items
    public IActionResult ClearCache()
    {
        _memoryCache.Remove(CacheKey);
        return Ok("Cache cleared successfully.");
    }
    // 1. PROTECTED ENDPOINT
    [HttpGet("index")]
    [Authorize]
    public async Task<IActionResult> Index()
    {
        var response = await _httpClient.GetAsync("/search?q=test");
        response.EnsureSuccessStatusCode();

       // var result = await response.Content.ReadFromJsonAsync<LoginResult>();
       await response.Content.ReadAsStringAsync().ContinueWith(contentTask =>
       {
           if (contentTask.IsCompletedSuccessfully)
           {
               var content = contentTask.Result;
               Debug.WriteLine("HTTP Response Content:");
               Debug.WriteLine(content);
           }
           else
           {
               Debug.WriteLine("Failed to read HTTP response content.");
           }
       });
        // GetOrCreateAsync checks if the key exists. If not, it executes the factory logic.
        var data = await _memoryCache.GetOrCreateAsync(CacheKey, entry =>
        {
            // 1. Set cache expiration rules
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5); // Hard expiration
            entry.SlidingExpiration = TimeSpan.FromMinutes(2); // Resets if accessed within 2 mins
            
            
            
            // 2. Simulate heavy database or third-party API processing
            var freshData = new
            {
                Message = "This is heavy database data!",
                Timestamp = DateTime.UtcNow,
                RandomValue = Random.Shared.Next(1, 100)
            };

            return Task.FromResult(freshData);
        });
        return Ok("Hello, World!"+data.ToString());
    }

    // 2. LOGIN ENDPOINT (Accepts username and password straight inside the action)
    [HttpGet("login")]
    public IActionResult Login([FromQuery] string username, [FromQuery] string password)
    {
        // Credentials are evaluated directly inside the action execution context
        if (username == "admin" && password == "password")
        {
            var token = GenerateToken(username);
            return Ok(new { Token = token });
        }

        return Unauthorized(new { message = "用户名或密码错误" });
    }

    // 3. JWT TOKEN GENERATION HELPER
    [NonAction]
    public string GenerateToken(string username)
    {
        var handler = new JsonWebTokenHandler();
        var key = Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!);
        
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Name, username)
            }),
            Issuer = _configuration["Jwt:Issuer"],
            Audience = _configuration["Jwt:Audience"],
            Expires = DateTime.UtcNow.AddHours(1),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(key), 
                SecurityAlgorithms.HmacSha256Signature
            )
        };
        
        return handler.CreateToken(tokenDescriptor);
    }
}
