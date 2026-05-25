using Npgsql;
using train4.Models;
using train4.Services.Base;

namespace train4.Services.Implementation
{
    public class ScheduleService : BaseDatabaseService, Interfaces.IScheduleService
    {
        public ScheduleService(
            IConfiguration configuration,
            IHttpContextAccessor httpContextAccessor,
            ILogger<ScheduleService> logger)
            : base(configuration, httpContextAccessor, logger) { }

        // ─── ПОШУК РОЗКЛАДУ ───────────────────────────────────────────────────────

        public async Task<List<Schedule>> SearchSchedulesAsync(
            string fromStation, string toStation, DateTime date)
        {
            var schedules = new List<Schedule>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                const string query =
                    "SELECT * FROM get_trains_between_stations(" +
                    "@departure_station, @arrival_station, @travel_date::date)";

                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("departure_station", fromStation);
                cmd.Parameters.AddWithValue("arrival_station", toStation);
                cmd.Parameters.AddWithValue("travel_date", date.Date);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    schedules.Add(new Schedule
                    {
                        train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                        date = date,
                        weekdays = reader.IsDBNull(reader.GetOrdinal("weekdays")) ? null : reader.GetString(reader.GetOrdinal("weekdays")),
                        departure_time = reader.GetTimeSpan(reader.GetOrdinal("adjusted_departure_time")),
                        Train = new Train
                        {
                            train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                            train_number = reader.GetInt32(reader.GetOrdinal("train_number"))
                        }
                    });
                }
            }
            catch (PostgresException pgEx)
            {
                _logger.LogError(pgEx, "PostgreSQL помилка при виконанні get_trains_between_stations: {Message}",
                    pgEx.MessageText);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при пошуку розкладу між {From} та {To}", fromStation, toStation);
            }

            return schedules;
        }

        /// <summary>
        /// Альтернативний метод пошуку розкладу, що повертає Dictionary.
        /// Використовується там де потрібні додаткові поля (ціна, тривалість тощо)
        /// без прив'язки до моделі Schedule.
        /// </summary>
        public async Task<List<Dictionary<string, object>>> SearchSchedulesDictionaryAsync(
            string fromStation, string toStation, DateTime date)
        {
            var schedules = new List<Dictionary<string, object>>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                const string query =
                    "SELECT * FROM get_trains_between_stations(" +
                    "@departure_station, @arrival_station, @travel_date)";

                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("departure_station", fromStation);
                cmd.Parameters.AddWithValue("arrival_station", toStation);
                cmd.Parameters.AddWithValue("travel_date", date.Date);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var row = new Dictionary<string, object>();
                    for (int i = 0; i < reader.FieldCount; i++)
                        row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    schedules.Add(row);
                }
            }
            catch (PostgresException pgEx)
            {
                _logger.LogError(pgEx, "PostgreSQL помилка: {Message}", pgEx.MessageText);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при пошуку розкладу (Dictionary) між {From} та {To}",
                    fromStation, toStation);
            }

            return schedules;
        }

        // ─── МАРШРУТИ ─────────────────────────────────────────────────────────────

        public async Task<(bool Success, string ErrorMessage)> CreateRouteAsync(
            int trainId, List<int> stationIds)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "CALL create_route_full(@train_id, VARIADIC @station_ids)", conn);
                cmd.Parameters.AddWithValue("train_id", trainId);
                cmd.Parameters.AddWithValue("station_ids", stationIds.ToArray());

                await cmd.ExecuteNonQueryAsync();
                return (true, string.Empty);
            }
            catch (PostgresException pgEx)
            {
                _logger.LogError(pgEx, "PostgreSQL помилка при створенні маршруту для потяга {TrainId}", trainId);
                return (false, pgEx.MessageText);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при створенні маршруту для потяга {TrainId}", trainId);
                return (false, ex.Message);
            }
        }

        public async Task<(string TrainNumber, List<StationSequence> Route)> GetRouteByTrainIdAsync(int trainId)
        {
            var route = new List<StationSequence>();
            var trainNumber = "Невідомо";

            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                const string sql = @"
                    SELECT sequence_id, train_id, station_id, travel_duration,
                           distance_km, station_name, train_number
                    FROM train_routes_view
                    WHERE train_id = @trainId
                    ORDER BY sequence_id";

                using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("trainId", trainId);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    if (trainNumber == "Невідомо")
                        trainNumber = reader.GetInt32(reader.GetOrdinal("train_number")).ToString();

                    route.Add(new StationSequence
                    {
                        sequence_id = reader.GetInt32(reader.GetOrdinal("sequence_id")),
                        train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                        station_id = reader.GetInt32(reader.GetOrdinal("station_id")),
                        travel_duration = reader.GetTimeSpan(reader.GetOrdinal("travel_duration")),
                        distance_km = reader.GetInt32(reader.GetOrdinal("distance_km")),
                        Stations = new Stations
                        {
                            station_id = reader.GetInt32(reader.GetOrdinal("station_id")),
                            station_name = reader.GetString(reader.GetOrdinal("station_name"))
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні маршруту для потяга {TrainId}", trainId);
            }

            return (trainNumber, route);
        }

        public async Task<(List<StationSequence>, bool)> GetRouteWithEditPermissionAsync(int trainId)
        {
            var route = new List<StationSequence>();
            var allowFullEdit = true;

            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "SELECT * FROM get_route_with_edit_permissions(@trainId)", conn);
                cmd.Parameters.AddWithValue("trainId", trainId);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    if (!reader.GetBoolean(reader.GetOrdinal("allow_full_edit")))
                        allowFullEdit = false;

                    route.Add(new StationSequence
                    {
                        sequence_id = reader.GetInt32(reader.GetOrdinal("sequence_id")),
                        train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                        station_id = reader.GetInt32(reader.GetOrdinal("station_id")),
                        travel_duration = reader.GetTimeSpan(reader.GetOrdinal("travel_duration")),
                        distance_km = reader.GetInt32(reader.GetOrdinal("distance_km")),
                        Stations = new Stations
                        {
                            station_id = reader.GetInt32(reader.GetOrdinal("station_id")),
                            station_name = reader.GetString(reader.GetOrdinal("station_name"))
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні маршруту з дозволами для потяга {TrainId}", trainId);
            }

            return (route, allowFullEdit);
        }

        // ─── РОЗКЛАД ID ───────────────────────────────────────────────────────────

        public async Task<int> GetScheduleIdAsync(int trainId, DateTime travelDate)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "SELECT get_schedule_id(@trainId, @travelDate)", conn);
                cmd.Parameters.AddWithValue("trainId", trainId);
                cmd.Parameters.AddWithValue("travelDate", travelDate.Date);

                var result = await cmd.ExecuteScalarAsync();
                return result != null && result != DBNull.Value ? Convert.ToInt32(result) : 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні schedule_id для потяга {TrainId} на дату {Date}",
                    trainId, travelDate);
                return 0;
            }
        }

        // ─── ОНОВЛЕННЯ МАРШРУТУ ТА ЦІН ───────────────────────────────────────────

        public async Task<bool> UpdateRouteDurationsAndPricesAsync(
            int trainId, List<StationSequence> updatedRoute)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();
                using var transaction = await conn.BeginTransactionAsync();

                // 1. Оновлення тривалості та відстані станцій маршруту
                foreach (var station in updatedRoute)
                {
                    using var cmd = new NpgsqlCommand(@"
                        UPDATE station_sequence
                        SET travel_duration = @travelDuration,
                            distance_km = @distanceKm
                        WHERE sequence_id = @sequenceId AND train_id = @trainId",
                        conn, transaction);

                    cmd.Parameters.AddWithValue("travelDuration", station.travel_duration);
                    cmd.Parameters.AddWithValue("distanceKm", station.distance_km);
                    cmd.Parameters.AddWithValue("sequenceId", station.sequence_id);
                    cmd.Parameters.AddWithValue("trainId", trainId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // 2. Перерахунок і оновлення цін між станціями
                await UpdateStationPricesAsync(conn, transaction, trainId, updatedRoute);

                await transaction.CommitAsync();
                _logger.LogInformation("Маршрут та ціни для потяга {TrainId} успішно оновлено", trainId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при оновленні маршруту для потяга {TrainId}", trainId);
                return false;
            }
        }

        private async Task UpdateStationPricesAsync(
            NpgsqlConnection conn, NpgsqlTransaction transaction,
            int trainId, List<StationSequence> updatedRoute)
        {
            try
            {
                const string getRouteSql = @"
            SELECT ss.sequence_id, ss.station_id, ss.travel_duration,
                   ss.distance_km, s.station_name
            FROM station_sequence ss
            JOIN stations s ON ss.station_id = s.station_id
            WHERE ss.train_id = @trainId
            ORDER BY ss.sequence_id";

                var fullRoute = new List<StationSequence>();

                using (var cmd = new NpgsqlCommand(getRouteSql, conn, transaction))
                {
                    cmd.Parameters.AddWithValue("trainId", trainId);
                    using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        var station = new StationSequence
                        {
                            sequence_id = reader.GetInt32(reader.GetOrdinal("sequence_id")),
                            station_id = reader.GetInt32(reader.GetOrdinal("station_id")),
                            travel_duration = reader.GetTimeSpan(reader.GetOrdinal("travel_duration")),
                            distance_km = reader.GetInt32(reader.GetOrdinal("distance_km")),
                            Stations = new Stations
                            {
                                station_id = reader.GetInt32(reader.GetOrdinal("station_id")),
                                station_name = reader.GetString(reader.GetOrdinal("station_name"))
                            }
                        };

                        var updated = updatedRoute.FirstOrDefault(u => u.sequence_id == station.sequence_id);
                        if (updated != null)
                        {
                            station.travel_duration = updated.travel_duration;
                            station.distance_km = updated.distance_km;
                        }

                        fullRoute.Add(station);
                    }
                }

                for (int i = 0; i < fullRoute.Count; i++)
                {
                    for (int j = i + 1; j < fullRoute.Count; j++)
                    {
                        decimal totalDistance = 0;
                        var totalDuration = TimeSpan.Zero;

                        for (int k = i; k < j; k++)
                        {
                            totalDistance += fullRoute[k].distance_km;
                            totalDuration = totalDuration.Add(fullRoute[k].travel_duration);
                        }

                        var price = Math.Round(
                            totalDistance * 0.5m + (decimal)totalDuration.TotalMinutes * 0.3m, 2);


                        await UpsertStationPriceAsync(
                            conn, transaction,
                            fullRoute[i].station_id,  // ← station_id
                            fullRoute[j].station_id,  // ← station_id
                            price);

                        _logger.LogInformation(
                            "Ціну між {From} та {To} оновлено: {Price} грн",
                            fullRoute[i].Stations.station_name,
                            fullRoute[j].Stations.station_name,
                            price);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при оновленні цін між станціями");
                throw;
            }
        }
        /// <summary>
        /// Атомарне оновлення або вставка ціни через INSERT ... ON CONFLICT DO UPDATE.
        /// Замінює попередній підхід SELECT + INSERT/UPDATE, що мав race condition.
        /// </summary>
        private async Task UpsertStationPriceAsync(
            NpgsqlConnection conn, NpgsqlTransaction transaction,
            int fromStationId, int toStationId, decimal price)
        {
            const string sql = @"
                INSERT INTO station_prices (from_sequence_id, to_sequence_id, price, curr_date)
                VALUES (@from, @to, @price, CURRENT_DATE)
                ON CONFLICT (from_sequence_id, to_sequence_id)
                DO UPDATE SET price = EXCLUDED.price, curr_date = CURRENT_DATE";

            using var cmd = new NpgsqlCommand(sql, conn, transaction);
            cmd.Parameters.AddWithValue("from", fromStationId);
            cmd.Parameters.AddWithValue("to", toStationId);
            cmd.Parameters.AddWithValue("price", price);
            await cmd.ExecuteNonQueryAsync();
        }
    }
}