using Identity.Models.Entities;
using Identity.Models.Requests;

namespace Identity.Services
{
     public interface IUserService
    {
        Task<UserRegistrationResult> RegisterUserAsync(RegisterRequest request);
        Task<ApplicationUser?> ValidateCredentialsAsync(string email, string password);
        Task<bool> IsUserActiveAsync(string userId);
        Task UpdateUserProfileAsync(string userId, UpdateProfileRequest request);
    }
}