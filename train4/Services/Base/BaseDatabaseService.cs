using Npgsql;

namespace train4.Services.Base
{
    public abstract class BaseDatabaseService
    {
        protected readonly IConfiguration _configuration;
        protected readonly IHttpContextAccessor _httpContextAccessor;
        protected readonly ILogger _logger;

        // Налаштування підключення з конфігурації (appsettings.json)
        protected string DefaultHost => _configuration["DatabaseDefaults:Host"] ?? "localhost";
        protected string DefaultPort => _configuration["DatabaseDefaults:Port"] ?? "5432";
        protected string DefaultDatabase => _configuration["DatabaseDefaults:Database"] ?? "TrainTicketDb2";
        protected string GuestUser => _configuration["DatabaseDefaults:GuestUser"] ?? "guest_user";
        protected string GuestPassword => _configuration["DatabaseDefaults:GuestPassword"] ?? "guest123";

        protected BaseDatabaseService(
            IConfiguration configuration,
            IHttpContextAccessor httpContextAccessor,
            ILogger logger)
        {
            _configuration = configuration;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
        }

        /// <summary>
        /// Формує рядок підключення до PostgreSQL на основі даних поточної HTTP-сесії.
        /// Якщо користувач не авторизований — використовуються облікові дані гостя.
        /// Кожен HTTP-запит автоматично отримує підключення від імені свого PostgreSQL-користувача,
        /// що забезпечує застосування прав доступу СУБД без додаткових перевірок у коді.
        /// </summary>
        protected string GetCurrentConnectionString()
        {
            var session = _httpContextAccessor.HttpContext?.Session;

            var login = session?.GetString("db_user") ?? GuestUser;
            var password = session?.GetString("db_password") ?? GuestPassword;

            return new NpgsqlConnectionStringBuilder
            {
                Host = DefaultHost,
                Port = int.TryParse(DefaultPort, out var port) ? port : 5432,
                Database = DefaultDatabase,
                Username = login,
                Password = password
            }.ToString();
        }
    }
}