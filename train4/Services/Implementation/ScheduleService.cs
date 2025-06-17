using Microsoft.EntityFrameworkCore;
using Npgsql;
using train2.Models;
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

        public async Task<List<Schedule>> SearchSchedulesAsync(string fromStation, string toStation, DateTime date)
        {
            var schedules = new List<Schedule>();

            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                string query = "SELECT * FROM get_trains_between_stations(@departure_station, @arrival_station, @travel_date::date)";
                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("departure_station", fromStation);
                cmd.Parameters.AddWithValue("arrival_station", toStation);
                cmd.Parameters.AddWithValue("travel_date", date.Date);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var schedule = new Schedule
                    {
                        train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                        date = date,
                        weekdays = reader.GetString(reader.GetOrdinal("weekdays")),
                        departure_time = reader.GetTimeSpan(reader.GetOrdinal("adjusted_departure_time")),
                        Train = new Train
                        {
                            train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
                            train_number = reader.GetInt32(reader.GetOrdinal("train_number"))
                        }
                    };

                    schedules.Add(schedule);
                }
            }
            catch (PostgresException pgEx)
            {
                _logger.LogError(pgEx, "PostgreSQL помилка при виконанні функції get_trains_between_stations");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Загальна помилка при пошуку розкладу");
            }

            return schedules;
        }


        // Альтернативний метод, що повертає Dictionary для більшої гнучкості
        public async Task<List<Dictionary<string, object>>> SearchSchedulesDictionaryAsync(string fromStation, string toStation, DateTime date)
        {
            var schedules = new List<Dictionary<string, object>>();
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                string query = "SELECT * FROM get_trains_between_stations(@departure_station, @arrival_station, @travel_date)";

                using var cmd = new NpgsqlCommand(query, conn);
                cmd.Parameters.AddWithValue("departure_station", fromStation);
                cmd.Parameters.AddWithValue("arrival_station", toStation);
                cmd.Parameters.AddWithValue("travel_date", date.Date);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var schedule = new Dictionary<string, object>();
                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        schedule[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    }
                    schedules.Add(schedule);
                }
            }
            catch (PostgresException pgEx)
            {
                _logger.LogError(pgEx, $"PostgreSQL помилка: {pgEx.MessageText}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Загальна помилка при пошуку розкладу");
            }

            return schedules;
        }

        public async Task<(bool Success, string ErrorMessage)> CreateRouteAsync(int trainId, List<int> stationIds)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand("CALL create_route_full(@train_id, VARIADIC @station_ids)", conn);
                cmd.Parameters.AddWithValue("train_id", trainId);
                cmd.Parameters.AddWithValue("station_ids", stationIds.ToArray());

                await cmd.ExecuteNonQueryAsync();
                return (true, null);
            }
            catch (PostgresException pgEx)
            {
                _logger.LogError(pgEx, "Помилка створення маршруту");
                return (false, pgEx.MessageText); // <-- точне повідомлення з RAISE EXCEPTION
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Загальна помилка створення маршруту");
                return (false, ex.Message);
            }
        }

        public async Task<(string TrainNumber, List<StationSequence> Route)> GetRouteByTrainIdAsync(int trainId)
        {
            var route = new List<StationSequence>();
            string trainNumber = "Невідомо";

            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                string sql = @"
                    SELECT sequence_id, train_id, station_id, travel_duration, distance_km, station_name, train_number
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
                _logger.LogError(ex, "Помилка при отриманні маршруту");
            }

            return (trainNumber, route);
        }


        public async Task<int> GetScheduleIdAsync(int trainId, DateTime travelDate)
        {
            using var conn = new NpgsqlConnection(GetCurrentConnectionString());
            await conn.OpenAsync();

            // Виклик SQL-функції, яка повертає schedule_id
            using var cmd = new NpgsqlCommand("SELECT get_schedule_id(@trainId, @travelDate)", conn);
            cmd.Parameters.AddWithValue("trainId", trainId);
            cmd.Parameters.AddWithValue("travelDate", travelDate.Date); // .Date — щоб прибрати час

            var result = await cmd.ExecuteScalarAsync();

            return result != null ? Convert.ToInt32(result) : 0;
        }



        //// ПРИВАТНЫЕ МЕТОДЫ:
        //private async Task<Schedule> GetScheduleByTrainIdAndDateAsync(int trainId, DateTime date, NpgsqlConnection existingConnection = null)
        //{
        //    var shouldCloseConnection = existingConnection == null;

        //    try
        //    {
        //        var conn = existingConnection ?? new NpgsqlConnection(GetCurrentConnectionString());
        //        if (shouldCloseConnection) await conn.OpenAsync();

        //        string query = @"
        //            SELECT s.schedule_id, s.train_id, s.date, s.weekdays, s.departure_time,
        //                   t.train_number, t.carriage_count
        //            FROM schedule s
        //            JOIN train t ON s.train_id = t.train_id
        //            WHERE s.train_id = @trainId 
        //            AND s.date = @date";

        //        using var cmd = new NpgsqlCommand(query, conn);
        //        cmd.Parameters.AddWithValue("trainId", trainId);
        //        cmd.Parameters.AddWithValue("date", date.Date);

        //        using var reader = await cmd.ExecuteReaderAsync();

        //        if (await reader.ReadAsync())
        //        {
        //            var schedule = new Schedule
        //            {
        //                schedule_id = reader.GetInt32(reader.GetOrdinal("schedule_id")),
        //                train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
        //                date = reader.GetDateTime(reader.GetOrdinal("date")),
        //                weekdays = reader.GetString(reader.GetOrdinal("weekdays")),
        //                departure_time = reader.GetTimeSpan(reader.GetOrdinal("departure_time")),
        //                Train = new Train
        //                {
        //                    train_id = reader.GetInt32(reader.GetOrdinal("train_id")),
        //                    train_number = reader.GetInt32(reader.GetOrdinal("train_number")),
        //                    carriage_count = reader.GetInt32(reader.GetOrdinal("carriage_count"))
        //                }
        //            };

        //            return schedule;
        //        }

        //        return null;
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, $"Помилка отримання розкладу за trainId={trainId} і date={date}");
        //        return null;
        //    }
        //    finally
        //    {
        //        if (shouldCloseConnection && existingConnection == null)
        //        {
        //            existingConnection?.Close();
        //        }
        //    }
        //}

        public async Task<(List<StationSequence>, bool)> GetRouteWithEditPermissionAsync(int trainId)
        {
            var route = new List<StationSequence>();
            bool allowFullEdit = true;

            try
            {
                using var conn = new NpgsqlConnection(GetCurrentConnectionString());
                await conn.OpenAsync();

                string sql = "SELECT * FROM get_route_with_edit_permission(@trainId)";
                using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("trainId", trainId);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    allowFullEdit = reader.GetBoolean(reader.GetOrdinal("allow_full_edit"));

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
                _logger.LogError(ex, "Помилка при перевірці дозволу на редагування маршруту");
            }

            return (route, allowFullEdit);
        }



    }
}
