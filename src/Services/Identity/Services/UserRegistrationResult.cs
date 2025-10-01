namespace Identity.Services
{ 
     public class UserRegistrationResult
    {
        public bool Succeeded { get; set; }
        public string? UserId { get; set; }
        public IEnumerable<string>? Errors { get; set; }
    }
}