using Identity.Filters;
using Identity.Models;
using Identity.Models.Requests;
using Identity.Services;
using Identity.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Tokens.Experimental;
using System.IdentityModel.Tokens.Jwt;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text;

namespace Identity.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ITokenService _tokenService;
        private readonly IExternalAuthService _externalAuthService;
        private readonly IRefreshTokenService _refreshTokenService;
        private readonly IEmailVerificationService _emailVerificationService;
        private readonly IPasswordResetService _passwordResetService;
        private readonly IRateLimitService _rateLimitService;
        private readonly IConfiguration _config;
        private readonly ILogger<AuthController> _logger;

        public AuthController(UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ITokenService tokenService, IExternalAuthService externalAuthService,
            IRefreshTokenService refreshTokenService, IConfiguration config,
            IEmailVerificationService emailVerificationService, ILogger<AuthController> logger,
            IPasswordResetService passwordResetService, IRateLimitService rateLimitService)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _tokenService = tokenService;
            _externalAuthService = externalAuthService;
            _refreshTokenService = refreshTokenService;
            _config = config;
            _emailVerificationService = emailVerificationService;
            _logger = logger;
            _passwordResetService = passwordResetService;
            _rateLimitService = rateLimitService;
        }

        [HttpPost("register")]
        [RateLimit(Scope = "register", MaxRequests = 3, TimeWindowMinutes = 60)]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            if (request.Password != request.ConfirmPassword)
                return BadRequest("Passwords don't match");

            var user = new ApplicationUser
            {
                UserName = request.Email,
                Email = request.Email,
                FirstName = request.FirstName,
                LastName = request.LastName,
                EmailConfirmed = false
            };

            var result = await _userManager.CreateAsync(user, request.Password);

            if (!result.Succeeded)
                return BadRequest(result.Errors);

            var emailResult = await _emailVerificationService.GenerateVerificationTokenAsync(user.Email!);

            if (!emailResult.Success)
                _logger.LogWarning("Failed to send verification email for {Email}: {Message}",
                    user.Email, emailResult.Message);

            return Ok(new
            {
                Message = "User registered successfully. Please check your email for verification instructions.",
                VerificationEmailSent = emailResult.Success
            });
        }

        [HttpPost("login")]
        [ServiceFilter(typeof(LoginRateLimitFilter))]
        public async Task<IActionResult> Login([FromBody] AuthRequest request)
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
                return Unauthorized("Invalid credentials");

            var result = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);

            if (!result.Succeeded)
            {
                if (result.IsLockedOut)
                {
                    _logger.LogWarning("Account locked out for {Email}", request.Email);
                    return Unauthorized("Account temporarily locked due to too many failed attempts.");
                }

                await _rateLimitService.RecordFailedLoginAttemptAsync(request.Email, GetIpAddress());
                var remainingAttempts = await _rateLimitService.GetRemainingAttemptsAsync(request.Email);

                return Unauthorized(new
                {
                    Message = "Invalid credentials",
                    RemainingAttempts = remainingAttempts
                });
            }

            await _rateLimitService.RecordSuccessfulLoginAsync(request.Email);

            var authResponse = await _tokenService.GenerateAuthResponseAsync(user, GetIpAddress());
            return Ok(authResponse);
        }

        [HttpPost("google")]
        public async Task<IActionResult> GoogleLogin([FromBody] GoogleAuthRequest request)
        {
            var authResponse = await _externalAuthService.AuthenticateGoogleAsync(request.Token, GetIpAddress());

            if (authResponse == null)
                return Unauthorized("Invalid Google token");

            return Ok(authResponse);
        }

        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequest request)
        {
            try
            {
                var principal = GetPrincipalFromExpiredToken(request.AccessToken);
                var userId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (string.IsNullOrEmpty(userId))
                    return BadRequest("Invalid token");

                var user = await _userManager.FindByIdAsync(userId);
                if (user == null)
                    return BadRequest("User not found");

                var refreshToken = await _refreshTokenService.GetValidRefreshTokenAsync(request.RefreshToken, userId);
                if (refreshToken == null)
                    return BadRequest("Invalid refresh token");

                await _refreshTokenService.RevokeRefreshTokenAsync(refreshToken, reason: "used_for_refresh");

                var newAuthResponse = await _tokenService.GenerateAuthResponseAsync(user, GetIpAddress());

                return Ok(newAuthResponse);
            }
            catch (SecurityTokenException)
            {
                return BadRequest("Invalid token");
            }
        }

        [HttpPost("revoke")]
        public async Task<IActionResult> Revoke([FromBody] RevokeTokenRequest request)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var refreshToken = await _refreshTokenService.GetValidRefreshTokenAsync(request.RefreshToken, userId);
            if (refreshToken != null)
            {
                await _refreshTokenService.RevokeRefreshTokenAsync(refreshToken, reason: "user_revoked");
            }

            return Ok(new { Message = "Token revoked successfully" });
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!string.IsNullOrEmpty(userId))
            {
                await _refreshTokenService.RevokeAllRefreshTokensForUserAsync(userId, "logout");
            }

            await _signInManager.SignOutAsync();
            return Ok(new { Message = "Logged out successfully" });
        }

        [HttpPost("logout-all")]
        public async Task<IActionResult> LogoutAll()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!string.IsNullOrEmpty(userId))
            {
                await _refreshTokenService.RevokeAllRefreshTokensForUserAsync(userId, "logout_all");
            }

            await _signInManager.SignOutAsync();
            return Ok(new { Message = "Logged out from all devices successfully" });
        }

        [HttpPost("send-verification-email")]
        public async Task<IActionResult> SendVerificationEmail([FromBody] EmailVerificationRequest request)
        {
            var result = await _emailVerificationService.GenerateVerificationTokenAsync(request.Email);
            if (!result.Success)
                return BadRequest(result.Message);

            return Ok(result.Message);
        }

        [HttpPost("verify-email")]
        [RateLimit(Scope = "email_verification", MaxRequests = 5, TimeWindowMinutes = 60)]
        public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request)
        {
            var result = await _emailVerificationService.VerifyEmailAsync(request.Email, request.Token);

            if (!result.Success)
                return BadRequest(result.Message);

            return Ok(new { Message = result.Message, EmailConfirmed = result.EmailConfirmed });
        }

        [HttpPost("resend-verification-email")]
        public async Task<IActionResult> ResendVerificationEmail([FromBody] EmailVerificationRequest request)
        {
            var result = await _emailVerificationService.ResendVerificationEmailAsync(request.Email);

            if (!result.Success)
                return BadRequest(result.Message);

            return Ok(result.Message);
        }

        [HttpGet("check-email-verified/{email}")]
        public async Task<IActionResult> CheckEmailVerified(string email)
        { 
            var isVerified = await _emailVerificationService.IsEmailVerifiedAsync(email);
            return Ok(new { IsVerified = isVerified });
        }

        [HttpPost("forgot-password")]
        [RateLimit(Scope = "password_reset", MaxRequests = 3, TimeWindowMinutes = 60)]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            var result = await _passwordResetService.ForgotPasswordAsync(request.Email);

            if (!result.Success)
                return BadRequest(new { Message = result.Message });

            return Ok(new { Message = result.Message });
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            if (request.NewPassword != request.ConfirmPassword)
                return BadRequest("Passwords do not match");

            var result = await _passwordResetService.ResetPasswordAsync(
                request.Email,
                request.Token,
                request.NewPassword);

            if (!result.Success)
                return BadRequest(new { Message = result.Message });

            return Ok(new { Message = result.Message });
        }

        [HttpPost("change-password")]
        [Authorize]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            if (request.NewPassword != request.ConfirmPassword)
                return BadRequest("Passwords do not match");

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _passwordResetService.ChangePasswordAsync(
                userId,
                request.CurrentPassword,
                request.NewPassword);

            if (!result.Success)
                return BadRequest(new { Message = result.Message });

            return Ok(new { Message = result.Message });
        }

        [HttpGet("can-reset-password/{email}")]
        public async Task<IActionResult> CanResetPassword(string email)
        {
            var canReset = await _passwordResetService.CanRequestPasswordResetAsync(email);
            return Ok(new { CanReset = canReset });
        }

        private ClaimsPrincipal GetPrincipalFromExpiredToken(string token)
        {
            var tokenValidationParameters = new TokenValidationParameters
            {
                ValidateAudience = false,
                ValidateIssuer = false,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
                    _config["Jwt:Secret"] ?? throw new InvalidOperationException("JWT Secret not configured"))),
                ValidateLifetime = false
            };

            var tokenHandler = new JwtSecurityTokenHandler();
            var principal = tokenHandler.ValidateToken(token, tokenValidationParameters, out var securityToken);

            if (securityToken is not JwtSecurityToken jwtSecurityToken ||
                !jwtSecurityToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.InvariantCultureIgnoreCase))
                    throw new SecurityTokenException("Invalid token");

            return principal;
        }

        private string GetIpAddress()
        {
            return Request.Headers["X-Forwarded-For"].FirstOrDefault() ??
                   HttpContext.Connection.RemoteIpAddress?.ToString() ??
                   "unknown";
        }
    }
}
