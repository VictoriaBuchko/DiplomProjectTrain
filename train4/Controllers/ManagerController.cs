using Microsoft.AspNetCore.Mvc;
using train4.Models;
using train4.Services.Interfaces;

namespace train4.Controllers
{
    public class ManagerController : BaseController
    {
        private readonly IAuthenticationService _authenticationService;
        private readonly IStationService _stationService;
        private readonly IScheduleService _scheduleService;
        private readonly ITicketService _ticketService;
        private readonly ITrainService _trainService;
        private readonly ILogger<ManagerController> _logger;

        public ManagerController(
            IAuthenticationService authenticationService,
            IStationService stationService,
            IScheduleService scheduleService,
            ITicketService ticketService,
            ITrainService trainService,
            ILogger<ManagerController> logger)
        {
            _authenticationService = authenticationService;
            _stationService = stationService;
            _scheduleService = scheduleService;
            _ticketService = ticketService;
            _trainService = trainService;
            _logger = logger;
        }

        // ─── ДОПОМІЖНИЙ МЕТОД ─────────────────────────────────────────────────────

        // Уніфікована відмова доступу для менеджера — єдине місце для повідомлення
        private IActionResult DenyManager() =>
            RedirectToHomeWithError("У вас немає прав доступу до панелі менеджера.");

        // ─── ГОЛОВНА СТОРІНКА ─────────────────────────────────────────────────────

        [HttpGet]
        public IActionResult Index()
        {
            if (!IsManager()) return DenyManager();
            return View();
        }

        // ─── КЛІЄНТИ ──────────────────────────────────────────────────────────────

        [HttpGet]
        public IActionResult CreateClient()
        {
            if (!IsManager()) return DenyManager();
            return View(new Client());
        }

        [HttpPost]
        public async Task<IActionResult> CreateClient(Client client, string password, string confirmPassword)
        {
            if (!IsManager()) return DenyManager();

            // Видаляємо помилки валідації для необов'язкових полів
            ModelState.Remove("payment_info");
            ModelState.Remove("email");
            ModelState.Remove("phone_number");

            if (string.IsNullOrWhiteSpace(password))
                ModelState.AddModelError("", "Пароль обов'язковий");

            if (password != confirmPassword)
                ModelState.AddModelError("", "Паролі не співпадають");

            if (!ModelState.IsValid)
                return View(client);

            try
            {
                var result = await _authenticationService.CreateClientAsync(client, password);

                if (result.Success)
                {
                    TempData["SuccessMessage"] = $"Клієнт {client.client_name} {client.client_surname} успішно створений.";
                    return RedirectToAction("Index");
                }

                ModelState.AddModelError("", result.ErrorMessage);
                return View(client);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при створенні клієнта");
                ModelState.AddModelError("", "Сталася неочікувана помилка при створенні клієнта");
                return View(client);
            }
        }


        // API: пошук клієнтів (AJAX)
        [HttpGet]
        public async Task<IActionResult> SearchClients(string query)
        {
            if (!IsManager())
                return Json(new { error = "Unauthorized" });

            try
            {
                var clients = await _authenticationService.SearchClientsAsync(query);
                var result = clients.Select(c => new
                {
                    id = c.client_id,
                    name = $"{c.client_name} {c.client_surname} {c.client_patronymic}",
                    login = c.login,
                    email = c.email,
                    phone = c.phone_number
                });
                return Json(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при пошуку клієнтів");
                return Json(new { error = "Помилка пошуку" });
            }
        }

        // ─── БРОНЮВАННЯ ───────────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> BookTicket()
        {
            if (!IsManager()) return DenyManager();

            ViewBag.Stations = await _stationService.GetAllStationsAsync();
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> BookTicket(string fromStation, string toStation, DateTime date)
        {
            if (!IsManager()) return DenyManager();

            if (fromStation == toStation)
                ModelState.AddModelError("", "Станції не можуть бути однаковими.");

            if (date < DateTime.Today)
                ModelState.AddModelError("", "Дата поїздки не може бути раніше сьогодні.");

            if (!ModelState.IsValid)
            {
                ViewBag.Stations = await _stationService.GetAllStationsAsync();
                return View();
            }

            return RedirectToAction("SelectSeatsForClient",
                new { fromStation, toStation, date = date.ToString("yyyy-MM-dd") });
        }

        [HttpGet]
        public async Task<IActionResult> SelectSeatsForClient(
            string fromStation, string toStation, DateTime date)
        {
            if (!IsManager()) return DenyManager();

            try
            {
                var results = await _scheduleService.SearchSchedulesAsync(fromStation, toStation, date);

                var fromStationId = await _stationService.GetStationIdByNameAsync(fromStation);
                var toStationId = await _stationService.GetStationIdByNameAsync(toStation);

                ViewBag.From = fromStation;
                ViewBag.To = toStation;
                ViewBag.Date = date.ToString("yyyy-MM-dd");
                ViewBag.FromStationId = fromStationId;
                ViewBag.ToStationId = toStationId;

                return View(results);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при пошуку розкладу для менеджера");
                TempData["ErrorMessage"] = "Виникла помилка при пошуку розкладу. Спробуйте ще раз.";
                return RedirectToAction("BookTicket");
            }
        }

        [HttpGet]
        public async Task<IActionResult> SeatsForClient(
            int trainId, DateTime travelDate, int fromStationId, int toStationId)
        {
            if (!IsManager()) return DenyManager();

            // ViewBag заповнюємо до перевірки seatsData —
            // щоб View не падав на зверненні до ViewBag.TrainId тощо
            ViewBag.TrainId = trainId;
            ViewBag.TravelDate = travelDate.ToString("dd.MM.yyyy");
            ViewBag.FromStationId = fromStationId;
            ViewBag.ToStationId = toStationId;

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

        // API: бронювання місця для клієнта (AJAX)
        [HttpPost]
        public async Task<IActionResult> BookSeatForClient(
            int clientId, int seatId, int trainId,
            DateTime travelDate, int fromStationId, int toStationId)
        {
            if (!IsManager())
                return Json(new { success = false, message = "У вас немає прав доступу." });

            try
            {
                var result = await _ticketService.CreateTicketBookingAsync(
                    clientId, seatId, trainId, travelDate, fromStationId, toStationId);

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
                _logger.LogError(ex, "Помилка при бронюванні квитка для клієнта");
                return Json(new { success = false, message = "Помилка сервера при бронюванні квитка" });
            }
        }

        // ─── УПРАВЛІННЯ КВИТКАМИ ──────────────────────────────────────────────────

        [HttpGet]
        public IActionResult ManageTickets()
        {
            if (!IsManager()) return DenyManager();
            return View();
        }

        // API: пошук квитків за клієнтом (AJAX)
        [HttpGet]
        public async Task<IActionResult> SearchTicketsByClient(string clientQuery)
        {
            if (!IsManager())
                return Json(new { error = "Unauthorized" });

            try
            {
                var tickets = await _ticketService.SearchTicketsByClientAsync(clientQuery);
                return Json(tickets);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при пошуку квитків");
                return Json(new { error = "Помилка пошуку квитків" });
            }
        }

        // API: скасування квитка (AJAX)
        [HttpPost]
        public async Task<IActionResult> CancelTicket(int ticketId)
        {
            if (!IsManager())
                return Json(new { success = false, message = "У вас немає прав доступу." });

            try
            {
                var result = await _ticketService.CancelTicketAsync(ticketId);
                return Json(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при скасуванні квитка {TicketId}", ticketId);
                return Json(new { success = false, message = "Помилка при скасуванні квитка" });
            }
        }


        [HttpGet]
        public async Task<IActionResult> SearchTicketById(int ticketId)
        {
            if (!IsManager())
                return Json(new { error = "Unauthorized" });

            try
            {
                var tickets = await _ticketService.SearchTicketsByClientAsync(ticketId.ToString());
                var filtered = tickets.Where(t =>
                    t.ContainsKey("ticket_id") &&
                    t["ticket_id"].ToString() == ticketId.ToString()
                ).ToList();
                return Json(filtered);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при пошуку квитка {TicketId}", ticketId);
                return Json(new { error = "Помилка пошуку" });
            }
        }
    }
}