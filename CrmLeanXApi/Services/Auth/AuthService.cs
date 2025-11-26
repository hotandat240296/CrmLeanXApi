using CrmLeanXApi.Data;
using CrmLeanXApi.Models;
using CrmLeanXApi.Models.DTOs.Account;
using CrmLeanXApi.Services.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly IConfiguration _config;
    private readonly ApplicationDbContext _db;

    public AuthService(UserManager<ApplicationUser> userManager,RoleManager<ApplicationRole> roleManager,IConfiguration config,ApplicationDbContext db)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _config = config;
        _db = db;
    }

    #region REGISTER
    public async Task<bool> RegisterAsync(RegisterDto dto)
    {
        var exist = await _userManager.FindByEmailAsync(dto.Email);
        if (exist != null) return false;

        var user = new ApplicationUser
        {
            Email = dto.Email,
            UserName = dto.Email,
            FullName = dto.FullName
        };

        var result = await _userManager.CreateAsync(user, dto.Password);
        if (!result.Succeeded) return false;

        // Assign default role
        if (await _roleManager.RoleExistsAsync("User"))
        {
            await _userManager.AddToRoleAsync(user, "User");
        }

        return true;
    }
    #endregion

    #region LOGIN
    public async Task<TokenResponseDto?> LoginAsync(LoginDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user == null) return null;

        var isValid = await _userManager.CheckPasswordAsync(user, dto.Password);
        if (!isValid) return null;

        var roles = await _userManager.GetRolesAsync(user);

        // Thời gian token dựa vào RememberMe
        int accessTokenMinutes = dto.RememberMe ? 43200 : 60; // 30 ngày hoặc 1 giờ
        int refreshTokenDays = dto.RememberMe ? 30 : 7;

        string accessToken = GenerateAccessToken(user, roles, accessTokenMinutes);
        string refreshToken = GenerateRefreshToken();

        await SaveRefreshToken(user.Id, refreshToken, refreshTokenDays);

        return new TokenResponseDto
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken
        };
    }
    #endregion

    #region REFRESH TOKEN
    public async Task<TokenResponseDto?> RefreshTokenAsync(string refreshToken)
    {
        var tokenDb = await _db.RefreshTokens
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Token == refreshToken && !x.Revoked);

        if (tokenDb == null || tokenDb.IsExpired)
            return null;

        // Revoke old token
        tokenDb.Revoked = true;
        await _db.SaveChangesAsync();

        var user = tokenDb.User;
        var roles = await _userManager.GetRolesAsync(user);

        // Tạo token mới
        string newAccessToken = GenerateAccessToken(user, roles, 60); // Default 1h, client có thể ghi nhớ RememberMe
        string newRefreshToken = GenerateRefreshToken();
        await SaveRefreshToken(user.Id, newRefreshToken, 7); // Default 7 ngày, client lưu nếu RememberMe

        return new TokenResponseDto
        {
            AccessToken = newAccessToken,
            RefreshToken = newRefreshToken
        };
    }
    #endregion

    #region LOGOUT
    public async Task<bool> LogoutAsync(string userId)
    {
        var tokens = await _db.RefreshTokens
            .Where(x => x.UserId == userId && !x.Revoked)
            .ToListAsync();

        if (!tokens.Any()) return false;

        foreach (var t in tokens)
            t.Revoked = true;

        await _db.SaveChangesAsync();
        return true;
    }
    #endregion

    #region CHANGE PASSWORD
    public async Task<bool> ChangePasswordAsync(string userId, string currentPassword, string newPassword)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return false;

        var result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded) return false;

        // Revoke tất cả refresh token cũ
        var tokens = await _db.RefreshTokens
            .Where(x => x.UserId == userId && !x.Revoked)
            .ToListAsync();

        foreach (var t in tokens)
            t.Revoked = true;

        await _db.SaveChangesAsync();
        return true;
    }
    #endregion

    #region HELPERS
    private string GenerateAccessToken(ApplicationUser user, IList<string> roles, int expireMinutes)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        foreach (var role in roles)
            claims.Add(new Claim(ClaimTypes.Role, role));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:SecretKey"]));
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            expires: DateTime.UtcNow.AddMinutes(expireMinutes),
            claims: claims,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private string GenerateRefreshToken()
    {
        var bytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes);
    }

    private async Task SaveRefreshToken(string userId, string refreshToken, int expireDays)
    {
        var newToken = new RefreshToken
        {
            UserId = userId,
            Token = refreshToken,
            Created = DateTime.UtcNow,
            Expires = DateTime.UtcNow.AddDays(expireDays),
            Revoked = false
        };

        _db.RefreshTokens.Add(newToken);
        await _db.SaveChangesAsync();
    }
    #endregion
}
