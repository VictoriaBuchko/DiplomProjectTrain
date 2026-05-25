using Npgsql;
using train4.Services.Base;

namespace train4.Services.Implementation
{
    public class ScheduleRouteService : BaseDatabaseService, Interfaces.IScheduleRouteService
    {
        public ScheduleRouteService(
            IConfiguration configuration,
            IHttpContextAccessor httpContextAccessor,
            ILogger<ScheduleRouteService> logger)
            : base(configuration, httpContextAccessor, logger) { }

        // ─── СПИСОК РОЗКЛАДІВ ─────────────────────────────────────────────────────

        public async Task<List<Dictionary<string, object>>> GetAllSchedulesAsync()
        {
            var schedules = new List<Dictionary<string, object>>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand("SELECT * FROM get_all_schedules()", conn);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    schedules.Add(new Dictionary<string, object>
                    {
                        ["schedule_id"] = reader.GetInt32(reader.GetOrdinal("schedule_id")),
                        ["train_id"] = reader.GetInt32(reader.GetOrdinal("train_id")),
                        ["date"] = reader.GetDateTime(reader.GetOrdinal("date")),
                        ["weekdays"] = reader.IsDBNull(reader.GetOrdinal("weekdays")) ? string.Empty : reader.GetString(reader.GetOrdinal("weekdays")),
                        ["departure_time"] = reader.GetTimeSpan(reader.GetOrdinal("departure_time")),
                        ["train_number"] = reader.GetInt32(reader.GetOrdinal("train_number")),
                        ["train_is_active"] = reader.GetBoolean(reader.GetOrdinal("train_is_active")),
                        ["tickets_count"] = reader.GetInt32(reader.GetOrdinal("tickets_count")),
                        ["total_revenue"] = reader.GetDecimal(reader.GetOrdinal("total_revenue")),
                        ["is_active"] = reader.GetBoolean(reader.GetOrdinal("is_active"))
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні списку розкладів");
            }

            return schedules;
        }

        public async Task<List<Dictionary<string, object>>> GetSchedulesWithFiltersAsync(
            int? trainId = null, DateTime? fromDate = null,
            DateTime? toDate = null, bool? isActive = null)
        {
            var schedules = new List<Dictionary<string, object>>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(@"
                    SELECT * FROM get_schedules_with_filters(
                        @trainId::INTEGER, @fromDate::DATE,
                        @toDate::DATE, @isActive::BOOLEAN)", conn);

                cmd.Parameters.AddWithValue("trainId",
                    trainId.HasValue ? (object)trainId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("fromDate",
                    fromDate.HasValue ? (object)fromDate.Value.Date : DBNull.Value);
                cmd.Parameters.AddWithValue("toDate",
                    toDate.HasValue ? (object)toDate.Value.Date : DBNull.Value);
                cmd.Parameters.AddWithValue("isActive",
                    isActive.HasValue ? (object)isActive.Value : DBNull.Value);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    schedules.Add(new Dictionary<string, object>
                    {
                        ["schedule_id"] = reader.GetInt32(reader.GetOrdinal("schedule_id")),
                        ["train_id"] = reader.GetInt32(reader.GetOrdinal("train_id")),
                        ["date"] = reader.GetDateTime(reader.GetOrdinal("date")),
                        ["weekdays"] = reader.IsDBNull(reader.GetOrdinal("weekdays")) ? string.Empty : reader.GetString(reader.GetOrdinal("weekdays")),
                        ["departure_time"] = reader.GetTimeSpan(reader.GetOrdinal("departure_time")),
                        ["train_number"] = reader.GetInt32(reader.GetOrdinal("train_number")),
                        ["train_is_active"] = reader.GetBoolean(reader.GetOrdinal("train_is_active")),
                        ["tickets_count"] = reader.GetInt32(reader.GetOrdinal("tickets_count")),
                        // is_active — поле відсутнє у get_schedules_with_filters,
                        // використовуємо train_is_active як fallback
                        ["is_active"] = reader.GetBoolean(reader.GetOrdinal("train_is_active"))
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні розкладів з фільтрами");
            }

            return schedules;
        }

        // ─── CRUD РОЗКЛАДУ ────────────────────────────────────────────────────────

        public async Task<(bool Success, string ErrorMessage)> CreateScheduleAsync(
            int trainId, DateTime date, TimeSpan departureTime, string weekdays)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "CALL create_schedule(@trainId, @date::date, @departureTime::time, @weekdays::text)",
                    conn);

                cmd.Parameters.AddWithValue("trainId", trainId);
                cmd.Parameters.AddWithValue("date", date);
                cmd.Parameters.AddWithValue("departureTime", departureTime);
                cmd.Parameters.AddWithValue("weekdays", weekdays);

                await cmd.ExecuteNonQueryAsync();
                return (true, string.Empty);
            }
            catch (PostgresException pgEx) when (pgEx.SqlState == "P0001")
            {
                // RAISE EXCEPTION з бізнес-логіки (наприклад, розклад вже існує)
                return (false, pgEx.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при створенні розкладу для потяга {TrainId}", trainId);
                return (false, ex.Message);
            }
        }

        public async Task<Dictionary<string, object>?> GetScheduleByIdAsync(int scheduleId)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand("SELECT * FROM get_schedule_by_id(@scheduleId)", conn);
                cmd.Parameters.AddWithValue("scheduleId", scheduleId);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    return new Dictionary<string, object>
                    {
                        ["schedule_id"] = reader.GetInt32(reader.GetOrdinal("schedule_id")),
                        ["train_id"] = reader.GetInt32(reader.GetOrdinal("train_id")),
                        ["date"] = reader.GetDateTime(reader.GetOrdinal("date")),
                        ["weekdays"] = reader.IsDBNull(reader.GetOrdinal("weekdays")) ? string.Empty : reader.GetString(reader.GetOrdinal("weekdays")),
                        ["departure_time"] = reader.GetTimeSpan(reader.GetOrdinal("departure_time")),
                        ["train_number"] = reader.GetInt32(reader.GetOrdinal("train_number"))
                    };
                }

                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні розкладу {ScheduleId}", scheduleId);
                return null;
            }
        }

        public async Task<(bool CanEdit, string Reason)> CanEditScheduleAsync(int scheduleId)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand("SELECT * FROM can_edit_schedule(@scheduleId)", conn);
                cmd.Parameters.AddWithValue("scheduleId", scheduleId);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    return (
                        reader.GetBoolean(reader.GetOrdinal("can_edit")),
                        reader.GetString(reader.GetOrdinal("reason"))
                    );
                }

                return (false, "Помилка виконання функції");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Помилка перевірки можливості редагування розкладу {ScheduleId}", scheduleId);
                return (false, "Помилка перевірки");
            }
        }

        public async Task<(bool Success, string ErrorMessage, string WarningMessage)> UpdateScheduleAsync(
            int scheduleId, int trainId, DateTime date, TimeSpan departureTime, string weekdays)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "CALL update_schedule(@scheduleId, @trainId, @date, @departureTime, @weekdays)",
                    conn);

                cmd.Parameters.AddWithValue("scheduleId", scheduleId);
                cmd.Parameters.AddWithValue("trainId", trainId);
                cmd.Parameters.AddWithValue("date", date.Date);
                cmd.Parameters.Add("departureTime", NpgsqlTypes.NpgsqlDbType.Time).Value = departureTime;
                cmd.Parameters.AddWithValue("weekdays", weekdays);

                await cmd.ExecuteNonQueryAsync();
                return (true, string.Empty, string.Empty);
            }
            catch (PostgresException pgEx)
            {
                _logger.LogWarning(pgEx, "Помилка бізнес-логіки при оновленні розкладу {ScheduleId}", scheduleId);
                return (false, pgEx.MessageText, string.Empty);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Серверна помилка при оновленні розкладу {ScheduleId}", scheduleId);
                return (false, "Серверна помилка", string.Empty);
            }
        }

        public async Task<(bool Success, string Message, bool NewStatus)> ToggleScheduleStatusAsync(int scheduleId)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "CALL toggle_schedule_status(@scheduleId, @newStatus)", conn);
                cmd.Parameters.AddWithValue("scheduleId", scheduleId);
                var newStatusParam = new NpgsqlParameter("newStatus", NpgsqlTypes.NpgsqlDbType.Boolean)
                {
                    Direction = System.Data.ParameterDirection.Output
                };
                cmd.Parameters.Add(newStatusParam);

                await cmd.ExecuteNonQueryAsync();

                var newStatus = (bool)newStatusParam.Value;
                return (true, "Статус розкладу змінено", newStatus);
            }
            catch (PostgresException pgEx)
            {
                _logger.LogWarning(pgEx, "Помилка логіки при зміні статусу розкладу {ScheduleId}", scheduleId);
                return (false, pgEx.MessageText, false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Серверна помилка при зміні статусу розкладу {ScheduleId}", scheduleId);
                return (false, ex.Message, false);
            }
        }

        // ─── ДЕТАЛІ РОЗКЛАДУ ──────────────────────────────────────────────────────

        public async Task<Dictionary<string, object>?> GetScheduleDetailsAsync(int scheduleId)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                const string query = @"
                    SELECT *
                    FROM schedule_details_view
                    WHERE schedule_id = @scheduleId";

                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("scheduleId", scheduleId);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    var schedule = new Dictionary<string, object>
                    {
                        ["schedule_id"] = reader.GetInt32(reader.GetOrdinal("schedule_id")),
                        ["train_id"] = reader.GetInt32(reader.GetOrdinal("train_id")),
                        ["date"] = reader.GetDateTime(reader.GetOrdinal("date")),
                        ["weekdays"] = reader.IsDBNull(reader.GetOrdinal("weekdays")) ? string.Empty : reader.GetString(reader.GetOrdinal("weekdays")),
                        ["departure_time"] = reader.GetTimeSpan(reader.GetOrdinal("departure_time")),
                        ["train_number"] = reader.GetInt32(reader.GetOrdinal("train_number")),
                        ["carriage_count"] = reader.GetInt32(reader.GetOrdinal("carriage_count")),
                        ["train_is_active"] = reader.GetBoolean(reader.GetOrdinal("train_is_active")),
                        ["tickets_count"] = reader.GetInt32(reader.GetOrdinal("tickets_count")),
                        ["total_revenue"] = reader.GetDecimal(reader.GetOrdinal("total_revenue"))
                    };

                    var trainId = (int)schedule["train_id"];
                    var routeInfo = await GetTrainRouteAsync(trainId);
                    schedule["route"] = routeInfo.Route;
                    schedule["has_route"] = routeInfo.HasRoute;

                    return schedule;
                }

                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні деталей розкладу {ScheduleId}", scheduleId);
                return null;
            }
        }

        // ─── ПОТЯГИ ───────────────────────────────────────────────────────────────

        public async Task<List<Dictionary<string, object>>> GetActiveTrainsAsync()
        {
            var trains = new List<Dictionary<string, object>>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "SELECT * FROM active_trains_view ORDER BY train_number", conn);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    trains.Add(new Dictionary<string, object>
                    {
                        ["train_id"] = reader.GetInt32(reader.GetOrdinal("train_id")),
                        ["train_number"] = reader.GetInt32(reader.GetOrdinal("train_number")),
                        ["carriage_count"] = reader.GetInt32(reader.GetOrdinal("carriage_count"))
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні списку активних потягів");
            }

            return trains;
        }

        public async Task<(bool HasRoute, string TrainNumber, List<Dictionary<string, object>> Route)>
            GetTrainRouteAsync(int trainId)
        {
            var route = new List<Dictionary<string, object>>();
            var trainNumber = "Невідомо";

            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using (var trainCmd = new NpgsqlCommand("SELECT get_train_number(@trainId)", conn))
                {
                    trainCmd.Parameters.AddWithValue("trainId", trainId);
                    var result = await trainCmd.ExecuteScalarAsync();
                    trainNumber = result?.ToString() ?? "Невідомо";
                }

                using var cmd = new NpgsqlCommand("SELECT * FROM get_train_route(@trainId)", conn);
                cmd.Parameters.AddWithValue("trainId", trainId);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    route.Add(new Dictionary<string, object>
                    {
                        ["sequence_id"] = reader.GetInt32(reader.GetOrdinal("sequence_id")),
                        ["station_id"] = reader.GetInt32(reader.GetOrdinal("station_id")),
                        ["station_name"] = reader.GetString(reader.GetOrdinal("station_name")),
                        ["travel_duration"] = reader.GetTimeSpan(reader.GetOrdinal("travel_duration")),
                        ["distance_km"] = reader.GetInt32(reader.GetOrdinal("distance_km"))
                    });
                }

                return (route.Count > 0, trainNumber, route);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні маршруту потяга {TrainId}", trainId);
                return (false, trainNumber, route);
            }
        }
    }
}