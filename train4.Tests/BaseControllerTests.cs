using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Session;
using Moq;
using train4.Controllers;
using Xunit;

namespace train4.Tests
{
    // ─── ТЕСТОВИЙ КОНТРОЛЕР ───────────────────────────────────────────────────
    // BaseController є абстрактним — створюємо мінімальну реалізацію
    // виключно для тестування його захищених методів
    public class TestableController : BaseController
    {
        public bool TestIsLoggedIn() => IsLoggedIn();
        public bool TestIsAdmin() => IsAdmin();
        public bool TestIsManager() => IsManager();
        public bool TestIsAccountant() => IsAccountant();
        public bool TestIsClient() => IsClient();

        public IActionResult TestRedirectToHomeWithError(string message)
            => RedirectToHomeWithError(message);
    }

    // ─── ПІДРОБЛЕНА СЕСІЯ ─────────────────────────────────────────────────────
    // Замінює реальну ASP.NET Core сесію словником у пам'яті
    // щоб тести не потребували запущеного веб-сервера
    public class MockSession : ISession
    {
        private readonly Dictionary<string, byte[]> _store = new();
        public bool IsAvailable => true;
        public string Id => "test-session-id";
        public IEnumerable<string> Keys => _store.Keys;
        public void Set(string key, byte[] value) => _store[key] = value;
        public bool TryGetValue(string key, out byte[] value) =>
            _store.TryGetValue(key, out value!);
        public void Remove(string key) => _store.Remove(key);
        public void Clear() => _store.Clear();
        public Task LoadAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task CommitAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    // ─── ДОПОМІЖНИЙ КЛАС ──────────────────────────────────────────────────────
    // Налаштовує контролер із підробленою сесією для кожного тесту
    public static class ControllerTestHelper
    {
        public static TestableController CreateWithRole(
            string? role, string? dbUser = null)
        {
            var session = new MockSession();
            if (role != null)
                session.SetString("user_role", role);
            if (dbUser != null)
                session.SetString("db_user", dbUser);

            var httpContext = new DefaultHttpContext();
            httpContext.Features.Set<ISessionFeature>(
                new SessionFeature { Session = session });

            var tempData = new TempDataDictionary(
                httpContext, Mock.Of<ITempDataProvider>());

            var controller = new TestableController();
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            };
            controller.TempData = tempData;
            return controller;
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 1: IsAdminTests — 4 тести
    // Перевіряє метод IsAdmin() для різних значень ролі
    // ══════════════════════════════════════════════════════════════════════════
    public class IsAdminTests
    {
        [Fact]
        public void IsAdmin_WhenRoleIsGroupAdmins_ReturnsTrue()
        {
            var controller = ControllerTestHelper.CreateWithRole("group_admins");
            Assert.True(controller.TestIsAdmin());
        }

        [Fact]
        public void IsAdmin_WhenRoleIsGroupClients_ReturnsFalse()
        {
            var controller = ControllerTestHelper.CreateWithRole("group_clients");
            Assert.False(controller.TestIsAdmin());
        }

        [Fact]
        public void IsAdmin_WhenRoleIsGroupManagers_ReturnsFalse()
        {
            var controller = ControllerTestHelper.CreateWithRole("group_managers");
            Assert.False(controller.TestIsAdmin());
        }

        [Fact]
        public void IsAdmin_WhenRoleIsNull_ReturnsFalse()
        {
            var controller = ControllerTestHelper.CreateWithRole(null);
            Assert.False(controller.TestIsAdmin());
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 2: IsManagerTests — 3 тести
    // Перевіряє метод IsManager() та права адміна на роль менеджера
    // ══════════════════════════════════════════════════════════════════════════
    public class IsManagerTests
    {
        [Fact]
        public void IsManager_WhenRoleIsGroupManagers_ReturnsTrue()
        {
            var controller = ControllerTestHelper.CreateWithRole("group_managers");
            Assert.True(controller.TestIsManager());
        }

        [Fact]
        public void IsManager_WhenRoleIsGroupAdmins_ReturnsTrue()
        {
            // Адміністратор має права менеджера
            var controller = ControllerTestHelper.CreateWithRole("group_admins");
            Assert.True(controller.TestIsManager());
        }

        [Fact]
        public void IsManager_WhenRoleIsGroupClients_ReturnsFalse()
        {
            var controller = ControllerTestHelper.CreateWithRole("group_clients");
            Assert.False(controller.TestIsManager());
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 3: IsAccountantTests — 3 тести
    // Перевіряє метод IsAccountant() та права адміна на роль бухгалтера
    // ══════════════════════════════════════════════════════════════════════════
    public class IsAccountantTests
    {
        [Fact]
        public void IsAccountant_WhenRoleIsGroupAccountants_ReturnsTrue()
        {
            var controller = ControllerTestHelper.CreateWithRole("group_accountants");
            Assert.True(controller.TestIsAccountant());
        }

        [Fact]
        public void IsAccountant_WhenRoleIsGroupAdmins_ReturnsTrue()
        {
            // Адміністратор має права бухгалтера
            var controller = ControllerTestHelper.CreateWithRole("group_admins");
            Assert.True(controller.TestIsAccountant());
        }

        [Fact]
        public void IsAccountant_WhenRoleIsGroupManagers_ReturnsFalse()
        {
            var controller = ControllerTestHelper.CreateWithRole("group_managers");
            Assert.False(controller.TestIsAccountant());
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 4: IsLoggedInTests — 3 тести
    // Перевіряє метод IsLoggedIn() через наявність db_user у сесії
    // ══════════════════════════════════════════════════════════════════════════
    public class IsLoggedInTests
    {
        [Fact]
        public void IsLoggedIn_WhenDbUserInSession_ReturnsTrue()
        {
            var controller = ControllerTestHelper.CreateWithRole(
                "group_clients", dbUser: "victoria_b");
            Assert.True(controller.TestIsLoggedIn());
        }

        [Fact]
        public void IsLoggedIn_WhenNoDbUserInSession_ReturnsFalse()
        {
            var controller = ControllerTestHelper.CreateWithRole(
                "group_clients", dbUser: null);
            Assert.False(controller.TestIsLoggedIn());
        }

        [Fact]
        public void IsLoggedIn_WhenSessionEmpty_ReturnsFalse()
        {
            var controller = ControllerTestHelper.CreateWithRole(null, dbUser: null);
            Assert.False(controller.TestIsLoggedIn());
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 5: AdminPrivilegesTests — 3 тести
    // Перевіряє що адмін входить до всіх ролей,
    // а клієнт і бухгалтер ізольовані від чужих ролей
    // ══════════════════════════════════════════════════════════════════════════
    public class AdminPrivilegesTests
    {
        [Fact]
        public void Admin_HasAccessToAllRoles()
        {
            var controller = ControllerTestHelper.CreateWithRole("group_admins");

            Assert.True(controller.TestIsAdmin(), "Адмін має бути IsAdmin");
            Assert.True(controller.TestIsManager(), "Адмін має бути IsManager");
            Assert.True(controller.TestIsAccountant(), "Адмін має бути IsAccountant");
            Assert.True(controller.TestIsClient(), "Адмін має бути IsClient");
        }

        [Fact]
        public void Client_HasAccessOnlyToClientRole()
        {
            var controller = ControllerTestHelper.CreateWithRole("group_clients");

            Assert.False(controller.TestIsAdmin());
            Assert.False(controller.TestIsManager());
            Assert.False(controller.TestIsAccountant());
            Assert.True(controller.TestIsClient());
        }

        [Fact]
        public void Accountant_HasAccessOnlyToAccountantRole()
        {
            var controller = ControllerTestHelper.CreateWithRole("group_accountants");

            Assert.False(controller.TestIsAdmin());
            Assert.False(controller.TestIsManager());
            Assert.True(controller.TestIsAccountant());
            Assert.False(controller.TestIsClient());
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // ГРУПА 6: RedirectToHomeWithErrorTests — 2 тести
    // Перевіряє що RedirectToHomeWithError повертає редирект
    // на Home/Index і зберігає повідомлення у TempData
    // ══════════════════════════════════════════════════════════════════════════
    public class RedirectToHomeWithErrorTests
    {
        [Fact]
        public void RedirectToHomeWithError_ReturnsRedirectToHome()
        {
            var controller = ControllerTestHelper.CreateWithRole("group_clients");

            var result = controller.TestRedirectToHomeWithError("Немає прав доступу.");

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Equal("Home", redirect.ControllerName);
        }

        [Fact]
        public void RedirectToHomeWithError_SetsErrorMessageInTempData()
        {
            var controller = ControllerTestHelper.CreateWithRole("group_clients");
            const string message = "У вас немає прав доступу до панелі адміністратора.";

            controller.TestRedirectToHomeWithError(message);

            Assert.Equal(message, controller.TempData["ErrorMessage"]);
        }
    }
}