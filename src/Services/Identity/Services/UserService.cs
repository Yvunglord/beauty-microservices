using Identity.Models.Entities;
using Identity.Models.Requests;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Identity.Services
{
    public class UserService : IUserService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<UserService> _logger;

        public UserService(
            UserManager<ApplicationUser> userManager,
            ILogger<UserService> logger)
        {
            _userManager = userManager;
            _logger = logger;
        }

        public async Task<UserRegistrationResult> RegisterUserAsync(RegisterRequest request)
        {
            try
            {
                _logger.LogInformation("Attempting to register user with email: {Email}", request.Email);

                var existingUser = await _userManager.FindByEmailAsync(request.Email);
                if (existingUser != null)
                {
                    _logger.LogWarning("Registration failed: Email {Email} already exists", request.Email);
                    return new UserRegistrationResult
                    {
                        Succeeded = false,
                        Errors = new[] { "User with this email already exists" }
                    };
                }

                var user = new ApplicationUser
                {
                    UserName = request.Email,
                    Email = request.Email,
                    FirstName = request.FirstName,
                    LastName = request.LastName,
                    Specialization = request.Specialization,
                    IsVerified = false,
                    CreatedAt = DateTime.UtcNow
                };

                var result = await _userManager.CreateAsync(user, request.Password);

                if (result.Succeeded)
                {
                    var role = !string.IsNullOrEmpty(request.Specialization) ? "Master" : "Client";
                    var roleResult = await _userManager.AddToRoleAsync(user, role);

                    if (roleResult.Succeeded)
                    {
                        _logger.LogInformation("Successfully registered user {UserId} with role {Role}", user.Id, role);
                        return new UserRegistrationResult
                        {
                            Succeeded = true,
                            UserId = user.Id
                        };
                    }
                    else
                    {
                        _logger.LogWarning("User registered but role assignment failed for {UserId}", user.Id);
                        return new UserRegistrationResult
                        {
                            Succeeded = false,
                            Errors = roleResult.Errors.Select(e => e.Description)
                        };
                    }
                }

                _logger.LogWarning("Registration failed for email {Email}: {Errors}",
                    request.Email, string.Join(", ", result.Errors.Select(e => e.Description)));

                return new UserRegistrationResult
                {
                    Succeeded = false,
                    Errors = result.Errors.Select(e => e.Description)
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during user registration for email {Email}", request.Email);
                return new UserRegistrationResult
                {
                    Succeeded = false,
                    Errors = new[] { "An unexpected error occurred during registration" }
                };
            }
        }

        public async Task<ApplicationUser?> ValidateCredentialsAsync(string email, string password)
        {
            try
            {
                var user = await _userManager.FindByEmailAsync(email);
                if (user == null || !user.IsActive)
                {
                    _logger.LogWarning("Login attempt for non-existent or inactive user: {Email}", email);
                    return null;
                }

                var isValid = await _userManager.CheckPasswordAsync(user, password);
                if (!isValid)
                {
                    _logger.LogWarning("Invalid password attempt for user: {Email}", email);
                    return null;
                }

                _logger.LogInformation("Successful login for user: {Email}", email);
                return user;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating credentials for email: {Email}", email);
                return null;
            }
        }

        public async Task<bool> IsUserActiveAsync(string userId)
        {
            try
            {
                var user = await _userManager.FindByIdAsync(userId);
                return user?.IsActive ?? false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking user activity status for {UserId}", userId);
                return false;
            }
        }

        public async Task UpdateUserProfileAsync(string userId, UpdateProfileRequest request)
        {
            try
            {
                var user = await _userManager.FindByIdAsync(userId);
                if (user == null)
                {
                    _logger.LogWarning("Attempt to update profile for non-existent user: {UserId}", userId);
                    return;
                }

                user.FirstName = request.FirstName;
                user.LastName = request.LastName;
                user.Specialization = request.Specialization;

                var result = await _userManager.UpdateAsync(user);
                if (!result.Succeeded)
                {
                    _logger.LogError("Failed to update profile for user {UserId}: {Errors}",
                        userId, string.Join(", ", result.Errors.Select(e => e.Description)));
                    throw new InvalidOperationException("Profile update failed");
                }

                _logger.LogInformation("Successfully updated profile for user: {UserId}", userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating profile for user: {UserId}", userId);
                throw;
            }
        }
    }
}