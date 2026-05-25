using Microsoft.AspNetCore.Mvc;
using train4.Models;
using train4.Services.Implementation;
using train4.Services.Interfaces;

namespace train4.Controllers
{
    public class AccountController : BaseController   // ← BaseController для доступу до IsLoggedIn()
    {
        private readonly ILogger<AccountController> _logger;
        private readonly IAuthenticationService _authenticationService;
        private readonly ITicketService _ticketService;
        private readonly LoginProtectionService _loginProtection; // ← захист від brute force

        public AccountController(
            ILogger<AccountController> logger,
            IAuthenticationService authenticationService,
            ITicketService ticketService,
            LoginProtectionService loginProtection) // ← додано
        {
            _logger = logger;
            _authenticationService = authenticationService;
            _ticketService = ticketService;
            _loginProtection = loginProtection; // ← додано
        }

        // ─── LOGIN ────────────────────────────────────────────────────────────────

        [HttpGet]
        public IActionResult Login()
        {
            if (IsLoggedIn())
                return RedirectToAction("Index", "Home");

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(string login, string password, string email)
        {
            ViewBag.Login = login;
            ViewBag.Email = email;

            // Отримуємо IP-адресу клієнта
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            // ─── ЗАХИСТ ВІД BRUTE FORCE ───────────────────────────────────────────
            // Перевіряємо чи не заблокована ця IP-адреса
            if (!_loginProtection.IsAllowed(ipAddress))
            {
                var remaining = _loginProtection.GetRemainingBlockMinutes(ipAddress);
                TempData["ErrorMessage"] =
                    $"Забагато невдалих спроб входу. Спробуйте через {remaining} хв.";
                return View();
            }

            // Збираємо всі помилки валідації перед поверненням View
            if (string.IsNullOrWhiteSpace(login))
                ModelState.AddModelError("login", "Логін обов'язковий");

            if (string.IsNullOrWhiteSpace(password))
                ModelState.AddModelError("password", "Пароль обов'язковий");

            if (string.IsNullOrWhiteSpace(email))
                ModelState.AddModelError("email", "Email обов'язковий");

            if (!ModelState.IsValid)
                return View();

            try
            {
                // Перевірка пари логін + email перед спробою підключення до PostgreSQL
                var isValidUser = await _authenticationService.ValidateUserCredentialsAsync(login, email);
                if (!isValidUser)
                {
                    // ─── Реєструємо невдалу спробу ────────────────────────────────
                    _loginProtection.RegisterFailedAttempt(ipAddress);
                    var attemptsLeft = 5 - _loginProtection.GetFailedAttempts(ipAddress);

                    TempData["ErrorMessage"] = attemptsLeft > 0
                        ? $"Користувача з таким логіном і email не знайдено. Залишилось спроб: {attemptsLeft}"
                        : "Забагато невдалих спроб. Спробуйте через 15 хв.";
                    return View();
                }

                var result = await _authenticationService.ConnectAsync(login, password, email);

                if (result.Success)
                {
                    // ─── Успішний вхід — скидаємо лічильник ──────────────────────
                    _loginProtection.RegisterSuccessfulLogin(ipAddress);

                    // Зберігаємо дані клієнта в сесію
                    var client = await _authenticationService.GetClientByLoginAsync(login);
                    if (client != null)
                    {
                        HttpContext.Session.SetString("client_name", client.client_name);
                        HttpContext.Session.SetString("client_surname", client.client_surname);
                        HttpContext.Session.SetInt32("client_id", client.client_id);
                    }

                    // Отримуємо та зберігаємо роль PostgreSQL-користувача
                    var userInfo = await _authenticationService.GetCurrentUserInfoAsync();
                    HttpContext.Session.SetString("user_role", userInfo.Role);

                    _logger.LogInformation(
                        "Успішний вхід користувача {Login} з роллю {Role} з IP {IP}",
                        login, userInfo.Role, ipAddress);

                    TempData["SuccessMessage"] = "Авторизація успішна!";
                    return RedirectToAction("Index", "Home");
                }

                // ─── Невірний пароль — реєструємо спробу ─────────────────────────
                _loginProtection.RegisterFailedAttempt(ipAddress);
                var remainingAttempts = 5 - _loginProtection.GetFailedAttempts(ipAddress);

                // Визначаємо тип помилки PostgreSQL для зрозумілого повідомлення
                if (result.ErrorMessage.Contains("28P01") ||
                    result.ErrorMessage.Contains("authentication failed") ||
                    result.ErrorMessage.Contains("password"))
                {
                    TempData["ErrorMessage"] = remainingAttempts > 0
                        ? $"Неправильний пароль. Залишилось спроб: {remainingAttempts}"
                        : "Забагато невдалих спроб. Спробуйте через 15 хв.";
                }
                else if (result.ErrorMessage.Contains("does not exist"))
                {
                    TempData["ErrorMessage"] = "Користувача не знайдено в системі";
                }
                else
                {
                    TempData["ErrorMessage"] = "Помилка входу. Перевірте дані та спробуйте ще раз";
                }

                _logger.LogWarning(
                    "Невдала спроба входу для {Login} з IP {IP}. Залишилось спроб: {Count}",
                    login, ipAddress, remainingAttempts);

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при спробі входу користувача {Login}", login);
                TempData["ErrorMessage"] = "Виникла помилка сервера. Спробуйте пізніше";
                return View();
            }
        }

        // ─── LOGOUT ───────────────────────────────────────────────────────────────

        public async Task<IActionResult> Logout()
        {
            await _authenticationService.LogoutAsync();
            return RedirectToAction("Index", "Home");
        }

        // ─── REGISTER ─────────────────────────────────────────────────────────────

        [HttpGet]
        public IActionResult Register()
        {
            if (IsLoggedIn())
                return RedirectToAction("Index", "Home");

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(Client client, string password, string confirmPassword)
        {
            // Збираємо всі помилки валідації, потім одна перевірка
            if (password != confirmPassword)
                ModelState.AddModelError("", "Паролі не співпадають");

            if (string.IsNullOrWhiteSpace(client.payment_info))
                ModelState.AddModelError(nameof(client.payment_info), "Платіжна інформація обов'язкова для заповнення");

            if (!ModelState.IsValid)
                return View(client);

            try
            {
                var result = await _authenticationService.CreateClientAsync(client, password);

                if (result.Success)
                {
                    TempData["SuccessMessage"] = "Реєстрація успішно завершена! Можете увійти в систему.";
                    return RedirectToAction("Login");
                }

                ModelState.AddModelError("", result.ErrorMessage);
                return View(client);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при реєстрації");
                ModelState.AddModelError("", "Сталася неочікувана помилка при реєстрації");
                return View(client);
            }
        }

        // ─── PROFILE ──────────────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var clientId = HttpContext.Session.GetInt32("client_id");
            var login = HttpContext.Session.GetString("db_user");

            if (clientId == null || string.IsNullOrEmpty(login))
                return RedirectToAction("Login");

            try
            {
                var client = await _authenticationService.GetClientByLoginAsync(login);
                if (client == null)
                    return RedirectToAction("Login");

                var activeTickets = await _ticketService.GetActiveTicketsAsync(clientId.Value);
                var historicalTickets = await _ticketService.GetHistoricalTicketsAsync(clientId.Value);

                ViewBag.ActiveTickets = activeTickets;
                ViewBag.HistoricalTickets = historicalTickets;

                return View(client);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при завантаженні профілю користувача");
                return View("Error");
            }
        }

        [HttpPost]
        public async Task<IActionResult> UpdateProfile(Client model)
        {
            var clientId = HttpContext.Session.GetInt32("client_id");
            if (clientId == null)
                return RedirectToAction("Login");

            try
            {
                model.client_id = clientId.Value;
                var result = await _authenticationService.UpdateClientAsync(model);

                if (result.Success)
                {
                    HttpContext.Session.SetString("client_name", model.client_name);
                    HttpContext.Session.SetString("client_surname", model.client_surname);
                    TempData["SuccessMessage"] = "Дані успішно оновлено!";
                }
                else
                {
                    TempData["ErrorMessage"] = result.ErrorMessage ?? "Помилка при оновленні профілю";
                }

                return RedirectToAction("Profile");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при оновленні профілю");
                TempData["ErrorMessage"] = "Сталася неочікувана помилка при оновленні профілю";
                return RedirectToAction("Profile");
            }
        }

        [HttpPost]
        public async Task<IActionResult> CancelTicket([FromBody] int ticketId)
        {
            var clientId = HttpContext.Session.GetInt32("client_id");
            if (clientId == null)
                return Json(new { success = false, message = "Необхідно увійти в систему" });

            try
            {
                var result = await _ticketService.CancelTicketAsync(ticketId);
                return Json(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при скасуванні квитка {TicketId}", ticketId);
                return Json(new { success = false, message = "Помилка сервера" });
            }
        }

        // ─── ACCESS DENIED ────────────────────────────────────────────────────────

        public IActionResult AccessDenied()
        {
            return View();
        }
    }
}