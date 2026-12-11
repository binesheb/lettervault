using LetterVault.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
namespace LetterVault.Web.Controllers;
[ApiController]
[Route("api/auth")]
public sealed class AuthController(SignInManager<ApplicationUser> signIn, UserManager<ApplicationUser> users) : ControllerBase
{
    [AllowAnonymous, HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var result = await signIn.PasswordSignInAsync(request.Username, request.Password, false, true);
        if (!result.Succeeded) return Unauthorized(new { message = "Invalid credentials or account temporarily locked." });
        var user = await users.FindByNameAsync(request.Username);
        var roles = user is null ? Array.Empty<string>() : (await users.GetRolesAsync(user)).ToArray();
        return Ok(new { user = new { user!.Id, user.UserName, user.FullName, roles } });
    }
    [Authorize, HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var user = await users.GetUserAsync(User);
        return user is null ? Unauthorized() : Ok(new { user = new { user.Id, user.UserName, user.FullName, roles = await users.GetRolesAsync(user) } });
    }
    [Authorize, HttpPost("logout")]
    public async Task<IActionResult> Logout() { await signIn.SignOutAsync(); return NoContent(); }
}
