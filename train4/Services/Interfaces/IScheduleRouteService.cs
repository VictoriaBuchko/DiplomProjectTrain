namespace train4.Services.Interfaces
{
    public interface IScheduleRouteService
    {
        Task<List<Dictionary<string, object>>> GetAllSchedulesAsync();

        Task<(bool Success, string ErrorMessage)> CreateScheduleAsync(
            int trainId, DateTime date, TimeSpan departureTime, string weekdays);

        Task<Dictionary<string, object>?> GetScheduleByIdAsync(int scheduleId);

        Task<(bool CanEdit, string Reason)> CanEditScheduleAsync(int scheduleId);

        Task<(bool Success, string ErrorMessage, string WarningMessage)> UpdateScheduleAsync(
            int scheduleId, int trainId, DateTime date, TimeSpan departureTime, string weekdays);

        Task<(bool Success, string Message, bool NewStatus)> ToggleScheduleStatusAsync(int scheduleId);

        Task<Dictionary<string, object>?> GetScheduleDetailsAsync(int scheduleId);

        Task<List<Dictionary<string, object>>> GetActiveTrainsAsync();

        Task<(bool HasRoute, string TrainNumber, List<Dictionary<string, object>> Route)> GetTrainRouteAsync(
            int trainId);

        Task<List<Dictionary<string, object>>> GetSchedulesWithFiltersAsync(
            int? trainId = null, DateTime? fromDate = null,
            DateTime? toDate = null, bool? isActive = null);
    }
}