using Npgsql;
using train4.Models;
using train4.Services.Base;
using train4.Services.Interfaces;

namespace train4.Services.Implementation
{
    public class TrainService : BaseDatabaseService, ITrainService
    {
        public TrainService(
            IConfiguration configuration,
            IHttpContextAccessor httpContextAccessor,
            ILogger<TrainService> logger)
            : base(configuration, httpContextAccessor, logger) { }

        // ─── ОТРИМАННЯ ПОТЯГІВ ────────────────────────────────────────────────────

        public async Task<List<Train>> GetAllTrainsAsync()
        {
            var trains = new List<Train>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                const string query = @"
                    SELECT train_id, train_number, carriage_count, is_active
                    FROM trains_view
                    ORDER BY train_number";

                using var cmd = new NpgsqlCommand(query, conn);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    trains.Add(new Train
                    {
                        train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                        train_number = reader.GetInt32(reader.GetOrdinal("train_number")),
                        carriage_count = reader.GetInt32(reader.GetOrdinal("carriage_count")),
                        is_active = reader.GetBoolean(reader.GetOrdinal("is_active"))
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні списку потягів");
            }
            return trains;
        }

        public async Task<Train?> GetTrainByIdAsync(int trainId)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                const string query = @"
                    SELECT train_id, train_number, carriage_count, is_active
                    FROM train_details_view
                    WHERE train_id = @trainId";

                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("trainId", trainId);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    return new Train
                    {
                        train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                        train_number = reader.GetInt32(reader.GetOrdinal("train_number")),
                        carriage_count = reader.GetInt32(reader.GetOrdinal("carriage_count")),
                        is_active = reader.GetBoolean(reader.GetOrdinal("is_active"))
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні поїзда {TrainId}", trainId);
            }
            return null;
        }

        public async Task<List<CarriageTypes>> GetAllCarriageTypesAsync()
        {
            var carriageTypes = new List<CarriageTypes>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                const string query = @"
                    SELECT carriage_type_id, carriage_type, seat_count
                    FROM carriage_types_view
                    ORDER BY carriage_type";

                using var cmd = new NpgsqlCommand(query, conn);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    carriageTypes.Add(new CarriageTypes
                    {
                        carriage_type_id = reader.GetInt32(reader.GetOrdinal("carriage_type_id")),
                        carriage_type = reader.GetString(reader.GetOrdinal("carriage_type")),
                        seat_count = reader.GetInt32(reader.GetOrdinal("seat_count"))
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні типів вагонів");
            }
            return carriageTypes;
        }

        // ─── ДЕТАЛІ ПОТЯГА ────────────────────────────────────────────────────────

        public async Task<(Train Train, Dictionary<int, int> SeatCounts)> GetTrainDetailsAsync(int trainId)
        {
            var seatCounts = new Dictionary<int, int>();
            Train train = null;

            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                // Основна інформація про потяг
                const string trainQuery = @"
                    SELECT train_id, train_number, carriage_count
                    FROM train_basic_info_view
                    WHERE train_id = @trainId";

                using (var cmd = new NpgsqlCommand(trainQuery, conn))
                {
                    cmd.Parameters.AddWithValue("trainId", trainId);
                    using var reader = await cmd.ExecuteReaderAsync();

                    if (await reader.ReadAsync())
                    {
                        train = new Train
                        {
                            train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                            train_number = reader.GetInt32(reader.GetOrdinal("train_number")),
                            carriage_count = reader.GetInt32(reader.GetOrdinal("carriage_count")),
                            TrainCarriageTypes = new List<TrainCarriageTypes>()
                        };
                    }
                    else
                    {
                        return (null, seatCounts);
                    }
                }

                // Інформація про вагони
                const string carriagesQuery = @"
                    SELECT train_carriage_types_id, carriage_type_id, carriage_number,
                           carriage_type, seat_count, actual_seat_count
                    FROM train_carriages_info_view
                    WHERE train_id = @trainId
                    ORDER BY carriage_number";

                using (var cmd = new NpgsqlCommand(carriagesQuery, conn))
                {
                    cmd.Parameters.AddWithValue("trainId", trainId);
                    using var reader = await cmd.ExecuteReaderAsync();

                    while (await reader.ReadAsync())
                    {
                        var tct = new TrainCarriageTypes
                        {
                            train_carriage_types_id = reader.GetInt32(reader.GetOrdinal("train_carriage_types_id")),
                            train_id = trainId,
                            carriage_type_id = reader.GetInt32(reader.GetOrdinal("carriage_type_id")),
                            carriage_number = reader.GetInt32(reader.GetOrdinal("carriage_number")),
                            CarriageTypes = new CarriageTypes
                            {
                                carriage_type_id = reader.GetInt32(reader.GetOrdinal("carriage_type_id")),
                                carriage_type = reader.GetString(reader.GetOrdinal("carriage_type")),
                                seat_count = reader.GetInt32(reader.GetOrdinal("seat_count"))
                            }
                        };

                        seatCounts[tct.train_carriage_types_id] = reader.GetInt32(reader.GetOrdinal("actual_seat_count"));
                        train.TrainCarriageTypes.Add(tct);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні деталей потяга {TrainId}", trainId);
                return (null, seatCounts);
            }

            return (train, seatCounts);
        }

        public async Task<(Train train, List<Dictionary<string, object>> carriages)> GetTrainForEditAsync(int trainId)
        {
            Train train = null;
            var carriages = new List<Dictionary<string, object>>();

            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand("SELECT * FROM get_train_for_edit(@trainId)", conn);
                cmd.Parameters.AddWithValue("trainId", trainId);

                using var reader = await cmd.ExecuteReaderAsync();
                var trainInfoSet = false;

                while (await reader.ReadAsync())
                {
                    if (!trainInfoSet)
                    {
                        train = new Train
                        {
                            train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                            train_number = reader.GetInt32(reader.GetOrdinal("train_number")),
                            carriage_count = reader.GetInt32(reader.GetOrdinal("carriage_count"))
                        };
                        trainInfoSet = true;
                    }

                    if (!reader.IsDBNull(reader.GetOrdinal("carriage_type_id")))
                    {
                        carriages.Add(new Dictionary<string, object>
                        {
                            ["train_carriage_types_id"] = reader.GetInt32(reader.GetOrdinal("train_carriage_types_id")),
                            ["carriage_type_id"] = reader.GetInt32(reader.GetOrdinal("carriage_type_id")),
                            ["carriage_number"] = reader.GetInt32(reader.GetOrdinal("carriage_number")),
                            ["carriage_type"] = reader.GetString(reader.GetOrdinal("carriage_type")),
                            ["seat_count"] = reader.GetInt32(reader.GetOrdinal("seat_count"))
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні потяга для редагування {TrainId}", trainId);
                return (null, new List<Dictionary<string, object>>());
            }

            return (train, carriages);
        }

        // ─── ВАГОНИ З БРОНЮВАННЯМИ ────────────────────────────────────────────────

        /// <summary>
        /// Отримує список вагонів що мають активні бронювання.
        /// Використовує прямий SQL — відповідний VIEW для цього запиту відсутній у БД.
        /// </summary>
        public async Task<List<Dictionary<string, object>>> GetCarriagesWithBookingsAsync(int trainId)
        {
            var result = new List<Dictionary<string, object>>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                const string query = @"
                    SELECT
                        tct.train_carriage_types_id,
                        tct.carriage_number,
                        ct.carriage_type,
                        COUNT(t.ticket_id) AS booking_count
                    FROM train_carriage_types tct
                    INNER JOIN carriage_types ct ON tct.carriage_type_id = ct.carriage_type_id
                    INNER JOIN seat s ON tct.train_carriage_types_id = s.train_carriage_types_id
                    INNER JOIN ticket t ON s.seat_id = t.seat_id
                    WHERE tct.train_id = @trainId
                    GROUP BY tct.train_carriage_types_id, tct.carriage_number, ct.carriage_type
                    HAVING COUNT(t.ticket_id) > 0
                    ORDER BY tct.carriage_number";

                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("trainId", trainId);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    result.Add(new Dictionary<string, object>
                    {
                        ["train_carriage_types_id"] = reader.GetInt32(reader.GetOrdinal("train_carriage_types_id")),
                        ["carriage_number"] = reader.GetInt32(reader.GetOrdinal("carriage_number")),
                        ["carriage_type"] = reader.GetString(reader.GetOrdinal("carriage_type")),
                        ["booking_count"] = reader.GetInt32(reader.GetOrdinal("booking_count"))
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при отриманні вагонів з бронюваннями для потяга {TrainId}", trainId);
            }

            return result;
        }

        // ─── СТВОРЕННЯ ПОТЯГА ─────────────────────────────────────────────────────

        public async Task<(bool Success, string ErrorMessage)> CreateTrainWithCarriagesAsync(
            int trainNumber, int[] carriageTypeIds, int[] carriageNumbers)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "SELECT create_train_with_carriages(@trainNumber, @carriageTypeIds, @carriageNumbers)",
                    conn);
                cmd.Parameters.AddWithValue("trainNumber", trainNumber);
                cmd.Parameters.AddWithValue("carriageTypeIds", carriageTypeIds);
                cmd.Parameters.AddWithValue("carriageNumbers", carriageNumbers);

                // Безпечне читання результату — захист від null
                var raw = await cmd.ExecuteScalarAsync();
                var result = raw?.ToString() ?? string.Empty;

                if (result != "Потяг успішно створено")
                    return (false, result);

                return (true, string.Empty);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка при створенні потяга {TrainNumber}", trainNumber);
                return (false, $"Помилка при створенні потяга: {ex.Message}");
            }
        }

        // ─── ОНОВЛЕННЯ ПОТЯГА ─────────────────────────────────────────────────────

        public async Task<(bool Success, string ErrorMessage)> UpdateTrainAsync(
            int trainId, int trainNumber, List<Dictionary<string, object>> carriageData)
        {
            using var conn = new NpgsqlConnection(GetCurrentConnectionString());
            await conn.OpenAsync();
            using var transaction = await conn.BeginTransactionAsync();

            try
            {
                _logger.LogInformation("Оновлення потяга: ID={TrainId}, Номер={TrainNumber}",
                    trainId, trainNumber);

                // 1. Перевірка унікальності номера потяга (виключаємо поточний)
                if (!await CheckTrainNumberUniqueAsync(conn, transaction, trainId, trainNumber))
                {
                    await transaction.RollbackAsync();
                    return (false, $"Потяг з номером {trainNumber} вже існує");
                }

                // 2. Оновлення номера потяга
                await UpdateTrainNumberAsync(conn, transaction, trainId, trainNumber);

                // 3. Отримання захищених вагонів (мають бронювання — не можна змінювати)
                var protectedCarriages = await GetProtectedCarriageIdsAsync(conn, transaction, trainId);

                // 4. Отримання поточних вагонів
                var currentCarriages = await GetCurrentCarriagesAsync(conn, transaction, trainId);

                // 5. Обробка вагонів з форми
                var processedIds = await ProcessCarriagesAsync(
                    conn, transaction, trainId, carriageData, protectedCarriages);

                // 6. Видалення вагонів що зникли з форми (лише незахищені)
                await RemoveDeletedCarriagesAsync(
                    conn, transaction, currentCarriages, processedIds, protectedCarriages);

                // 7. Оновлення лічильника вагонів
                await UpdateCarriageCountAsync(conn, transaction, trainId);

                await transaction.CommitAsync();

                var msg = protectedCarriages.Count > 0
                    ? $"Потяг оновлено. {protectedCarriages.Count} вагонів з бронюваннями залишились без змін."
                    : "Потяг успішно оновлено.";

                _logger.LogInformation("Потяг {TrainId} успішно оновлено", trainId);
                return (true, msg);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Помилка при оновленні потяга {TrainId}", trainId);
                return (false, ex.Message);
            }
        }

        // ─── ПРИВАТНІ ДОПОМІЖНІ МЕТОДИ UpdateTrainAsync ───────────────────────────

        private async Task<bool> CheckTrainNumberUniqueAsync(
            NpgsqlConnection conn, NpgsqlTransaction tx, int trainId, int trainNumber)
        {
            using var cmd = new NpgsqlCommand(
                "SELECT COUNT(*) FROM train WHERE train_number = @n AND train_id != @id",
                conn, tx);
            cmd.Parameters.AddWithValue("n", trainNumber);
            cmd.Parameters.AddWithValue("id", trainId);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 0;
        }

        private async Task UpdateTrainNumberAsync(
            NpgsqlConnection conn, NpgsqlTransaction tx, int trainId, int trainNumber)
        {
            using var cmd = new NpgsqlCommand(
                "UPDATE train SET train_number = @n WHERE train_id = @id", conn, tx);
            cmd.Parameters.AddWithValue("n", trainNumber);
            cmd.Parameters.AddWithValue("id", trainId);
            await cmd.ExecuteNonQueryAsync();
        }

        private async Task<HashSet<int>> GetProtectedCarriageIdsAsync(
            NpgsqlConnection conn, NpgsqlTransaction tx, int trainId)
        {
            var ids = new HashSet<int>();
            using var cmd = new NpgsqlCommand(@"
                SELECT DISTINCT tct.train_carriage_types_id
                FROM train_carriage_types tct
                INNER JOIN seat s ON tct.train_carriage_types_id = s.train_carriage_types_id
                INNER JOIN ticket t ON s.seat_id = t.seat_id
                WHERE tct.train_id = @trainId", conn, tx);
            cmd.Parameters.AddWithValue("trainId", trainId);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                ids.Add(reader.GetInt32(0));
            return ids;
        }

        private async Task<List<(int Id, int TypeId, int Number)>> GetCurrentCarriagesAsync(
            NpgsqlConnection conn, NpgsqlTransaction tx, int trainId)
        {
            var list = new List<(int, int, int)>();
            using var cmd = new NpgsqlCommand(@"
                SELECT train_carriage_types_id, carriage_type_id, carriage_number
                FROM train_carriage_types
                WHERE train_id = @trainId
                ORDER BY carriage_number", conn, tx);
            cmd.Parameters.AddWithValue("trainId", trainId);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add((reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2)));
            return list;
        }

        private async Task<List<int>> ProcessCarriagesAsync(
            NpgsqlConnection conn, NpgsqlTransaction tx, int trainId,
            List<Dictionary<string, object>> carriageData, HashSet<int> protectedCarriages)
        {
            var processedIds = new List<int>();

            foreach (var carriage in carriageData)
            {
                var typeId = Convert.ToInt32(carriage["carriage_type_id"]);
                var number = Convert.ToInt32(carriage["carriage_number"]);

                if (carriage.TryGetValue("train_carriage_types_id", out var rawId)
                    && Convert.ToInt32(rawId) > 0)
                {
                    var id = Convert.ToInt32(rawId);
                    processedIds.Add(id);

                    if (protectedCarriages.Contains(id)) continue; // захищений — пропускаємо

                    using var cmd = new NpgsqlCommand(@"
                        UPDATE train_carriage_types
                        SET carriage_type_id = @typeId, carriage_number = @number
                        WHERE train_carriage_types_id = @id", conn, tx);
                    cmd.Parameters.AddWithValue("typeId", typeId);
                    cmd.Parameters.AddWithValue("number", number);
                    cmd.Parameters.AddWithValue("id", id);
                    await cmd.ExecuteNonQueryAsync();
                }
                else
                {
                    using var cmd = new NpgsqlCommand(@"
                        INSERT INTO train_carriage_types (train_id, carriage_type_id, carriage_number)
                        VALUES (@trainId, @typeId, @number)", conn, tx);
                    cmd.Parameters.AddWithValue("trainId", trainId);
                    cmd.Parameters.AddWithValue("typeId", typeId);
                    cmd.Parameters.AddWithValue("number", number);
                    await cmd.ExecuteNonQueryAsync();
                }
            }

            return processedIds;
        }

        private async Task RemoveDeletedCarriagesAsync(
            NpgsqlConnection conn, NpgsqlTransaction tx,
            List<(int Id, int TypeId, int Number)> currentCarriages,
            List<int> processedIds, HashSet<int> protectedCarriages)
        {
            foreach (var (id, _, _) in currentCarriages)
            {
                if (protectedCarriages.Contains(id))
                {
                    if (!processedIds.Contains(id)) processedIds.Add(id);
                    continue;
                }

                if (!processedIds.Contains(id))
                {
                    using var cmd = new NpgsqlCommand(
                        "DELETE FROM train_carriage_types WHERE train_carriage_types_id = @id",
                        conn, tx);
                    cmd.Parameters.AddWithValue("id", id);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
        }

        private async Task UpdateCarriageCountAsync(
            NpgsqlConnection conn, NpgsqlTransaction tx, int trainId)
        {
            using var cmd = new NpgsqlCommand(@"
                UPDATE train SET carriage_count = (
                    SELECT COUNT(*) FROM train_carriage_types WHERE train_id = @trainId
                ) WHERE train_id = @trainId", conn, tx);
            cmd.Parameters.AddWithValue("trainId", trainId);
            await cmd.ExecuteNonQueryAsync();
        }

        // ─── СТАТУС ПОТЯГА ────────────────────────────────────────────────────────

        public async Task<(bool CanChange, string Reason, int ActiveTickets)> CanChangeTrainStatusAsync(int trainId)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand("SELECT * FROM can_change_train_status(@trainId)", conn);
                cmd.Parameters.AddWithValue("trainId", trainId);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    return (
                        reader.GetBoolean(reader.GetOrdinal("can_change")),
                        reader.GetString(reader.GetOrdinal("reason")),
                        reader.GetInt32(reader.GetOrdinal("active_tickets"))
                    );
                }

                return (false, "Помилка перевірки", 0);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка перевірки можливості зміни статусу потяга {TrainId}", trainId);
                return (false, "Помилка перевірки", 0);
            }
        }

        public async Task<(bool Success, string Message, bool NewStatus)> ToggleTrainStatusAsync(int trainId)
        {
            if (trainId <= 0)
            {
                _logger.LogWarning("Спроба змінити статус потяга з некоректним ID: {TrainId}", trainId);
                return (false, "Некоректний ID потяга", false);
            }

            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand("SELECT * FROM toggle_train_status_fn(@trainId)", conn);
                cmd.Parameters.AddWithValue("trainId", trainId);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    return (
                        reader.GetBoolean(reader.GetOrdinal("p_success")),
                        reader.GetString(reader.GetOrdinal("p_message")),
                        reader.GetBoolean(reader.GetOrdinal("p_new_status"))
                    );
                }

                return (false, "Невідома помилка", false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка зміни статусу потяга {TrainId}", trainId);
                return (false, $"Помилка: {ex.Message}", false);
            }
        }
    }
}