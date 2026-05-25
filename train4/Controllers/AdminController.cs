using Microsoft.AspNetCore.Mvc;
using train4.Models;
using train4.Services.Interfaces;

namespace train4.Controllers
{
    public class AdminController : BaseController
    {
        private readonly ILogger<AdminController> _logger;
        private readonly ITrainService _trainService;
        private readonly IStationService _stationService;
        private readonly IScheduleService _scheduleService;
        private readonly IAnalyticsService _analyticsService;

        public AdminController(
            ILogger<AdminController> logger,
            ITrainService trainService,
            IStationService stationService,
            IScheduleService scheduleService,
            IAnalyticsService analyticsService)
        {
            _logger = logger;
            _trainService = trainService;
            _stationService = stationService;
            _scheduleService = scheduleService;
            _analyticsService = analyticsService;
        }

        // ─── ДОПОМІЖНИЙ МЕТОД ─────────────────────────────────────────────────────

        // Уніфікований редирект для відмови в доступі адміну
        private IActionResult DenyAdmin() =>
            RedirectToAction("AccessDenied", "Account");

        // ─── ГОЛОВНА СТОРІНКА ─────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (!IsAdmin()) return DenyAdmin();

            var trains = await _trainService.GetAllTrainsAsync();
            return View(trains);
        }

        [HttpGet]
        public IActionResult AdminMenu()
        {
            if (!IsAdmin()) return DenyAdmin();
            return View();
        }

        // ─── ПОТЯГИ ───────────────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> CreateTrain()
        {
            if (!IsAdmin()) return DenyAdmin();

            ViewBag.CarriageTypes = await _trainService.GetAllCarriageTypesAsync();
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> CreateTrain(
            int trainNumber, int carriageCount,
            List<int> carriageTypeIds, List<int> carriageNumbers)
        {
            if (!IsAdmin()) return DenyAdmin();

            if (carriageTypeIds == null || carriageTypeIds.Count == 0)
                ModelState.AddModelError("", "Необхідно вказати типи вагонів та їх номери");

            if (carriageTypeIds?.Count != carriageCount || carriageNumbers?.Count != carriageCount)
                ModelState.AddModelError("", "Кількість типів вагонів та їх номерів повинна відповідати загальній кількості вагонів");

            if (!ModelState.IsValid)
            {
                ViewBag.CarriageTypes = await _trainService.GetAllCarriageTypesAsync();
                return View();
            }

            try
            {
                var result = await _trainService.CreateTrainWithCarriagesAsync(
                    trainNumber, carriageTypeIds!.ToArray(), carriageNumbers!.ToArray());

                if (result.Success)
                {
                    TempData["SuccessMessage"] = "Потяг успішно створено!";
                    return RedirectToAction("Index");
                }

                ModelState.AddModelError("", result.ErrorMessage);
                ViewBag.CarriageTypes = await _trainService.GetAllCarriageTypesAsync();
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при створенні потяга");
                ModelState.AddModelError("", "Сталася помилка при створенні потяга");
                ViewBag.CarriageTypes = await _trainService.GetAllCarriageTypesAsync();
                return View();
            }
        }

        [HttpGet]
        public async Task<IActionResult> TrainDetails(int id)
        {
            if (!IsAdmin()) return DenyAdmin();

            var (train, seatCounts) = await _trainService.GetTrainDetailsAsync(id);
            if (train == null)
                return NotFound();

            ViewBag.SeatCounts = seatCounts;
            return View(train);
        }

        [HttpGet]
        public async Task<IActionResult> EditTrain(int id)
        {
            if (!IsAdmin()) return DenyAdmin();

            try
            {
                var (train, carriages) = await _trainService.GetTrainForEditAsync(id);
                if (train == null)
                {
                    TempData["ErrorMessage"] = "Потяг не знайдено";
                    return RedirectToAction("Index");
                }

                ViewBag.CarriageTypes = await _trainService.GetAllCarriageTypesAsync();
                ViewBag.ExistingCarriages = carriages;
                ViewBag.CarriagesWithBookings = await _trainService.GetCarriagesWithBookingsAsync(id);

                return View(train);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні потяга для редагування {Id}", id);
                TempData["ErrorMessage"] = "Помилка при завантаженні потяга для редагування";
                return RedirectToAction("Index");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditTrain(
            int id, int trainNumber,
            int[] carriageTypeIds, int[] carriageNumbers, int[] existingCarriageIds)
        {
            if (!IsAdmin()) return DenyAdmin();

            try
            {
                // Валідація
                if (trainNumber <= 0)
                    ModelState.AddModelError("", "Номер потяга має бути більше 0");

                if (carriageTypeIds == null || carriageTypeIds.Length == 0)
                    ModelState.AddModelError("", "Потяг має мати хоча б один вагон");

                if (carriageTypeIds?.Length != carriageNumbers?.Length)
                    ModelState.AddModelError("", "Кількість типів вагонів не відповідає кількості номерів");

                if (carriageNumbers != null && carriageNumbers.Length != carriageNumbers.Distinct().Count())
                    ModelState.AddModelError("", "Номери вагонів повинні бути унікальними");

                if (!ModelState.IsValid)
                    return await ReloadEditTrainView(id);

                // Вирівнюємо масив existingCarriageIds до довжини carriageTypeIds
                existingCarriageIds ??= new int[carriageTypeIds!.Length];
                if (existingCarriageIds.Length != carriageTypeIds!.Length)
                {
                    var aligned = new int[carriageTypeIds.Length];
                    Array.Copy(existingCarriageIds, aligned,
                        Math.Min(existingCarriageIds.Length, carriageTypeIds.Length));
                    existingCarriageIds = aligned;
                }

                var carriageData = carriageTypeIds.Select((typeId, i) =>
                {
                    var carriage = new Dictionary<string, object>
                    {
                        ["carriage_type_id"] = typeId,
                        ["carriage_number"] = carriageNumbers![i]
                    };
                    if (existingCarriageIds[i] > 0)
                        carriage["train_carriage_types_id"] = existingCarriageIds[i];
                    return carriage;
                }).ToList();

                var result = await _trainService.UpdateTrainAsync(id, trainNumber, carriageData);

                if (result.Success)
                {
                    TempData["SuccessMessage"] = string.IsNullOrEmpty(result.ErrorMessage)
                        ? $"Потяг №{trainNumber} успішно оновлено"
                        : result.ErrorMessage; // попередження (наприклад, часткове оновлення)
                    return RedirectToAction("Index");
                }

                TempData["ErrorMessage"] = result.ErrorMessage;
                return await ReloadEditTrainView(id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при оновленні потяга {Id}", id);
                TempData["ErrorMessage"] = "Неочікувана помилка при оновленні потяга";
                return await ReloadEditTrainView(id);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleTrainStatus(int trainId)
        {
            if (!IsAdmin())
                return Json(new { success = false, message = "Немає доступу" });

            try
            {
                var result = await _trainService.ToggleTrainStatusAsync(trainId);

                return Json(result.Success
                    ? new
                    {
                        success = true,
                        message = result.Message,
                        newStatus = result.NewStatus,
                        statusText = result.NewStatus ? "Активний" : "Неактивний",
                        buttonText = result.NewStatus ? "Деактивувати" : "Активувати",
                        buttonClass = result.NewStatus ? "btn-danger" : "btn-success"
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
                _logger.LogError(ex, "Помилка зміни статусу потяга {TrainId}", trainId);
                return Json(new { success = false, message = "Неочікувана помилка при зміні статусу потяга" });
            }
        }

        private async Task<IActionResult> ReloadEditTrainView(int trainId)
        {
            try
            {
                var (train, carriages) = await _trainService.GetTrainForEditAsync(trainId);
                ViewBag.CarriageTypes = await _trainService.GetAllCarriageTypesAsync();
                ViewBag.ExistingCarriages = carriages ?? new List<Dictionary<string, object>>();
                ViewBag.CarriagesWithBookings = await _trainService.GetCarriagesWithBookingsAsync(trainId);
                return View("EditTrain", train);
            }
            catch
            {
                return RedirectToAction("Index");
            }
        }

        // ─── МАРШРУТИ ─────────────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> RouteIndex()
        {
            if (!IsAdmin()) return DenyAdmin();

            var trains = await _trainService.GetAllTrainsAsync();
            return View(trains);
        }

        [HttpGet]
        public async Task<IActionResult> RouteDetails(int trainId)
        {
            if (!IsAdmin()) return DenyAdmin();

            var (trainNumber, route) = await _scheduleService.GetRouteByTrainIdAsync(trainId);
            ViewBag.TrainNumber = trainNumber;
            return View(route);
        }

        [HttpGet]
        public async Task<IActionResult> CreateRoute()
        {
            if (!IsAdmin()) return DenyAdmin();

            ViewBag.Trains = await _trainService.GetAllTrainsAsync();
            ViewBag.Stations = await _stationService.GetAllStationsAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateRoute(int trainId, List<int> stationIds)
        {
            if (!IsAdmin()) return DenyAdmin();

            if (stationIds == null || stationIds.Count < 2)
            {
                TempData["ErrorMessage"] = "Маршрут повинен містити щонайменше дві станції.";
                return RedirectToAction("CreateRoute");
            }

            var result = await _scheduleService.CreateRouteAsync(trainId, stationIds);

            if (result.Success)
            {
                TempData["SuccessMessage"] = "Маршрут успішно створено!";
                return RedirectToAction("RouteIndex");
            }

            TempData["ErrorMessage"] = "Помилка створення маршруту: " + result.ErrorMessage;
            return RedirectToAction("CreateRoute");
        }

        [HttpGet]
        public async Task<IActionResult> EditRoute(int trainId)
        {
            if (!IsAdmin()) return DenyAdmin();

            try
            {
                var (route, canFullyEdit) = await _scheduleService.GetRouteWithEditPermissionAsync(trainId);

                if (route == null || route.Count == 0)
                {
                    TempData["ErrorMessage"] = "Маршрут для цього потяга не знайдено.";
                    return RedirectToAction("RouteIndex");
                }

                var trains = await _trainService.GetAllTrainsAsync();
                var currentTrain = trains.FirstOrDefault(t => t.train_id == trainId);

                ViewBag.TrainId = trainId;
                ViewBag.TrainNumber = currentTrain?.train_number ?? trainId;
                ViewBag.CanFullyEdit = canFullyEdit;

                return View(route);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при завантаженні маршруту для редагування, потяг {TrainId}", trainId);
                TempData["ErrorMessage"] = "Помилка при завантаженні маршруту для редагування.";
                return RedirectToAction("RouteIndex");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditRoute(int trainId, List<StationSequence> updatedRoute)
        {
            if (!IsAdmin()) return DenyAdmin();

            try
            {
                // Прибираємо помилки ModelState для навігаційних властивостей (вони не редагуються)
                var navKeys = ModelState.Keys.Where(k =>
                    k.Contains("NextStation") || k.Contains("PreviousStation") ||
                    k.Contains("NextStations") || k.Contains("PreviousStations") ||
                    k.Contains("Train.") || k.Contains("Stations.")).ToList();

                foreach (var key in navKeys)
                    ModelState.Remove(key);

                if (updatedRoute == null || updatedRoute.Count == 0)
                {
                    TempData["ErrorMessage"] = "Маршрут не може бути порожнім.";
                    return RedirectToAction("EditRoute", new { trainId });
                }

                if (!ModelState.IsValid)
                {
                    TempData["ErrorMessage"] = "Некоректні дані для оновлення маршруту.";
                    return RedirectToAction("EditRoute", new { trainId });
                }

                var success = await _scheduleService.UpdateRouteDurationsAndPricesAsync(trainId, updatedRoute);

                if (success)
                {
                    TempData["SuccessMessage"] = "Маршрут успішно оновлено!";
                    return RedirectToAction("RouteDetails", new { trainId });
                }

                TempData["ErrorMessage"] = "Помилка при оновленні маршруту.";
                return RedirectToAction("EditRoute", new { trainId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Виняток при редагуванні маршруту для потяга {TrainId}", trainId);
                TempData["ErrorMessage"] = "Неочікувана помилка при оновленні маршруту.";
                return RedirectToAction("EditRoute", new { trainId });
            }
        }

        // ─── СТАНЦІЇ ──────────────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> ManageStations()
        {
            if (!IsAdmin()) return DenyAdmin();

            var stations = await _stationService.GetAllStationsAsync();
            return View(stations);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddStation(string newStationName)
        {
            if (!IsAdmin()) return DenyAdmin();

            if (string.IsNullOrWhiteSpace(newStationName))
            {
                TempData["ErrorMessage"] = "Назва станції не може бути порожньою.";
                return RedirectToAction("ManageStations");
            }

            TempData["ResultMessage"] = await _stationService.AddStationAsync(newStationName.Trim());
            return RedirectToAction("ManageStations");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteStation(int stationId)
        {
            if (!IsAdmin()) return DenyAdmin();

            TempData["ResultMessage"] = await _stationService.DeleteStationAsync(stationId);
            return RedirectToAction("ManageStations");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStationName(int stationId, string newName)
        {
            if (!IsAdmin()) return DenyAdmin();

            if (string.IsNullOrWhiteSpace(newName))
            {
                TempData["ErrorMessage"] = "Назва станції не може бути порожньою.";
                return RedirectToAction("ManageStations");
            }

            TempData["ResultMessage"] = await _stationService.UpdateStationNameAsync(stationId, newName.Trim());
            return RedirectToAction("ManageStations");
        }

        // ─── АНАЛІТИКА ────────────────────────────────────────────────────────────

        [HttpGet]
        public IActionResult Analytics()
        {
            if (!IsAdmin()) return DenyAdmin();
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Analytics(DateTime startDate, DateTime endDate)
        {
            if (!IsAdmin()) return DenyAdmin();

            ViewBag.Start = startDate;
            ViewBag.End = endDate;
            ViewBag.TopFilled = await _analyticsService.GetTopFilledRoutesAsync(startDate, endDate);
            ViewBag.TopIncome = await _analyticsService.GetTopIncomeRoutesAsync(startDate, endDate);
            ViewBag.PopularRoutes = await _analyticsService.GetMostPopularRoutesAsync(startDate, endDate);

            return View();
        }
    }
}