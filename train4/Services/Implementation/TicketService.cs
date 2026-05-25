using Npgsql;
using System.Data;
using train4.Models;
using train4.Services.Base;

namespace train4.Services.Implementation
{
    public class TicketService : BaseDatabaseService, Interfaces.ITicketService
    {
        public TicketService(
            IConfiguration configuration,
            IHttpContextAccessor httpContextAccessor,
            ILogger<TicketService> logger)
            : base(configuration, httpContextAccessor, logger) { }

        // ─── МІСЦЯ ────────────────────────────────────────────────────────────────

        public async Task<List<Dictionary<string, object>>> GetSeatsWithDetailsAsync(
            int trainId, DateTime travelDate, int fromStationId, int toStationId)
        {
            var seatsData = new List<Dictionary<string, object>>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                // Назва функції get_seats_with_statusss (три 's') відповідає назві в БД
                const string query =
                    "SELECT * FROM get_seats_with_statusss(" +
                    "@train_id, @travel_date::DATE, @from_station_id, @to_station_id)";

                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("train_id", trainId);
                cmd.Parameters.AddWithValue("travel_date", travelDate.Date);
                cmd.Parameters.AddWithValue("from_station_id", fromStationId);
                cmd.Parameters.AddWithValue("to_station_id", toStationId);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    seatsData.Add(new Dictionary<string, object>
                    {
                        ["seat_id"] = reader.GetInt32(reader.GetOrdinal("seat_id")),
                        ["seat_number"] = reader.GetInt32(reader.GetOrdinal("seat_number")),
                        ["train_carriage_types_id"] = reader.GetInt32(reader.GetOrdinal("train_carriage_types_id")),
                        ["carriage_number"] = reader.GetInt32(reader.GetOrdinal("carriage_number")),
                        ["carriage_type"] = reader.GetString(reader.GetOrdinal("carriage_type")),
                        ["status"] = reader.GetString(reader.GetOrdinal("status"))
                    });
                }
            }
            catch (PostgresException pgEx)
            {
                _logger.LogError(pgEx, "PostgreSQL помилка при отриманні місць: {Message}", pgEx.MessageText);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні місць для поїзда {TrainId}", trainId);
            }

            return seatsData;
        }

        // ─── ІНФОРМАЦІЯ ПРО КВИТОК ────────────────────────────────────────────────

        public async Task<Dictionary<string, object>> GetTicketInfoAsync(
            int trainId, DateTime date, int seatId, int fromStationId, int toStationId)
        {
            var result = new Dictionary<string, object>();

            if (date == DateTime.MinValue || date == default)
            {
                _logger.LogError("GetTicketInfoAsync: некоректна дата {Date}", date);
                result["error"] = "Некоректна дата поїздки";
                return result;
            }

            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                const string query =
                    "SELECT * FROM get_ticket_info(" +
                    "@train_id, @date::date, @seat_id, @from_station_id, @to_station_id)";

                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("train_id", trainId);
                cmd.Parameters.AddWithValue("date", date.Date);
                cmd.Parameters.AddWithValue("seat_id", seatId);
                cmd.Parameters.AddWithValue("from_station_id", fromStationId);
                cmd.Parameters.AddWithValue("to_station_id", toStationId);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    result["from_station_name"] = reader.GetString(0);
                    result["to_station_name"] = reader.GetString(1);
                    result["departure_time"] = reader.GetTimeSpan(2).ToString(@"hh\:mm");
                    result["arrival_time"] = reader.GetTimeSpan(3).ToString(@"hh\:mm");
                    result["carriage_number"] = reader.GetInt32(4);
                    result["seat_number"] = reader.GetInt32(5);
                    result["total_price"] = reader.GetDecimal(6).ToString("F2");
                }
                else
                {
                    _logger.LogWarning(
                        "get_ticket_info повернула порожній результат для поїзда {TrainId} на дату {Date}",
                        trainId, date);
                    result["error"] = "Інформацію про квиток не знайдено";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка get_ticket_info для поїзда {TrainId} на дату {Date}", trainId, date);
                result["error"] = "Помилка отримання інформації про квиток";
            }

            return result;
        }

        // ─── БРОНЮВАННЯ ───────────────────────────────────────────────────────────

        //public async Task<Dictionary<string, object>> CreateTicketBookingAsync(
        //    int clientId, int seatId, int trainId,
        //    DateTime travelDate, int fromStationId, int toStationId)
        //{
        //    var result = new Dictionary<string, object>();

        //    try
        //    {
        //        using var conn = new NpgsqlConnection(GetCurrentConnectionString());
        //        await conn.OpenAsync();

        //        const string query =
        //            "SELECT * FROM book_ticket_if_availables(" +
        //            "@client_id, @train_id, @seat_id, @travel_date::date, @from_station_id, @to_station_id)";

        //        using var cmd = new NpgsqlCommand(query, conn);
        //        cmd.Parameters.AddWithValue("client_id", clientId);
        //        cmd.Parameters.AddWithValue("train_id", trainId);
        //        cmd.Parameters.AddWithValue("seat_id", seatId);
        //        cmd.Parameters.AddWithValue("travel_date", travelDate.Date);
        //        cmd.Parameters.AddWithValue("from_station_id", fromStationId);
        //        cmd.Parameters.AddWithValue("to_station_id", toStationId);

        //        using var reader = await cmd.ExecuteReaderAsync();
        //        if (await reader.ReadAsync())
        //        {
        //            result["success"] = reader.GetBoolean(reader.GetOrdinal("success"));
        //            result["message"] = reader.GetString(reader.GetOrdinal("message"));
        //            result["ticket_id"] = reader.IsDBNull(reader.GetOrdinal("ticket_id"))
        //                ? null : reader.GetInt32(reader.GetOrdinal("ticket_id"));
        //            result["total_price"] = reader.IsDBNull(reader.GetOrdinal("total_price"))
        //                ? null : reader.GetDecimal(reader.GetOrdinal("total_price"));
        //        }
        //        else
        //        {
        //            _logger.LogWarning("book_ticket_if_availables не повернула результат");
        //            result["success"] = false;
        //            result["message"] = "Функція не повернула результат";
        //            result["ticket_id"] = null;
        //            result["total_price"] = null;
        //        }
        //    }
        //    catch (PostgresException pgEx)
        //    {
        //        _logger.LogError(pgEx, "PostgreSQL помилка при бронюванні: {SqlState} — {Message}",
        //            pgEx.SqlState, pgEx.MessageText);
        //        result["success"] = false;
        //        result["message"] = $"Помилка бази даних: {pgEx.MessageText}";
        //        result["ticket_id"] = null;
        //        result["total_price"] = null;
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, "Помилка при бронюванні квитка");
        //        result["success"] = false;
        //        result["message"] = "Помилка сервера при бронюванні квитка";
        //        result["ticket_id"] = null;
        //        result["total_price"] = null;
        //    }

        //    return result;
        //}


        public async Task<Dictionary<string, object>> CreateTicketBookingAsync(
      int clientId, int seatId, int trainId,
      DateTime travelDate, int fromStationId, int toStationId)
        {
            var result = new Dictionary<string, object>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                const string query =
                    "SELECT * FROM book_ticket_if_availables(" +
                    "@client_id, @train_id, @seat_id, @travel_date::date, @from_station_id, @to_station_id)";

                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("client_id", clientId);
                cmd.Parameters.AddWithValue("train_id", trainId);
                cmd.Parameters.AddWithValue("seat_id", seatId);
                cmd.Parameters.AddWithValue("travel_date", travelDate.Date);
                cmd.Parameters.AddWithValue("from_station_id", fromStationId);
                cmd.Parameters.AddWithValue("to_station_id", toStationId);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    result["success"] = reader.GetBoolean(reader.GetOrdinal("success"));
                    result["message"] = reader.GetString(reader.GetOrdinal("message"));
                    result["ticket_id"] = reader.IsDBNull(reader.GetOrdinal("ticket_id"))
                        ? null : reader.GetInt32(reader.GetOrdinal("ticket_id"));
                    result["total_price"] = reader.IsDBNull(reader.GetOrdinal("total_price"))
                        ? null : reader.GetDecimal(reader.GetOrdinal("total_price"));
                }
                else
                {
                    result["success"] = false;
                    result["message"] = "Функція не повернула результат";
                    result["ticket_id"] = null;
                    result["total_price"] = null;
                }
            }
            catch (PostgresException pgEx)
            {
                _logger.LogError(pgEx, "PostgresException: SqlState={S} Message={M}",
                    pgEx.SqlState, pgEx.MessageText);
                result["success"] = false;
                result["message"] = $"Помилка бази даних: {pgEx.MessageText}";
                result["ticket_id"] = null;
                result["total_price"] = null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при бронюванні квитка");
                result["success"] = false;
                result["message"] = "Помилка сервера при бронюванні квитка";
                result["ticket_id"] = null;
                result["total_price"] = null;
            }
            return result;
        }

        public async Task<bool> BookSeatAsync(int seatId, int clientId, DateTime travelDate)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "SELECT booked_seat_if_available(@seatId, @clientId, @travelDate)", conn);
                cmd.Parameters.AddWithValue("seatId", seatId);
                cmd.Parameters.AddWithValue("clientId", clientId);
                cmd.Parameters.AddWithValue("travelDate", travelDate.Date);

                var result = await cmd.ExecuteScalarAsync();
                return result is bool success && success;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при бронюванні місця {SeatId} для клієнта {ClientId}",
                    seatId, clientId);
                return false;
            }
        }

        // ─── СКАСУВАННЯ ───────────────────────────────────────────────────────────

        public async Task<Dictionary<string, object>> CancelTicketAsync(int ticketId)
        {
            var result = new Dictionary<string, object>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                // cancel_ticket — збережена процедура PostgreSQL, вона сама є атомарною
                // Явна транзакція на стороні C# для одного виклику CALL надлишкова
                using var cmd = new NpgsqlCommand("CALL cancel_ticket(@ticketId)", conn);
                cmd.Parameters.AddWithValue("ticketId", ticketId);
                await cmd.ExecuteNonQueryAsync();

                result["success"] = true;
                result["message"] = $"Квиток #{ticketId} успішно скасовано";
                _logger.LogInformation("Квиток {TicketId} успішно скасовано", ticketId);
            }
            catch (PostgresException pgEx)
            {
                // PostgreSQL повертає RAISE EXCEPTION з конкретним текстом — показуємо його
                result["success"] = false;
                result["message"] = pgEx.MessageText;
                _logger.LogWarning(pgEx, "Логічна помилка при скасуванні квитка {TicketId}", ticketId);
            }
            catch (Exception ex)
            {
                result["success"] = false;
                result["message"] = "Помилка сервера при скасуванні квитка";
                _logger.LogError(ex, "Помилка при скасуванні квитка {TicketId}", ticketId);
            }

            return result;
        }

        // ─── ПОШУК КВИТКІВ ────────────────────────────────────────────────────────

        public async Task<List<Dictionary<string, object>>> SearchTicketsByClientAsync(string clientQuery)
        {
            var tickets = new List<Dictionary<string, object>>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "SELECT * FROM search_tickets_by_client(@query)", conn);
                cmd.Parameters.AddWithValue("query", clientQuery);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    tickets.Add(new Dictionary<string, object>
                    {
                        ["ticket_id"] = reader.GetInt32(reader.GetOrdinal("ticket_id")),
                        ["booking_date"] = reader.GetDateTime(reader.GetOrdinal("booking_date")),
                        ["total_price"] = reader.GetDecimal(reader.GetOrdinal("total_price")),
                        ["client_id"] = reader.GetInt32(reader.GetOrdinal("client_id")),
                        ["client_full_name"] = reader.GetString(reader.GetOrdinal("client_full_name")),
                        ["client_login"] = reader.GetString(reader.GetOrdinal("client_login")),
                        ["train_number"] = reader.GetInt32(reader.GetOrdinal("train_number")),
                        ["travel_date"] = reader.GetDateTime(reader.GetOrdinal("travel_date")),
                        ["departure_time"] = reader.GetTimeSpan(reader.GetOrdinal("departure_time")),
                        ["from_station"] = reader.GetString(reader.GetOrdinal("from_station")),
                        ["to_station"] = reader.GetString(reader.GetOrdinal("to_station")),
                        ["seat_number"] = reader.GetInt32(reader.GetOrdinal("seat_number")),
                        ["carriage_number"] = reader.GetInt32(reader.GetOrdinal("carriage_number")),
                        ["carriage_type"] = reader.GetString(reader.GetOrdinal("carriage_type")),
                        ["status"] = reader.GetString(reader.GetOrdinal("status"))
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при пошуку квитків за запитом {Query}", clientQuery);
            }

            return tickets;
        }

        // ─── КВИТКИ КЛІЄНТА ───────────────────────────────────────────────────────

        // Дублюючу логіку GetActiveTicketsAsync та GetHistoricalTicketsAsync
        // винесено в спільний приватний метод — зміна лише імені функції БД
        public Task<List<Ticket>> GetActiveTicketsAsync(int clientId) =>
            GetTicketsByFunctionAsync(clientId, "v_client_active_tickets_by_id");

        public Task<List<Ticket>> GetHistoricalTicketsAsync(int clientId) =>
            GetTicketsByFunctionAsync(clientId, "v_client_historical_tickets_by_id");

        private async Task<List<Ticket>> GetTicketsByFunctionAsync(int clientId, string functionName)
        {
            var tickets = new List<Ticket>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    $"SELECT * FROM {functionName}(@p_client_id)", conn);
                cmd.Parameters.AddWithValue("p_client_id", clientId);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var ticket = new Ticket
                    {
                        ticket_id = reader.GetInt32(reader.GetOrdinal("ticket_id")),
                        seat_id = reader.GetInt32(reader.GetOrdinal("seat_id")),
                        client_id = reader.GetInt32(reader.GetOrdinal("client_id")),
                        schedule_id = reader.GetInt32(reader.GetOrdinal("schedule_id")),
                        booking_date = reader.GetDateTime(reader.GetOrdinal("booking_date")),
                        total_price = reader.GetDecimal(reader.GetOrdinal("total_price")),
                        from_sequence_id = reader.GetInt32(reader.GetOrdinal("from_sequence_id")),
                        to_sequence_id = reader.GetInt32(reader.GetOrdinal("to_sequence_id")),

                        Seat = new Seat
                        {
                            seat_id = reader.GetInt32(reader.GetOrdinal("seat_id")),
                            seat_number = reader.GetInt32(reader.GetOrdinal("seat_number")),
                            train_carriage_types_id = reader.GetInt32(reader.GetOrdinal("train_carriage_types_id")),
                            TrainCarriageTypes = new TrainCarriageTypes
                            {
                                train_carriage_types_id = reader.GetInt32(reader.GetOrdinal("train_carriage_types_id")),
                                carriage_number = reader.GetInt32(reader.GetOrdinal("carriage_number")),
                                train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                                CarriageTypes = new CarriageTypes
                                {
                                    carriage_type = reader.GetString(reader.GetOrdinal("carriage_type"))
                                }
                            }
                        },

                        Schedule = new Schedule
                        {
                            schedule_id = reader.GetInt32(reader.GetOrdinal("schedule_id")),
                            train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                            date = reader.GetDateTime(reader.GetOrdinal("date")),
                            departure_time = reader.GetFieldValue<TimeSpan>("departure_time"),
                            Train = new Train
                            {
                                train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                                train_number = reader.GetInt32(reader.GetOrdinal("train_number")),
                                StationSequences = new List<StationSequence>()
                            }
                        },

                        FromStation = new Stations
                        {
                            station_id = reader.GetInt32(reader.GetOrdinal("from_sequence_id")),
                            station_name = reader.GetString(reader.GetOrdinal("from_station_name"))
                        },

                        ToStation = new Stations
                        {
                            station_id = reader.GetInt32(reader.GetOrdinal("to_sequence_id")),
                            station_name = reader.GetString(reader.GetOrdinal("to_station_name"))
                        },

                        Transactions = reader.GetBoolean(reader.GetOrdinal("is_paid"))
                            ? new List<Transactions> { new Transactions() }
                            : new List<Transactions>()
                    };

                    // Реальні часи відправлення та прибуття з функції БД
                    var actualDeparture = reader.GetFieldValue<TimeSpan>("actual_departure_time");
                    var actualArrival = reader.GetFieldValue<TimeSpan>("actual_arrival_time");

                    ticket.Schedule.Train.StationSequences.Add(new StationSequence
                    {
                        station_id = ticket.from_sequence_id,
                        train_id = ticket.Schedule.train_id,
                        travel_duration = actualDeparture,
                        Stations = ticket.FromStation
                    });

                    ticket.Schedule.Train.StationSequences.Add(new StationSequence
                    {
                        station_id = ticket.to_sequence_id,
                        train_id = ticket.Schedule.train_id,
                        travel_duration = actualArrival,
                        Stations = ticket.ToStation
                    });

                    tickets.Add(ticket);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні квитків ({Function}) для клієнта {ClientId}",
                    functionName, clientId);
                throw;
            }

            return tickets;
        }
    }
}