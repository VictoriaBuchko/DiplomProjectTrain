using Microsoft.AspNetCore.Mvc;
using train4.Services.Interfaces;

namespace train4.Controllers
{
    public class ScheduleController : BaseController
    {
        private readonly ILogger<ScheduleController> _logger;
        private readonly IScheduleRouteService _scheduleRouteService;
        private readonly ITrainService _trainService;
        private readonly IStationService _stationService;

        public ScheduleController(
            ILogger<ScheduleController> logger,
            IScheduleRouteService scheduleRouteService,
            ITrainService trainService,
            IStationService stationService)
        {
            _logger = logger;
            _scheduleRouteService = scheduleRouteService;
            _trainService = trainService;
            _stationService = stationService;
        }

        // ─── ДОПОМІЖНИЙ МЕТОД ─────────────────────────────────────────────────────

        private IActionResult DenyAdmin() =>
            RedirectToAction("AccessDenied", "Account");

        // ─── СПИСОК РОЗКЛАДІВ ─────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> Index(
            int? trainId = null, DateTime? fromDate = null,
            DateTime? toDate = null, bool? isActive = null)
        {
            if (!IsAdmin()) return DenyAdmin();

            try
            {
                var schedules = (trainId.HasValue || fromDate.HasValue || toDate.HasValue || isActive.HasValue)
                    ? await _scheduleRouteService.GetSchedulesWithFiltersAsync(trainId, fromDate, toDate, isActive)
                    : await _scheduleRouteService.GetAllSchedulesAsync();

                ViewBag.Trains = await _scheduleRouteService.GetActiveTrainsAsync();
                ViewBag.SelectedTrainId = trainId;
                ViewBag.FromDate = fromDate;
                ViewBag.ToDate = toDate;
                ViewBag.IsActive = isActive;

                return View(schedules);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні списку розкладів");
                TempData["ErrorMessage"] = "Помилка при завантаженні розкладів";
                ViewBag.Trains = new List<Dictionary<string, object>>();
                return View(new List<Dictionary<string, object>>());
            }
        }

        // ─── СТВОРЕННЯ РОЗКЛАДУ ───────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> CreateSchedule()
        {
            if (!IsAdmin()) return DenyAdmin();

            try
            {
                ViewBag.Trains = await _scheduleRouteService.GetActiveTrainsAsync();
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при завантаженні потягів для створення розкладу");
                TempData["ErrorMessage"] = "Помилка при завантаженні даних";
                return RedirectToAction("Index");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateSchedule(
            int trainId, DateTime scheduleDate,
            string departureTime, string[] selectedDays)
        {
            if (!IsAdmin()) return DenyAdmin();

            // Збираємо всі помилки валідації, потім одна перевірка
            if (trainId <= 0)
                ModelState.AddModelError("", "Необхідно вибрати потяг");

            if (scheduleDate.Date < DateTime.Today)
                ModelState.AddModelError("", "Дата не може бути в минулому");

            if (!TimeSpan.TryParse(departureTime, out var parsedTime))
                ModelState.AddModelError("", "Невірний формат часу відправлення");

            if (selectedDays == null || selectedDays.Length == 0)
                ModelState.AddModelError("", "Необхідно вибрати хоча б один день тижня");

            if (!ModelState.IsValid)
                return await ReloadCreateScheduleView();

            try
            {
                var routeInfo = await _scheduleRouteService.GetTrainRouteAsync(trainId);
                if (!routeInfo.HasRoute)
                {
                    ModelState.AddModelError("",
                        $"Для потяга №{routeInfo.TrainNumber} не налаштовано маршрут. " +
                        "Спочатку створіть маршрут у розділі 'Маршрути'.");
                    return await ReloadCreateScheduleView();
                }

                var result = await _scheduleRouteService.CreateScheduleAsync(
                    trainId, scheduleDate, parsedTime, string.Join(",", selectedDays));

                if (result.Success)
                {
                    TempData["SuccessMessage"] = $"Розклад для потяга №{routeInfo.TrainNumber} успішно створено!";
                    return RedirectToAction("Index");
                }

                ModelState.AddModelError("", result.ErrorMessage);
                return await ReloadCreateScheduleView();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при створенні розкладу");
                ModelState.AddModelError("", "Сталася помилка при створенні розкладу");
                return await ReloadCreateScheduleView();
            }
        }

        // ─── РЕДАГУВАННЯ РОЗКЛАДУ ─────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> EditSchedule(int id)
        {
            if (!IsAdmin()) return DenyAdmin();

            try
            {
                var schedule = await _scheduleRouteService.GetScheduleByIdAsync(id);
                if (schedule == null)
                {
                    TempData["ErrorMessage"] = "Розклад не знайдено";
                    return RedirectToAction("Index");
                }

                var canEdit = await _scheduleRouteService.CanEditScheduleAsync(id);
                if (!canEdit.CanEdit)
                {
                    TempData["ErrorMessage"] = canEdit.Reason;
                    return RedirectToAction("Index");
                }

                ViewBag.Trains = await _scheduleRouteService.GetActiveTrainsAsync();
                ViewBag.CanEdit = canEdit;
                return View(schedule);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при завантаженні розкладу для редагування {ScheduleId}", id);
                TempData["ErrorMessage"] = "Помилка при завантаженні розкладу";
                return RedirectToAction("Index");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditSchedule(
            int id, int trainId, DateTime scheduleDate,
            string departureTime, string[] selectedDays)
        {
            if (!IsAdmin()) return DenyAdmin();

            try
            {
                var canEdit = await _scheduleRouteService.CanEditScheduleAsync(id);
                if (!canEdit.CanEdit)
                {
                    TempData["ErrorMessage"] = canEdit.Reason;
                    return RedirectToAction("Index");
                }

                // Збираємо всі помилки валідації, потім одна перевірка
                if (trainId <= 0)
                    ModelState.AddModelError("", "Необхідно вибрати потяг");

                if (scheduleDate.Date < DateTime.Today)
                    ModelState.AddModelError("", "Дата не може бути в минулому");

                if (!TimeSpan.TryParse(departureTime, out var parsedTime))
                    ModelState.AddModelError("", "Невірний формат часу відправлення");

                if (selectedDays == null || selectedDays.Length == 0)
                    ModelState.AddModelError("", "Необхідно вибрати хоча б один день тижня");

                if (!ModelState.IsValid)
                    return await ReloadEditScheduleView(id);

                var result = await _scheduleRouteService.UpdateScheduleAsync(
                    id, trainId, scheduleDate, parsedTime, string.Join(",", selectedDays));

                if (result.Success)
                {
                    TempData[string.IsNullOrEmpty(result.WarningMessage) ? "SuccessMessage" : "InfoMessage"] =
                        string.IsNullOrEmpty(result.WarningMessage) ? "Розклад успішно оновлено!" : result.WarningMessage;

                    return RedirectToAction("ScheduleDetails", new { id });
                }

                ModelState.AddModelError("", result.ErrorMessage);
                return await ReloadEditScheduleView(id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при редагуванні розкладу {ScheduleId}", id);
                ModelState.AddModelError("", "Сталася помилка при редагуванні розкладу");
                return await ReloadEditScheduleView(id);
            }
        }

        // ─── ДЕТАЛІ РОЗКЛАДУ ──────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> ScheduleDetails(int id)
        {
            if (!IsAdmin()) return DenyAdmin();

            try
            {
                var schedule = await _scheduleRouteService.GetScheduleDetailsAsync(id);
                if (schedule == null)
                {
                    TempData["ErrorMessage"] = "Розклад не знайдено";
                    return RedirectToAction("Index");
                }
                return View(schedule);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні деталей розкладу {ScheduleId}", id);
                TempData["ErrorMessage"] = "Помилка при завантаженні деталей розкладу";
                return RedirectToAction("Index");
            }
        }

        // ─── API (AJAX) ───────────────────────────────────────────────────────────

        // Отримання активних потягів — доступне без перевірки ролі (використовується в формах)
        [HttpGet]
        public async Task<IActionResult> GetActiveTrains()
        {
            try
            {
                var trains = await _scheduleRouteService.GetActiveTrainsAsync();
                return Json(trains);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні списку активних потягів");
                return Json(new List<object>());
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleScheduleStatus(int scheduleId)
        {
            if (!IsAdmin())
                return Json(new { success = false, message = "Немає доступу" });

            try
            {
                var result = await _scheduleRouteService.ToggleScheduleStatusAsync(scheduleId);

                return Json(result.Success
                    ? new
                    {
                        success = true,
                        message = result.Message,
                        newStatus = result.NewStatus,
                        statusText = result.NewStatus ? "Активний" : "Заморожений",
                        buttonText = result.NewStatus ? "Заморозити" : "Активувати",
                        buttonClass = result.NewStatus ? "btn-warning" : "btn-success"
                    }
                    : new
                    {
                        success = false,
                        message = result.Message,
                        newStatus = false,
                        statusText = "",
                        buttonText = "",
                        buttonClass = ""
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка зміни статусу розкладу {ScheduleId}", scheduleId);
                return Json(new { success = false, message = "Неочікувана помилка при зміні статусу розкладу" });
            }
        }

        // ─── ПРИВАТНІ ДОПОМІЖНІ МЕТОДИ ────────────────────────────────────────────

        private async Task<IActionResult> ReloadCreateScheduleView()
        {
            try
            {
                ViewBag.Trains = await _scheduleRouteService.GetActiveTrainsAsync();
            }
            catch
            {
                ViewBag.Trains = new List<Dictionary<string, object>>();
            }
            return View("CreateSchedule");
        }

        private async Task<IActionResult> ReloadEditScheduleView(int scheduleId)
        {
            try
            {
                var schedule = await _scheduleRouteService.GetScheduleByIdAsync(scheduleId);
                var canEdit = await _scheduleRouteService.CanEditScheduleAsync(scheduleId);
                ViewBag.Trains = await _scheduleRouteService.GetActiveTrainsAsync();
                ViewBag.CanEdit = canEdit;
                return View("EditSchedule", schedule);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при перезавантаженні форми редагування розкладу {ScheduleId}", scheduleId);
                TempData["ErrorMessage"] = "Помилка при завантаженні даних для редагування";
                return RedirectToAction("Index");
            }
        }
    }
}