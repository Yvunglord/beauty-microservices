using Identity.Models.Entities;
using Identity.Models.Requests;
using Identity.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Identity.Controllers
{
    [ApiController]
    [EnableRateLimiting("LoginPolicy")]
    [Route("api/[controller]")]
    public class AccountController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IUserService _userService;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            IUserService userService)
        {
            _userManager = userManager;
            _userService = userService;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            var result = await _userService.RegisterUserAsync(request);
            
            if (result.Succeeded)
            {
                return Ok(new { UserId = result.UserId, Message = "User registered successfully" });
            }

            return BadRequest(new { Errors = result.Errors });
        }

        [Authorize]
        [HttpGet("profile")]
        public async Task<IActionResult> GetProfile()
        {
            var userId = User.FindFirst("sub")?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(user);

            var response = new ProfileResponse
            {
                UserId = user.Id,
                Email = user.Email,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Specialization = user.Specialization,
                IsVerified = user.IsVerified,
                CreatedAt = user.CreatedAt,
                Roles = roles
            };

            return Ok(response);
        }

        [Authorize]
        [HttpPut("profile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest request)
        {
            var userId = User.FindFirst("sub")?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            await _userService.UpdateUserProfileAsync(userId, request);
            return Ok(new { Message = "Profile updated successfully" });
        }

        [Authorize]
        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            var userId = User.FindFirst("sub")?.Value;
            // IdentityServer автоматически обрабатывает logout через /connect/endsession
            // Этот endpoint может использоваться для дополнительной логики
            return Ok(new { Message = "Logged out successfully" });
        }
    }
}