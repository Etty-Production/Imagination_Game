using System.Data.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Test_LR1.Models;

namespace Test_LR1.Controllers
{
    public class RegistrationController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ILogger<RegistrationController> _logger;

        public RegistrationController(
            UserManager<IdentityUser> userManager,
            SignInManager<IdentityUser> signInManager,
            ILogger<RegistrationController> logger)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = new IdentityUser
            {
                UserName = model.DisplayName,
                Email = model.Email
            };

            IdentityResult result;

            try
            {
                result = await _userManager.CreateAsync(user, model.Password);
            }
            catch (Exception ex) when (IsDatabaseFailure(ex))
            {
                _logger.LogError(ex, "Ошибка БД при регистрации пользователя {UserName}", model.DisplayName);
                ModelState.AddModelError(string.Empty, DatabaseUnavailableMessage);
                return View(model);
            }

            if (result.Succeeded)
            {
                await _signInManager.SignInAsync(user, isPersistent: false);
                _logger.LogInformation("Пользователь {UserName} зарегистрирован.", user.UserName);

                // await _userManager.AddToRoleAsync(user, "User");

                return RedirectToAction("Index", "Home");
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);

            return View(model);
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");

            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (!ModelState.IsValid)
                return View(model);

            Microsoft.AspNetCore.Identity.SignInResult result;

            try
            {
                result = await _signInManager.PasswordSignInAsync(
                    model.Name,
                    model.Password,
                    model.RememberMe,
                    lockoutOnFailure: true);
            }
            catch (Exception ex) when (IsDatabaseFailure(ex))
            {
                _logger.LogError(ex, "Ошибка БД при входе пользователя {UserName}", model.Name);
                ModelState.AddModelError(string.Empty, DatabaseUnavailableMessage);
                return View(model);
            }

            if (result.Succeeded)
            {
                _logger.LogInformation("Пользователь {UserName} вошёл в систему.", model.Name);

                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    return Redirect(returnUrl);

                return RedirectToAction("Index", "Home");
            }

            _logger.LogWarning("Неудачная попытка входа для {UserName}.", model.Name);

            if (result.IsLockedOut)
                ModelState.AddModelError(string.Empty, "Аккаунт заблокирован. Попробуйте позже.");
            else
                ModelState.AddModelError(string.Empty, "Неверное имя или пароль.");

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            _logger.LogInformation("Пользователь {UserName} вышел из системы.", User.Identity?.Name);
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        private const string DatabaseUnavailableMessage =
            "Не удалось обратиться к базе данных. Проверьте подключение к PostgreSQL и повторите попытку.";

        private static bool IsDatabaseFailure(Exception exception)
        {
            return exception is DbException
                or DbUpdateException
                or TimeoutException
                || exception.InnerException is DbException;
        }
    }
}
