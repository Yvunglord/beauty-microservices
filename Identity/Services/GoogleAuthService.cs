using Identity.Models;
using Identity.Models.Responses;
using Identity.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using System.Text.Json;

namespace Identity.Services
{
    public class GoogleAuthService : IExternalAuthService
    {
        private readonly HttpClient _httpClient;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITokenService _tokenService;
        private readonly IConfiguration _config;

        public GoogleAuthService(HttpClient httpClient,
            UserManager<ApplicationUser> userManager,
            ITokenService tokenService, IConfiguration config)
        {
            _httpClient = httpClient;
            _userManager = userManager;
            _tokenService = tokenService;
            _config = config;
        }

        public async Task<AuthResponse?> AuthenticateGoogleAsync(string token, string ipAddress)
        {
            var validationResult = await ValidateGoogleToken(token);
            if (validationResult == null) return null;

            var user = await _userManager.FindByEmailAsync(validationResult.Email);
            if (user == null)
            {
                user = new ApplicationUser
                {
                    Email = validationResult.Email,
                    UserName = validationResult.Email,
                    FirstName = validationResult.GivenName,
                    LastName = validationResult.FamilyName,
                    GoogleId = validationResult.Sub,
                    PictureUrl = validationResult.Picture,
                    EmailConfirmed = true
                };

                var result = await _userManager.CreateAsync(user);
                if (!result.Succeeded) return null;
            }
            else if (user.GoogleId == null)
            {
                user.GoogleId = validationResult.Sub;
                await _userManager.UpdateAsync(user);
            }

            return await _tokenService.GenerateAuthResponseAsync(user, ipAddress);
        }

        private async Task<GoogleTokenValidationResult?> ValidateGoogleToken(string token)
        {
            try
            {
                var response = await _httpClient.GetAsync($"https://www.googleapis.com/oauth2/v3/tokeninfo?id_token={token}");
                if (!response.IsSuccessStatusCode) return null;

                var content = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<GoogleTokenValidationResult>(content);

                var clientId = _config["Google:ClientId"];
                if (result?.Aud != clientId) return null;

                return result;
            }
            catch
            {
                return null;
            }
        }

        private class GoogleTokenValidationResult
        {
            public string Sub { get; set; } = string.Empty;
            public string Email { get; set; } = string.Empty;
            public bool EmailVerified { get; set; }
            public string GivenName { get; set; } = string.Empty;
            public string FamilyName { get; set; } = string.Empty;
            public string Picture { get; set; } = string.Empty;
            public string Aud { get; set; } = string.Empty;
        }
    }
}
