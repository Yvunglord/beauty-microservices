using Identity.Models.Entities;
using Identity.Models.Requests;
using Microsoft.AspNetCore.Identity;

namespace Identity.Services
{
    public class UserService : IUserService
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public UserService(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        public async Task<UserRegistrationResult> RegisterUserAsync(RegisterRequest request)
        {
            var user = new ApplicationUser
            {
                UserName = request.Email,
                Email = request.Email,
                FirstName = request.FirstName,
                LastName = request.LastName,
                Specialization = request.Specialization,
                IsVerified = false 
            };

            var result = await _userManager.CreateAsync(user, request.Password);
            
            if (result.Succeeded)
            {
                var role = !string.IsNullOrEmpty(request.Specialization) ? "Master" : "Client";
                await _userManager.AddToRoleAsync(user, role);

                return new UserRegistrationResult 
                { 
                    Succeeded = true, 
                    UserId = user.Id 
                };
            }

            return new UserRegistrationResult
            {
                Succeeded = false,
                Errors = result.Errors.Select(e => e.Description)
            };
        }

        public async Task<ApplicationUser?> ValidateCredentialsAsync(string email, string password)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null || !user.IsActive) 
                return null;

            return await _userManager.CheckPasswordAsync(user, password) ? user : null;
        }

        public async Task<bool> IsUserActiveAsync(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            return user?.IsActive ?? false;
        }

        public async Task UpdateUserProfileAsync(string userId, UpdateProfileRequest request)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return;

            user.FirstName = request.FirstName;
            user.LastName = request.LastName;
            user.Specialization = request.Specialization;

            await _userManager.UpdateAsync(user);
        }
    }
}