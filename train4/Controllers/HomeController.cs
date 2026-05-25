using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using train4.Models;
using train4.Services.Interfaces;

namespace train4.Controllers
{
    public class HomeController : BaseController
    {
        private readonly IStationService _stationService;
        private readonly IScheduleService _scheduleService;
        private readonly ITicketService _ticketService;
        private readonly ITrainService _trainService;
        private readonly ILogger<HomeController> _logger;

        public HomeController(
            IStationService stationService,
            IScheduleService scheduleService,
            ITicketService ticketService,
            ITrainService trainService,
            ILogger<HomeController> logger)
        {
            _stationService = stationService;
            _scheduleService = scheduleService;
            _ticketService = ticketService;
            _trainService = trainService;
            _logger = logger;
        }

        // ─── ГОЛОВНА СТОРІНКА ─────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            ViewBag.Stations = await _stationService.GetAllStationsAsync();
            ViewBag.IsLoggedIn = IsLoggedIn();
            ViewBag.UserRole = CurrentUserRole;
            return View();
        }

        [HttpPost]
        public IActionResult Index(string fromStation, string toStation, DateTime date)
        {
            if (fromStation == toStation)
                ModelState.AddModelError("", "Станції не можуть бути однаковими.");

            if (date < DateTime.Today)
                ModelState.AddModelError("", "Дата поїздки не може бути раніше сьогодні.");

            if (!ModelState.IsValid)
                return RedirectToAction("Index");

            return RedirectToAction("Schedule",
                new { fromStation, toStation, date = date.ToString("yyyy-MM-dd") });
        }

        // ─── РОЗКЛАД ──────────────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> Schedule(
            string fromStation, string toStation, DateTime date)
        {
            if (date == DateTime.MinValue || date == default)
            {
                _logger.LogWarning("Отримана некоректна дата: {Date}", date);
                return RedirectToAction("Index");
            }

            var results = await _scheduleService.SearchSchedulesAsync(fromStation, toStation, date);

            var fromStationId = await _stationService.GetStationIdByNameAsync(fromStation);
            var toStationId = await _stationService.GetStationIdByNameAsync(toStation);

            ViewBag.From = fromStation;
            ViewBag.To = toStation;
            ViewBag.Date = date.ToString("yyyy-MM-dd");
            ViewBag.FromStationId = fromStationId;
            ViewBag.ToStationId = toStationId;
            ViewBag.IsLoggedIn = IsLoggedIn();

            return View(results);
        }

        // ─── МІСЦЯ ────────────────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> Seats(
            int trainId, DateTime travelDate, int fromStationId, int toStationId)
        {
            // ViewBag заповнюємо до перевірки seatsData —
            // щоб View не падав при зверненні до ViewBag.TrainId тощо
            ViewBag.TrainId = trainId;
            ViewBag.TravelDate = travelDate.ToString("yyyy-MM-dd");
            ViewBag.TravelDateFormatted = travelDate.ToString("dd.MM.yyyy");
            ViewBag.TravelDateISO = travelDate.ToString("yyyy-MM-dd");
            ViewBag.FromStationId = fromStationId;
            ViewBag.ToStationId = toStationId;

            if (travelDate == DateTime.MinValue || travelDate == default)
            {
                _logger.LogError("Отримана некоректна дата поїздки: {TravelDate}", travelDate);
                return RedirectToAction("Index");
            }

            try
            {
                var trainInfo = await _trainService.GetTrainByIdAsync(trainId);
                ViewBag.TrainNumber = trainInfo?.train_number ?? trainId;

                var seatsData = await _ticketService.GetSeatsWithDetailsAsync(
                    trainId, travelDate, fromStationId, toStationId);

                if (seatsData == null || !seatsData.Any())
                {
                    ViewBag.NoSeatsMessage = "Немає інформації про місця для вказаного поїзда або дати.";
                    return View(new List<Seat>());
                }

                var seats = seatsData.Select(data => new Seat
                {
                    seat_id = Convert.ToInt32(data["seat_id"]),
                    seat_number = Convert.ToInt32(data["seat_number"]),
                    train_carriage_types_id = Convert.ToInt32(data["train_carriage_types_id"])
                }).ToList();

                ViewBag.SeatsData = seatsData;
                return View(seats);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні місць для поїзда {TrainId} на дату {TravelDate}",
                    trainId, travelDate);
                ViewBag.NoSeatsMessage = "Виникла помилка при завантаженні інформації про місця.";
                return View(new List<Seat>());
            }
        }

        // Використовується в деяких View для початкового вибору місць
        [HttpGet]
        public async Task<ActionResult> SelectSeats(
            int trainId, DateTime travelDate, int fromStationId, int toStationId)
        {
            var seatsWithDetails = await _ticketService.GetSeatsWithDetailsAsync(
                trainId, travelDate, fromStationId, toStationId);

            ViewBag.SeatsData = seatsWithDetails;
            ViewBag.TrainId = trainId;
            ViewBag.TravelDate = travelDate.ToString("yyyy-MM-dd");
            ViewBag.FromStationId = fromStationId;
            ViewBag.ToStationId = toStationId;

            return View();
        }

        // ─── API (AJAX) ───────────────────────────────────────────────────────────

        // Перевірка доступності конкретного місця
        [HttpGet]
        public async Task<IActionResult> CheckSeatAvailability(
            int seatId, int trainId, DateTime travelDate, int fromStationId, int toStationId)
        {
            try
            {
                var seatsData = await _ticketService.GetSeatsWithDetailsAsync(
                    trainId, travelDate, fromStationId, toStationId);

                var seat = seatsData?.FirstOrDefault(s => Convert.ToInt32(s["seat_id"]) == seatId);
                var isAvailable = seat != null && seat["status"]?.ToString() == "available";

                return Json(new { available = isAvailable });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при перевірці доступності місця {SeatId}", seatId);
                return Json(new { available = false });
            }
        }

        // Отримання деталей квитка для відображення у модальному вікні
        [HttpGet]
        public async Task<IActionResult> GetTicketDetails(
            int trainId, DateTime travelDate, int seatId, int fromStationId, int toStationId)
        {
            if (travelDate == DateTime.MinValue || travelDate == default)
            {
                _logger.LogError("GetTicketDetails: некоректна дата {TravelDate}", travelDate);
                return Json(new { error = "Некоректна дата поїздки" });
            }

            try
            {
                var info = await _ticketService.GetTicketInfoAsync(
                    trainId, travelDate, seatId, fromStationId, toStationId);
                return Json(info);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка GetTicketDetails для поїзда {TrainId} на дату {TravelDate}",
                    trainId, travelDate);
                return Json(new { error = "Помилка отримання інформації про квиток" });
            }
        }

        // Отримання номера поїзда за його ID
        [HttpGet]
        public async Task<IActionResult> GetTrainNumber(int trainId)
        {
            try
            {
                var train = await _trainService.GetTrainByIdAsync(trainId);
                return Json(new { trainNumber = train?.train_number ?? trainId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні номера поїзда {TrainId}", trainId);
                return Json(new { trainNumber = trainId });
            }
        }

        // Бронювання місця клієнтом
        [HttpPost]
        public async Task<IActionResult> BookSeatConfirmed(
            int seatId, int trainId, DateTime travelDate, int fromStationId, int toStationId)
        {
            if (!IsLoggedIn())
                return Json(new { success = false, message = "Необхідно увійти в систему для бронювання квитка." });

            var clientId = HttpContext.Session.GetInt32("client_id");
            if (clientId == null)
                return Json(new { success = false, message = "Не вдалося визначити ідентифікатор клієнта. Спробуйте увійти знову." });

            try
            {
                var result = await _ticketService.CreateTicketBookingAsync(
                    clientId.Value, seatId, trainId, travelDate, fromStationId, toStationId);

                // Безпечна перевірка замість прямого (bool)result["success"]
                if (result.TryGetValue("success", out var successVal) && successVal is true)
                {
                    return Json(new
                    {
                        success = true,
                        message = result["message"]?.ToString(),
                        ticket_id = result.GetValueOrDefault("ticket_id"),
                        total_price = result.GetValueOrDefault("total_price")
                    });
                }

                return Json(new
                {
                    success = false,
                    message = result.GetValueOrDefault("message")?.ToString() ?? "Помилка при бронюванні"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при бронюванні квитка");
                return Json(new { success = false, message = "Помилка сервера при бронюванні квитка" });
            }
        }

        // ─── ПОМИЛКИ ──────────────────────────────────────────────────────────────

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }
    }
}