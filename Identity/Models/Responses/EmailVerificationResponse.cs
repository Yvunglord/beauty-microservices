namespace Identity.Models.Responses
{
    public class EmailVerificationResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public bool EmailConfirmed { get; set; }
    }
}
