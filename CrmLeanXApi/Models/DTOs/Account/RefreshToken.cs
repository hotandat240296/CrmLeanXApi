namespace CrmLeanXApi.Models.DTOs.Account
{
    public class RefreshToken
    {
        public int Id { get; set; }
        public string Token { get; set; }
        public string UserId { get; set; }
        public ApplicationUser User { get; set; }

        public DateTime Expires { get; set; }
        public DateTime Created { get; set; }
        public bool Revoked { get; set; }

        public bool IsExpired => DateTime.UtcNow >= Expires;
    }
}
