using Microsoft.AspNetCore.Mvc;

namespace train4.Controllers
{
    public abstract class BaseController : Controller
    {
        protected string? CurrentUserRole =>
            HttpContext.Session.GetString("user_role");

        // ← Додано: перевірка чи користувач залогінений
        protected bool IsLoggedIn() =>
            !string.IsNullOrEmpty(HttpContext.Session.GetString("db_user"));

        protected bool IsAdmin() => CurrentUserRole == "group_admins";
        protected bool IsManager() => CurrentUserRole == "group_managers" || CurrentUserRole == "group_admins";
        protected bool IsAccountant() => CurrentUserRole == "group_accountants" || CurrentUserRole == "group_admins";
        protected bool IsClient() => CurrentUserRole == "group_clients" || CurrentUserRole == "group_admins";

        protected IActionResult RedirectToHomeWithError(string message = "У вас немає прав доступу.")
        {
            TempData["ErrorMessage"] = message;
            return RedirectToAction("Index", "Home");
        }

        protected bool CheckAccess(params string[] allowedRoles)
        {
            if (string.IsNullOrEmpty(CurrentUserRole))
                return false;

            return allowedRoles.Contains(CurrentUserRole);
        }
    }
}

//using Microsoft.AspNetCore.Mvc;

//namespace train4.Controllers
//{
//    public abstract class BaseController : Controller
//    {
//        protected string? CurrentUserRole =>
//            HttpContext.Session.GetString("user_role");

//        protected bool IsAdmin() => CurrentUserRole == "group_admins";
//        protected bool IsManager() => CurrentUserRole == "group_managers" || CurrentUserRole == "group_admins";
//        protected bool IsAccountant() => CurrentUserRole == "group_accountants" || CurrentUserRole == "group_admins";
//        protected bool IsClient() => CurrentUserRole == "group_clients" || CurrentUserRole == "group_admins";

//        protected IActionResult RedirectToHomeWithError(string message = "У вас немає прав доступу.")
//        {
//            TempData["ErrorMessage"] = message;
//            return RedirectToAction("Index", "Home");
//        }

//        protected bool CheckAccess(params string[] allowedRoles)
//        {
//            if (string.IsNullOrEmpty(CurrentUserRole))
//                return false;

//            return allowedRoles.Contains(CurrentUserRole);
//        }
//    }
//}