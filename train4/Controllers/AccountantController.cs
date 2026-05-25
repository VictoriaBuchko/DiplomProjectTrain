using Microsoft.AspNetCore.Mvc;
using train4.Services.Interfaces;

namespace train4.Controllers
{
    public class AccountantController : BaseController
    {
        private readonly IAccountingService _accountingService;
        private readonly ILogger<AccountantController> _logger;

        public AccountantController(
            IAccountingService accountingService,
            ILogger<AccountantController> logger)
        {
            _accountingService = accountingService;
            _logger = logger;
        }

        // ─── ДОПОМІЖНИЙ МЕТОД ─────────────────────────────────────────────────────

        // Уніфікована відмова доступу для бухгалтера — єдине місце для повідомлення
        private IActionResult DenyAccountant() =>
            RedirectToHomeWithError("У вас немає прав доступу до панелі бухгалтера.");

        // ─── ГОЛОВНА СТОРІНКА ─────────────────────────────────────────────────────

        [HttpGet]
        public IActionResult Index()
        {
            if (!IsAccountant()) return DenyAccountant();
            return View();
        }

        // ─── ПІДТВЕРДЖЕННЯ ОПЛАТ ──────────────────────────────────────────────────

        [HttpGet]
        public IActionResult PaymentConfirmation()
        {
            if (!IsAccountant()) return DenyAccountant();
            return View();
        }

        // API: список неоплачених квитків (AJAX)
        [HttpGet]
        public async Task<IActionResult> GetUnpaidTickets(
            int page = 1, int pageSize = 20, string searchQuery = "")
        {
            if (!IsAccountant())
                return Json(new { error = "Unauthorized" });

            try
            {
                var tickets = await _accountingService.GetUnpaidTicketsAsync(page, pageSize, searchQuery);
                var totalCount = await _accountingService.GetUnpaidTicketsCountAsync(searchQuery);

                return Json(new
                {
                    tickets,
                    totalCount,
                    currentPage = page,
                    totalPages = (int)Math.Ceiling((double)totalCount / pageSize)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні неоплачених квитків");
                return Json(new { error = "Помилка при отриманні даних" });
            }
        }

        // API: підтвердження оплати квитка (AJAX)
        [HttpPost]
        public async Task<IActionResult> ConfirmPayment(int ticketId, decimal paidAmount)
        {
            if (!IsAccountant())
                return Json(new { success = false, message = "У вас немає прав доступу." });

            try
            {
                var result = await _accountingService.ConfirmTicketPaymentAsync(ticketId, paidAmount, "cash");
                return Json(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при підтвердженні оплати квитка {TicketId}", ticketId);
                return Json(new { success = false, message = "Помилка при підтвердженні оплати" });
            }
        }

        // ─── ФІНАНСОВІ ЗВІТИ ──────────────────────────────────────────────────────

        [HttpGet]
        public IActionResult FinancialReports()
        {
            if (!IsAccountant()) return DenyAccountant();
            return View();
        }

        // API: загальний фінансовий звіт (AJAX)
        [HttpGet]
        public async Task<IActionResult> GetFinancialReport(
            DateTime? startDate, DateTime? endDate, string reportType = "summary")
        {
            if (!IsAccountant())
                return Json(new { error = "Unauthorized" });

            try
            {
                // Значення за замовчуванням — поточний місяць
                startDate ??= new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
                endDate ??= DateTime.Now.Date;

                var report = await _accountingService.GetFinancialReportAsync(
                    startDate.Value, endDate.Value, reportType);

                return Json(report);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при генерації фінансового звіту");
                return Json(new { error = "Помилка при генерації звіту" });
            }
        }

        // API: статистика по днях (AJAX)
        [HttpGet]
        public async Task<IActionResult> GetDailyStatistics(DateTime startDate, DateTime endDate)
        {
            if (!IsAccountant())
                return Json(new { error = "Unauthorized" });

            try
            {
                var statistics = await _accountingService.GetDailyStatisticsAsync(startDate, endDate);
                return Json(statistics);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні денної статистики");
                return Json(new { error = "Помилка при отриманні статистики" });
            }
        }

        // Експорт звіту у форматі CSV
        [HttpGet]
        public async Task<IActionResult> ExportReport(
            DateTime startDate, DateTime endDate, string format = "csv")
        {
            // Єдиний стиль відмови доступу — через DenyAccountant()
            if (!IsAccountant()) return DenyAccountant();

            try
            {
                var reportData = await _accountingService.GetDetailedFinancialReportAsync(startDate, endDate);

                if (format.ToLower() != "csv")
                    return BadRequest("Непідтримуваний формат");

                var csv = GenerateCsvReport(reportData);
                var fileName = $"financial_report_{startDate:yyyy-MM-dd}_{endDate:yyyy-MM-dd}.csv";

                return File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при експорті звіту");
                TempData["ErrorMessage"] = "Помилка при експорті звіту";
                return RedirectToAction("FinancialReports");
            }
        }

        // ─── ПРИВАТНІ ДОПОМІЖНІ МЕТОДИ ────────────────────────────────────────────

        private string GenerateCsvReport(List<Dictionary<string, object>> reportData)
        {
            var csv = new System.Text.StringBuilder();
            csv.AppendLine("Дата,Номер квитка,Клієнт,Поїзд,Маршрут,Сума,Статус,Дата оплати");

            foreach (var row in reportData)
            {
                // Безпечне читання значень — захист від NullReferenceException
                row.TryGetValue("travel_date", out var travelDate);
                row.TryGetValue("ticket_id", out var ticketId);
                row.TryGetValue("client_name", out var clientName);
                row.TryGetValue("train_number", out var trainNumber);
                row.TryGetValue("route", out var route);
                row.TryGetValue("total_price", out var totalPrice);
                row.TryGetValue("status", out var status);
                row.TryGetValue("payment_date", out var paymentDate);

                // Екрануємо поля що можуть містити коми (назви клієнтів, маршрути)
                csv.AppendLine(
                    $"{travelDate ?? ""}," +
                    $"{ticketId ?? ""}," +
                    $"\"{clientName ?? ""}\"," +
                    $"{trainNumber ?? ""}," +
                    $"\"{route ?? ""}\"," +
                    $"{totalPrice ?? ""}," +
                    $"{status ?? ""}," +
                    $"{paymentDate ?? ""}");
            }

            return csv.ToString();
        }
    }
}