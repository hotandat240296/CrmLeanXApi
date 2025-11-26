using CrmLeanXApi.Models.DTOs.Account;
using CrmLeanXApi.Services.Auth;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CrmLeanXApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }
        #region REGISTER
        // ===============================
        // REGISTER
        // POST: /api/auth/register
        // ===============================
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var result = await _authService.RegisterAsync(dto);

            if (!result)
                return BadRequest(new { message = "Email already exists or password invalid." });

            return Ok(new { message = "User registered successfully." });
        }
        #endregion

        #region LOGIN
        // ===============================
        // LOGIN
        // POST: /api/auth/login
        // ===============================
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            if (dto == null || string.IsNullOrEmpty(dto.Email) || string.IsNullOrEmpty(dto.Password))
            {
                return BadRequest(new { message = "Username or password is missing." });
            }
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var tokens = await _authService.LoginAsync(dto);

            if (tokens == null)
                return Unauthorized(new { message = "Invalid email or password." });

            return Ok(tokens);
        }
        #endregion

        #region REFRESH TOKEN
        // ===============================
        // REFRESH TOKEN
        // POST: /api/auth/refresh
        // ===============================
        [HttpPost("refresh")]
        public async Task<IActionResult> RefreshToken([FromBody] string refreshToken)
        {
            if (string.IsNullOrEmpty(refreshToken))
                return BadRequest(new { message = "Refresh token is required." });

            var tokens = await _authService.RefreshTokenAsync(refreshToken);

            if (tokens == null)
                return Unauthorized(new { message = "Invalid or expired refresh token." });

            return Ok(tokens);
        }
        #endregion

        #region LOGOUT
        // ===============================
        // LOGOUT
        // POST: /api/auth/logout
        // ===============================
        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            // UserId lấy từ Claims
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _authService.LogoutAsync(userId);
            if (!result)
                return BadRequest(new { message = "No active sessions found." });

            return Ok(new { message = "Logged out successfully." });
        }
        #endregion

        #region CHANG PASSWORD
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var result = await _authService.ChangePasswordAsync(userId, dto.OldPassword, dto.NewPassword);
            if (!result)
                return BadRequest(new { message = "Current password is incorrect or new password invalid." });

            return Ok(new { message = "Password changed successfully." });
        }
        #endregion
    }
}
