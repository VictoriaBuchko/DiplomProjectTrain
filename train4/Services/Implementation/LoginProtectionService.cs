using System.Collections.Concurrent;
 
namespace train4.Services.Implementation
{
    /// <summary>
    /// Сервіс захисту від brute force атак.
    /// Відстежує кількість невдалих спроб входу з кожної IP-адреси
    /// та тимчасово блокує доступ після перевищення ліміту.
    /// </summary>
    public class LoginProtectionService
    {
        // Зберігаємо дані по кожній IP: кількість спроб та час блокування
        private readonly ConcurrentDictionary<string, LoginAttemptInfo> _attempts = new();

        private const int MaxFailedAttempts = 5;           // максимум спроб
        private const int BlockDurationMinutes = 15;        // тривалість блокування

        /// <summary>
        /// Перевіряє чи заблокована IP-адреса.
        /// Повертає true якщо вхід дозволений, false якщо заблокований.
        /// </summary>
        public bool IsAllowed(string ipAddress)
        {
            if (!_attempts.TryGetValue(ipAddress, out var info))
                return true; // немає записів — дозволяємо

            // Якщо блокування минуло — скидаємо лічильник
            if (info.BlockedUntil.HasValue && DateTime.UtcNow > info.BlockedUntil.Value)
            {
                _attempts.TryRemove(ipAddress, out _);
                return true;
            }

            // Якщо ще заблокований
            if (info.BlockedUntil.HasValue && DateTime.UtcNow <= info.BlockedUntil.Value)
                return false;

            return true;
        }

        /// <summary>
        /// Реєструє невдалу спробу входу.
        /// Після MaxFailedAttempts блокує IP на BlockDurationMinutes хвилин.
        /// </summary>
        public void RegisterFailedAttempt(string ipAddress)
        {
            var info = _attempts.GetOrAdd(ipAddress, _ => new LoginAttemptInfo());

            lock (info)
            {
                info.FailedAttempts++;
                info.LastAttempt = DateTime.UtcNow;

                if (info.FailedAttempts >= MaxFailedAttempts)
                {
                    info.BlockedUntil = DateTime.UtcNow.AddMinutes(BlockDurationMinutes);
                }
            }
        }

        /// <summary>
        /// Скидає лічильник після успішного входу.
        /// </summary>
        public void RegisterSuccessfulLogin(string ipAddress)
        {
            _attempts.TryRemove(ipAddress, out _);
        }

        /// <summary>
        /// Повертає скільки хвилин залишилось до розблокування.
        /// </summary>
        public int GetRemainingBlockMinutes(string ipAddress)
        {
            if (!_attempts.TryGetValue(ipAddress, out var info))
                return 0;

            if (!info.BlockedUntil.HasValue)
                return 0;

            var remaining = info.BlockedUntil.Value - DateTime.UtcNow;
            return remaining.TotalSeconds > 0 ? (int)Math.Ceiling(remaining.TotalMinutes) : 0;
        }

        /// <summary>
        /// Повертає кількість невдалих спроб для IP.
        /// </summary>
        public int GetFailedAttempts(string ipAddress)
        {
            return _attempts.TryGetValue(ipAddress, out var info)
                ? info.FailedAttempts : 0;
        }
    }

    public class LoginAttemptInfo
    {
        public int FailedAttempts { get; set; }
        public DateTime LastAttempt { get; set; }
        public DateTime? BlockedUntil { get; set; }
    }
}
