using train4.Services.Implementation;
using Xunit;

namespace train4.Tests
{
    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 7: LoginProtection_AllowTests — 2 тести
    // Перевіряє що нова IP та IP з однією спробою отримують дозвіл
    // ══════════════════════════════════════════════════════════════════════════
    public class LoginProtection_AllowTests
    {
        [Fact]
        public void IsAllowed_ForNewIp_ReturnsTrue()
        {
            var service = new LoginProtectionService();

            var result = service.IsAllowed("192.168.1.1");

            Assert.True(result);
        }

        [Fact]
        public void IsAllowed_AfterOneFailedAttempt_ReturnsTrue()
        {
            var service = new LoginProtectionService();
            service.RegisterFailedAttempt("192.168.1.1");

            // Одна спроба ще не блокує
            Assert.True(service.IsAllowed("192.168.1.1"));
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 8: LoginProtection_CountTests — 3 тести
    // Перевіряє коректність підрахунку невдалих спроб
    // та незалежність лічильників для різних IP
    // ══════════════════════════════════════════════════════════════════════════
    public class LoginProtection_CountTests
    {
        [Fact]
        public void GetFailedAttempts_ForNewIp_ReturnsZero()
        {
            var service = new LoginProtectionService();

            var count = service.GetFailedAttempts("10.0.0.1");

            Assert.Equal(0, count);
        }

        [Fact]
        public void GetFailedAttempts_AfterThreeAttempts_ReturnsThree()
        {
            var service = new LoginProtectionService();
            service.RegisterFailedAttempt("10.0.0.1");
            service.RegisterFailedAttempt("10.0.0.1");
            service.RegisterFailedAttempt("10.0.0.1");

            Assert.Equal(3, service.GetFailedAttempts("10.0.0.1"));
        }

        [Fact]
        public void GetFailedAttempts_DifferentIps_CountedSeparately()
        {
            var service = new LoginProtectionService();
            service.RegisterFailedAttempt("10.0.0.1");
            service.RegisterFailedAttempt("10.0.0.1");
            service.RegisterFailedAttempt("10.0.0.2");

            // Кожна IP має свій незалежний лічильник
            Assert.Equal(2, service.GetFailedAttempts("10.0.0.1"));
            Assert.Equal(1, service.GetFailedAttempts("10.0.0.2"));
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 9: LoginProtection_BlockTests — 3 тести
    // Перевіряє блокування після 5 спроб та що 4 спроби ще не блокують
    // ══════════════════════════════════════════════════════════════════════════
    public class LoginProtection_BlockTests
    {
        [Fact]
        public void IsAllowed_AfterFiveFailedAttempts_ReturnsFalse()
        {
            var service = new LoginProtectionService();
            for (int i = 0; i < 5; i++)
                service.RegisterFailedAttempt("172.16.0.1");

            // Після 5 спроб IP заблокована
            Assert.False(service.IsAllowed("172.16.0.1"));
        }

        [Fact]
        public void IsAllowed_AfterFourFailedAttempts_ReturnsTrue()
        {
            var service = new LoginProtectionService();
            for (int i = 0; i < 4; i++)
                service.RegisterFailedAttempt("172.16.0.1");

            // Чотири спроби ще не блокують
            Assert.True(service.IsAllowed("172.16.0.1"));
        }

        [Fact]
        public void GetRemainingBlockMinutes_AfterBlocking_ReturnsPositiveValue()
        {
            var service = new LoginProtectionService();
            for (int i = 0; i < 5; i++)
                service.RegisterFailedAttempt("172.16.0.1");

            // Час блокування більше нуля
            Assert.True(service.GetRemainingBlockMinutes("172.16.0.1") > 0);
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 10: LoginProtection_ResetTests — 2 тести
    // Перевіряє що успішний вхід скидає лічильник
    // і не впливає на інші IP
    // ══════════════════════════════════════════════════════════════════════════
    public class LoginProtection_ResetTests
    {
        [Fact]
        public void RegisterSuccessfulLogin_AfterFailedAttempts_ResetsCounter()
        {
            var service = new LoginProtectionService();
            service.RegisterFailedAttempt("192.168.0.5");
            service.RegisterFailedAttempt("192.168.0.5");
            service.RegisterFailedAttempt("192.168.0.5");

            // Успішний вхід скидає лічильник
            service.RegisterSuccessfulLogin("192.168.0.5");

            Assert.True(service.IsAllowed("192.168.0.5"));
            Assert.Equal(0, service.GetFailedAttempts("192.168.0.5"));
        }

        [Fact]
        public void RegisterSuccessfulLogin_DoesNotAffectOtherIps()
        {
            var service = new LoginProtectionService();
            service.RegisterFailedAttempt("192.168.0.5");
            service.RegisterFailedAttempt("192.168.0.6");
            service.RegisterFailedAttempt("192.168.0.6");

            // Скидаємо лише одну IP
            service.RegisterSuccessfulLogin("192.168.0.5");

            // Інша IP не зачеплена
            Assert.Equal(0, service.GetFailedAttempts("192.168.0.5"));
            Assert.Equal(2, service.GetFailedAttempts("192.168.0.6"));
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 11: LoginProtection_IsolationTests — 2 тести
    // Перевіряє незалежність блокування між різними IP-адресами
    // ══════════════════════════════════════════════════════════════════════════
    public class LoginProtection_IsolationTests
    {
        [Fact]
        public void BlockedIp_DoesNotAffectOtherIps()
        {
            var service = new LoginProtectionService();

            // Блокуємо першу IP
            for (int i = 0; i < 5; i++)
                service.RegisterFailedAttempt("1.1.1.1");

            // Друга IP не заблокована
            Assert.False(service.IsAllowed("1.1.1.1"));
            Assert.True(service.IsAllowed("2.2.2.2"));
        }

        [Fact]
        public void GetRemainingBlockMinutes_ForUnblockedIp_ReturnsZero()
        {
            var service = new LoginProtectionService();

            // IP без спроб має нульовий час блокування
            Assert.Equal(0, service.GetRemainingBlockMinutes("1.1.1.1"));
        }
    }
}