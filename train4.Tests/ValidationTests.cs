using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Session;
using Moq;
using train4.Controllers;
using train4.Models;
using train4.Services.Implementation;
using train4.Services.Interfaces;
using Xunit;

namespace train4.Tests
{
    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 12: HomeController_ValidationTests — 4 тести
    // Перевіряє валідацію форми пошуку рейсів:
    // однакові станції та минула дата мають відхилятись
    // ══════════════════════════════════════════════════════════════════════════
    public class HomeController_ValidationTests
    {
        private HomeController CreateController()
        {
            var controller = new HomeController(
                Mock.Of<IStationService>(),
                Mock.Of<IScheduleService>(),
                Mock.Of<ITicketService>(),
                Mock.Of<ITrainService>(),
                Mock.Of<Microsoft.Extensions.Logging.ILogger<HomeController>>());

            var httpContext = new DefaultHttpContext();
            httpContext.Features.Set<ISessionFeature>(
                new SessionFeature { Session = new MockSession() });

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            };
            controller.TempData = new TempDataDictionary(
                httpContext, Mock.Of<ITempDataProvider>());

            return controller;
        }

        [Fact]
        public void Search_WithSameStations_AddsModelError()
        {
            // Arrange
            var controller = CreateController();

            // Act — однакові станції відправлення і прибуття
            controller.Index("Одеса", "Одеса", DateTime.Today.AddDays(1));

            // Assert — ModelState має містити помилку
            Assert.False(controller.ModelState.IsValid);
        }

        [Fact]
        public void Search_WithPastDate_AddsModelError()
        {
            // Arrange
            var controller = CreateController();

            // Act — дата в минулому
            controller.Index("Одеса", "Київ", DateTime.Today.AddDays(-1));

            // Assert — дата в минулому не дозволена
            Assert.False(controller.ModelState.IsValid);
        }

        [Fact]
        public void Search_WithValidData_ModelStateIsValid()
        {
            // Arrange
            var controller = CreateController();

            // Act — коректні дані: різні станції і майбутня дата
            controller.Index("Одеса", "Київ", DateTime.Today.AddDays(1));

            // Assert — помилок валідації немає
            Assert.True(controller.ModelState.IsValid);
        }

        [Fact]
        public void Search_WithTodayDate_ModelStateIsValid()
        {
            // Arrange
            var controller = CreateController();

            // Act — дата сьогодні ще дозволена
            controller.Index("Одеса", "Харків", DateTime.Today);

            // Assert
            Assert.True(controller.ModelState.IsValid);
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 13: HomeController_SearchEdgeCaseTests — 4 тести
    // Додаткові граничні випадки валідації пошуку рейсів
    // ══════════════════════════════════════════════════════════════════════════
    public class HomeController_SearchEdgeCaseTests
    {
        private HomeController CreateController()
        {
            var controller = new HomeController(
                Mock.Of<IStationService>(),
                Mock.Of<IScheduleService>(),
                Mock.Of<ITicketService>(),
                Mock.Of<ITrainService>(),
                Mock.Of<Microsoft.Extensions.Logging.ILogger<HomeController>>());

            var httpContext = new DefaultHttpContext();
            httpContext.Features.Set<ISessionFeature>(
                new SessionFeature { Session = new MockSession() });

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            };
            controller.TempData = new TempDataDictionary(
                httpContext, Mock.Of<ITempDataProvider>());

            return controller;
        }

        [Fact]
        public void Search_FromOdesaToOdesa_IsInvalid()
        {
            // Arrange
            var controller = CreateController();

            // Act — типовий кейс: обидві станції «Одеса»
            controller.Index("Одеса", "Одеса", DateTime.Today.AddDays(3));

            // Assert
            Assert.False(controller.ModelState.IsValid);
        }

        [Fact]
        public void Search_DateYesterday_IsInvalid()
        {
            // Arrange
            var controller = CreateController();

            // Act — вчорашня дата
            controller.Index("Одеса", "Харків", DateTime.Today.AddDays(-1));

            // Assert
            Assert.False(controller.ModelState.IsValid);
        }

        [Fact]
        public void Search_DateTomorrow_IsValid()
        {
            // Arrange
            var controller = CreateController();

            // Act — завтрашня дата завжди дозволена
            controller.Index("Київ", "Львів", DateTime.Today.AddDays(1));

            // Assert
            Assert.True(controller.ModelState.IsValid);
        }

        [Fact]
        public void Search_DifferentStationsWithFutureDate_IsValid()
        {
            // Arrange
            var controller = CreateController();

            // Act — абсолютно коректний запит
            controller.Index("Одеса", "Харків", DateTime.Today.AddDays(7));

            // Assert
            Assert.True(controller.ModelState.IsValid);
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 14: AccountController_RegistrationValidationTests — 4 тести
    // Перевіряє валідацію форми реєстрації:
    // паролі не збігаються, порожня платіжна інформація,
    // одночасно дві помилки
    // ══════════════════════════════════════════════════════════════════════════
    public class AccountController_RegistrationValidationTests
    {
        private AccountController CreateController()
        {
            var controller = new AccountController(
                Mock.Of<Microsoft.Extensions.Logging.ILogger<AccountController>>(),
                Mock.Of<IAuthenticationService>(),
                Mock.Of<ITicketService>(),
                Mock.Of<LoginProtectionService>());

            var httpContext = new DefaultHttpContext();
            httpContext.Features.Set<ISessionFeature>(
                new SessionFeature { Session = new MockSession() });

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            };
            controller.TempData = new TempDataDictionary(
                httpContext, Mock.Of<ITempDataProvider>());

            return controller;
        }

        [Fact]
        public void Register_WhenPasswordsDoNotMatch_AddsModelError()
        {
            // Arrange
            var controller = CreateController();
            var client = new Client
            {
                client_name = "Вікторія",
                client_surname = "Бучко",
                client_patronymic = "Ігорівна",
                login = "victoria_b",
                payment_info = "1234 5678 9012 3456"
            };

            // Act — пароль і підтвердження не збігаються
            controller.Register(client,
                password: "Password123",
                confirmPassword: "Password456");

            // Assert — ModelState невалідний
            Assert.False(controller.ModelState.IsValid);
        }

        [Fact]
        public void Register_WhenPaymentInfoEmpty_AddsModelError()
        {
            // Arrange
            var controller = CreateController();
            var client = new Client
            {
                client_name = "Вікторія",
                client_surname = "Бучко",
                client_patronymic = "Ігорівна",
                login = "victoria_b",
                payment_info = ""  // порожня платіжна інформація
            };

            // Act
            controller.Register(client,
                password: "Password123",
                confirmPassword: "Password123");

            // Assert — платіжна інформація обов'язкова
            Assert.False(controller.ModelState.IsValid);
        }

        [Fact]
        public void Register_WhenPasswordsMatch_NoPasswordError()
        {
            // Arrange
            var controller = CreateController();
            var client = new Client
            {
                client_name = "Вікторія",
                client_surname = "Бучко",
                client_patronymic = "Ігорівна",
                login = "victoria_b",
                payment_info = "1234 5678 9012 3456"
            };

            // Act — паролі збігаються
            controller.Register(client,
                password: "Password123",
                confirmPassword: "Password123");

            // Assert — помилки про паролі немає
            var passwordErrors = controller.ModelState
                .Where(x => x.Value.Errors
                    .Any(e => e.ErrorMessage.Contains("Паролі")))
                .ToList();
            Assert.Empty(passwordErrors);
        }

        [Fact]
        public void Register_WhenBothErrors_AddsBothModelErrors()
        {
            // Arrange
            var controller = CreateController();
            var client = new Client
            {
                client_name = "Вікторія",
                client_surname = "Бучко",
                client_patronymic = "Ігорівна",
                login = "victoria_b",
                payment_info = ""  // порожня платіжна інформація
            };

            // Act — і паролі не збігаються і платіжна інформація порожня
            controller.Register(client,
                password: "Password123",
                confirmPassword: "Password456");

            // Assert — обидві помилки присутні
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ErrorCount >= 2);
        }
    }
}