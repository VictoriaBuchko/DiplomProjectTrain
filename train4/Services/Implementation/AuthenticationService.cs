using Microsoft.AspNetCore.Authentication.Cookies;
using Npgsql;
using System.Security.Claims;
using train4.Models;
using train4.Services.Base;
using train4.Services.Interfaces;
using AuthExt = Microsoft.AspNetCore.Authentication.AuthenticationHttpContextExtensions;

namespace train4.Services.Implementation
{
    public class AuthenticationService : BaseDatabaseService, IAuthenticationService
    {
        public AuthenticationService(
            IConfiguration configuration,
            IHttpContextAccessor httpContextAccessor,
            ILogger<AuthenticationService> logger)
            : base(configuration, httpContextAccessor, logger) { }

        // ─── ПІДКЛЮЧЕННЯ ТА АВТОРИЗАЦІЯ ───────────────────────────────────────────

        /// <summary>
        /// Автентифікує користувача через реальне підключення до PostgreSQL.
        /// Якщо підключення вдалось — зберігає дані в сесію та підписує Cookie.
        /// </summary>
        public async Task<(bool Success, string ErrorMessage)> ConnectAsync(
            string login, string password, string email = null)
        {
            try
            {
                // Перевірка: спроба підключення до PostgreSQL від імені користувача
                // Pooling=false — гарантує нове з'єднання, не з пулу
                var connBuilder = new NpgsqlConnectionStringBuilder
                {
                    Host = DefaultHost,
                    Port = int.TryParse(DefaultPort, out var port) ? port : 5432,
                    Database = DefaultDatabase,
                    Username = login,
                    Password = password,
                    Pooling = false
                };

                using var conn = new NpgsqlConnection(connBuilder.ToString());
                await conn.OpenAsync();

                // Перевірка: чи є запис про клієнта у представленні my_client_info
                // (адміністратори та службові ролі можуть не мати запису — це нормально)
                using var checkCmd = new NpgsqlCommand(
                    "SELECT COUNT(*) FROM my_client_info WHERE login = @login", conn);
                checkCmd.Parameters.AddWithValue("login", login);
                var count = Convert.ToInt32(await checkCmd.ExecuteScalarAsync());

                // Зберігаємо облікові дані в сесію для подальших запитів
                var session = _httpContextAccessor.HttpContext?.Session;
                session?.SetString("db_user", login);
                session?.SetString("db_password", password);

                // Отримуємо роль PostgreSQL-користувача через системне представлення
                var userInfo = await GetCurrentUserInfoAsync();
                session?.SetString("user_role", userInfo.Role);

                // Зберігаємо дані клієнта (якщо є запис у таблиці client)
                if (count > 0)
                {
                    var client = await GetClientByLoginAsync(login);
                    if (client != null)
                    {
                        session?.SetString("client_name", client.client_name);
                        session?.SetString("client_surname", client.client_surname);
                        session?.SetInt32("client_id", client.client_id);
                    }
                }

                // Підписуємо Cookie Authentication для підтримки [Authorize] атрибутів
                await SignInWithCookieAsync(login, userInfo.Role);

                _logger.LogInformation("Успішний вхід користувача {Login} з роллю {Role}",
                    login, userInfo.Role);

                return (true, string.Empty);
            }
            catch (NpgsqlException ex) when (ex.SqlState == "28P01")
            {
                // Код 28P01 — неправильний пароль PostgreSQL
                _logger.LogWarning("Невдала спроба входу для користувача {Login}: невірний пароль", login);
                return (false, "28P01");
            }
            catch (NpgsqlException ex) when (ex.SqlState == "28000")
            {
                // Код 28000 — користувач не існує або немає прав
                _logger.LogWarning("Невдала спроба входу для користувача {Login}: {Message}", login, ex.Message);
                return (false, ex.Message);
            }
            catch (NpgsqlException ex)
            {
                _logger.LogError(ex, "Помилка підключення до бази даних для користувача {Login}", login);
                return (false, ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Неочікувана помилка при авторизації користувача {Login}", login);
                return (false, "Неочікувана помилка при авторизації");
            }
        }

        /// <summary>
        /// Підписує Cookie Authentication з Claims ролі та імені користувача.
        /// Це дозволяє використовувати [Authorize(Roles = "...")] атрибути на контролерах.
        /// </summary>
        private async Task SignInWithCookieAsync(string login, string role)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, login),
                new Claim(ClaimTypes.Role, role),
                new Claim("pg_role", role)  // зручно для перевірки у Views
            };

            var identity = new ClaimsIdentity(
                claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await AuthExt.SignInAsync(
                httpContext,
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new Microsoft.AspNetCore.Authentication.AuthenticationProperties
                {
                    IsPersistent = false,       // сесійний cookie
                    ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(30)
                });
        }

        // ─── ВИХІД ────────────────────────────────────────────────────────────────

        public async Task LogoutAsync()
        {
            try
            {
                var httpContext = _httpContextAccessor.HttpContext;

                // Видаляємо Cookie Authentication
                if (httpContext != null)
                    await AuthExt.SignOutAsync(httpContext, CookieAuthenticationDefaults.AuthenticationScheme);

                // Очищуємо сесію (db_user, db_password, user_role, client_id тощо)
                httpContext?.Session?.Clear();

                _logger.LogInformation("Користувач вийшов із системи");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при виході з системи");
            }
        }

        // ─── ІНФОРМАЦІЯ ПРО ПОТОЧНОГО КОРИСТУВАЧА ────────────────────────────────

        /// <summary>
        /// Отримує ім'я та групову роль поточного PostgreSQL-користувача
        /// через системне представлення current_user_info_view.
        /// </summary>
        public async Task<(string Username, string Role)> GetCurrentUserInfoAsync()
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "SELECT username, role FROM current_user_info_view", conn);
                using var reader = await cmd.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    return (
                        reader.GetString(reader.GetOrdinal("username")) ?? "Гість",
                        reader.GetString(reader.GetOrdinal("role")) ?? "guest"
                    );
                }

                return ("Гість", "guest");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка отримання інформації про поточного користувача");
                return ("Гість", "guest");
            }
        }

        // ─── КЛІЄНТИ ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Повертає дані клієнта з представлення my_full_client_info.
        /// Представлення автоматично фільтрує по current_user (PostgreSQL),
        /// тому параметр login не потрібен у SQL-запиті.
        /// </summary>
        public async Task<Client> GetClientByLoginAsync(string login)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                // my_full_client_info — VIEW з WHERE login = current_user на рівні PostgreSQL
                const string query = @"
                    SELECT client_id, client_name, client_surname, client_patronymic,
                           email, phone_number, payment_info, login
                    FROM my_full_client_info";

                using var cmd = new NpgsqlCommand(query, conn);
                using var reader = await cmd.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    return new Client
                    {
                        client_id = reader.GetInt32(reader.GetOrdinal("client_id")),
                        client_name = reader.GetString(reader.GetOrdinal("client_name")),
                        client_surname = reader.GetString(reader.GetOrdinal("client_surname")),
                        client_patronymic = reader.IsDBNull(reader.GetOrdinal("client_patronymic")) ? null : reader.GetString(reader.GetOrdinal("client_patronymic")),
                        email = reader.IsDBNull(reader.GetOrdinal("email")) ? null : reader.GetString(reader.GetOrdinal("email")),
                        phone_number = reader.IsDBNull(reader.GetOrdinal("phone_number")) ? null : reader.GetString(reader.GetOrdinal("phone_number")),
                        payment_info = reader.IsDBNull(reader.GetOrdinal("payment_info")) ? null : reader.GetString(reader.GetOrdinal("payment_info")),
                        login = reader.GetString(reader.GetOrdinal("login"))
                    };
                }

                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні даних клієнта {Login}", login);
                return null;
            }
        }

        /// <summary>
        /// Двоетапна перевірка перед підключенням до PostgreSQL:
        /// перевіряє існування пари (login + email) через гостьове підключення.
        /// Це запобігає розкриттю інформації про наявність облікового запису.
        /// </summary>
        public async Task<bool> ValidateUserCredentialsAsync(string login, string email)
        {
            try
            {
                // Підключаємось від імені гостя — мінімальні права
                var connBuilder = new NpgsqlConnectionStringBuilder
                {
                    Host = DefaultHost,
                    Port = int.TryParse(DefaultPort, out var port) ? port : 5432,
                    Database = DefaultDatabase,
                    Username = GuestUser,
                    Password = GuestPassword,
                    Pooling = false
                };

                using var conn = new NpgsqlConnection(connBuilder.ToString());
                await conn.OpenAsync();

                const string query = @"
                    SELECT COUNT(*)
                    FROM v_client_login_email_check
                    WHERE login = @login AND email = @email";

                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("login", login);
                cmd.Parameters.AddWithValue("email", email);

                var count = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                return count > 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при перевірці облікових даних користувача {Login}", login);
                return false;
            }
        }

        public async Task<(bool Success, string ErrorMessage)> CreateClientAsync(
            Client client, string password)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                const string query =
                    "SELECT register_client_account(" +
                    "@name, @surname, @patronymic, @mail, @phone, @login, @password, @payment_info)";

                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("name", client.client_name);
                cmd.Parameters.AddWithValue("surname", client.client_surname);
                cmd.Parameters.AddWithValue("patronymic", client.client_patronymic);
                cmd.Parameters.AddWithValue("mail", (object?)client.email ?? DBNull.Value);
                cmd.Parameters.AddWithValue("phone", (object?)client.phone_number ?? DBNull.Value);
                cmd.Parameters.AddWithValue("login", client.login);
                cmd.Parameters.AddWithValue("password", password);
                cmd.Parameters.AddWithValue("payment_info", (object?)client.payment_info ?? DBNull.Value);

                await cmd.ExecuteNonQueryAsync();

                _logger.LogInformation("Клієнт {Login} успішно зареєстрований", client.login);
                return (true, string.Empty);
            }
            catch (PostgresException pgEx)
            {
                _logger.LogError(pgEx, "PostgreSQL помилка при реєстрації клієнта {Login}", client.login);
                return (false, pgEx.MessageText ?? pgEx.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при реєстрації клієнта {Login}", client.login);
                return (false, "Неочікувана помилка при реєстрації");
            }
        }

        public async Task<(bool Success, string ErrorMessage)> UpdateClientAsync(Client client)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                const string query =
                    "SELECT update_client_profile(" +
                    "@clientId, @name, @surname, @patronymic, @email, @phone, @paymentInfo)";

                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("clientId", client.client_id);
                cmd.Parameters.AddWithValue("name", client.client_name);
                cmd.Parameters.AddWithValue("surname", client.client_surname);
                cmd.Parameters.AddWithValue("patronymic", client.client_patronymic ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("email", client.email ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("phone", client.phone_number ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("paymentInfo", client.payment_info ?? (object)DBNull.Value);

                // ExecuteScalarAsync замість ExecuteNonQueryAsync
                await cmd.ExecuteScalarAsync();

                _logger.LogInformation("Профіль клієнта {ClientId} успішно оновлено", client.client_id);
                return (true, string.Empty);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при оновленні профілю клієнта {ClientId}", client.client_id);
                return (false, "Помилка при оновленні профілю");
            }
        }
        public async Task<List<Client>> SearchClientsAsync(string query)
        {
            var clients = new List<Client>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand("SELECT * FROM search_clients(@query)", conn);
                cmd.Parameters.AddWithValue("query", query);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    clients.Add(new Client
                    {
                        client_id = reader.GetInt32(reader.GetOrdinal("client_id")),
                        client_name = reader.GetString(reader.GetOrdinal("client_name")),
                        client_surname = reader.GetString(reader.GetOrdinal("client_surname")),
                        client_patronymic = reader.GetString(reader.GetOrdinal("client_patronymic")),
                        login = reader.GetString(reader.GetOrdinal("login")),
                        email = reader.IsDBNull(reader.GetOrdinal("email")) ? null : reader.GetString(reader.GetOrdinal("email")),
                        phone_number = reader.IsDBNull(reader.GetOrdinal("phone_number")) ? null : reader.GetString(reader.GetOrdinal("phone_number"))
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при пошуку клієнтів за запитом {Query}", query);
            }

            return clients;
        }
    }
}